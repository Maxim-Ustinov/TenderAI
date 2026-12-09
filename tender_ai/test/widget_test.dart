import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/features/auth/login_screen.dart';
import 'package:tender_ai/features/saved/savedTenders_screen.dart';
import 'package:tender_ai/main.dart' show navigatorKey;

const _tenderId = '6ed10cb3-6537-4c94-83b4-51f682368c02';
const _title = 'Тестовая закупка';
const _deletePath = '/api/storage/$_tenderId';

ResponseBody _savedResponse() => ResponseBody.fromString(
  jsonEncode([
    {
      'tender': {'id': _tenderId, 'title': _title},
    },
  ]),
  200,
  headers: {
    Headers.contentTypeHeader: [Headers.jsonContentType],
  },
);

class _Adapter implements HttpClientAdapter {
  _Adapter(this.respond);
  final FutureOr<ResponseBody> Function(RequestOptions) respond;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async => respond(options);

  @override
  void close({bool force = false}) {}
}

class _TokenStorage extends TokenStorage {
  String? token = 'test-token';
  int clears = 0;

  @override
  Future<String?> getToken() async => token;

  @override
  Future<void> clearSession() async {
    clears++;
    token = null;
  }
}

ApiClient _client(
  FutureOr<ResponseBody> Function(RequestOptions) respond, {
  _TokenStorage? storage,
}) {
  return ApiClient(
    dio: Dio()..httpClientAdapter = _Adapter(respond),
    tokenStorage: storage ?? _TokenStorage(),
  );
}

Future<void> _open(WidgetTester tester, ApiClient client) async {
  await tester.pumpWidget(
    MaterialApp(
      home: SavedTendersScreen(savedService: SavedService(apiClient: client)),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> _swipe(WidgetTester tester) async {
  await tester.drag(
    find.byKey(const ValueKey(_tenderId)),
    const Offset(-600, 0),
  );
  await tester.pumpAndSettle();
}

class _PendingDelete extends SavedService {
  final response = Completer<bool>();
  int deletes = 0;

  @override
  Future<List<Tender>> getSaved() async => [
    Tender(id: _tenderId, title: _title),
  ];

  @override
  Future<bool> delete(String tenderId) {
    expect(tenderId, _tenderId);
    deletes++;
    return response.future;
  }
}

Future<void> _verifyLogin(WidgetTester tester, {required bool accepted}) async {
  FlutterSecureStorage.setMockInitialValues({});
  final client = _client((request) {
    expect(request.method, 'POST');
    expect(request.path, '/api/auth/login');
    expect(request.headers.containsKey('Authorization'), isFalse);
    expect(request.data, {
      'email': 'supplier@example.test',
      'password': 'test-password',
    });
    return accepted
        ? ResponseBody.fromString(
            '{"token":"fixture-token","user":{"name":"Поставщик"}}',
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          )
        : ResponseBody.fromString('', 401);
  });
  final router = GoRouter(
    routes: [
      GoRoute(
        path: '/',
        builder: (_, _) =>
            LoginScreen(authService: AuthService(apiClient: client)),
      ),
      GoRoute(
        path: '/home',
        builder: (_, _) => const Scaffold(body: Text('Главная')),
      ),
    ],
  );
  await tester.pumpWidget(MaterialApp.router(routerConfig: router));
  await tester.pumpAndSettle();
  await tester.enterText(find.byType(TextField).first, 'supplier@example.test');
  await tester.enterText(find.byType(TextField).last, 'test-password');
  final button = find.text('Войти');
  await tester.ensureVisible(button);
  await tester.tap(button);
  await tester.pumpAndSettle();
  if (accepted) {
    expect(find.text('Главная'), findsOneWidget);
    expect(await TokenStorage().getToken(), 'fixture-token');
  } else {
    expect(find.text('Неверный email или пароль.'), findsOneWidget);
    expect(await TokenStorage().getToken(), isNull);
  }
  await tester.pumpAndSettle(const Duration(seconds: 5));
  await tester.pumpWidget(const SizedBox.shrink());
  await tester.pumpAndSettle();
  router.dispose();
}

void main() {
  testWidgets('login success stores the token and opens home', (tester) async {
    await _verifyLogin(tester, accepted: true);
  });

  testWidgets('login refusal stays on the form with an error', (tester) async {
    await _verifyLogin(tester, accepted: false);
  });

  testWidgets('waits for DELETE success and suppresses duplicate removal', (
    tester,
  ) async {
    final service = _PendingDelete();
    await tester.pumpWidget(
      MaterialApp(home: SavedTendersScreen(savedService: service)),
    );
    await tester.pumpAndSettle();
    final dismissible = tester.widget<Dismissible>(
      find.byKey(const ValueKey(_tenderId)),
    );
    final confirmation = dismissible.confirmDismiss!(
      DismissDirection.endToStart,
    );
    await tester.pump();
    expect(service.deletes, 1);
    expect(
      await dismissible.confirmDismiss!(DismissDirection.endToStart),
      isFalse,
    );
    expect(find.byKey(const ValueKey(_tenderId)), findsOneWidget);
    expect(find.text('Удалено из избранного'), findsNothing);

    service.response.complete(true);
    expect(await confirmation, isTrue);
    await tester.pumpAndSettle();
    expect(find.text(_title), findsNothing);
    expect(find.text('Нет сохранённых тендеров'), findsOneWidget);
    expect(find.text('Удалено из избранного'), findsOneWidget);
    await tester.pumpAndSettle(const Duration(seconds: 5));
  });

  testWidgets('keeps the card on DELETE 500 and allows another attempt', (
    tester,
  ) async {
    var deletes = 0;
    final client = _client((request) {
      if (request.method == 'GET') return _savedResponse();
      return ++deletes == 1
          ? ResponseBody.fromString('', 500)
          : ResponseBody.fromString('', 204);
    });
    await _open(tester, client);

    await _swipe(tester);
    await tester.pumpAndSettle();
    expect(find.text(_title), findsOneWidget);
    expect(
      find.text('Не удалось удалить закупку. Попробуйте снова.'),
      findsOneWidget,
    );
    expect(find.text('Удалено из избранного'), findsNothing);

    await _swipe(tester);
    await tester.pumpAndSettle();
    expect(deletes, 2);
    expect(find.text(_title), findsNothing);
    await tester.pumpAndSettle(const Duration(seconds: 5));
  });

  testWidgets('shows a retry action after the initial GET fails offline', (
    tester,
  ) async {
    var requests = 0;
    final client = _client((request) {
      if (++requests == 1) {
        throw DioException.connectionError(
          requestOptions: request,
          reason: 'offline',
        );
      }
      return _savedResponse();
    });
    await _open(tester, client);
    expect(
      find.text('Не удалось загрузить сохранённые закупки'),
      findsOneWidget,
    );
    expect(find.text('Нет сохранённых тендеров'), findsNothing);

    await tester.tap(find.text('Повторить'));
    await tester.pumpAndSettle();
    expect(find.text(_title), findsOneWidget);
    expect(requests, 2);
  });

  test(
    'uses the save endpoint and reports a timed-out DELETE as failure',
    () async {
      final service = SavedService(
        apiClient: _client((request) {
          if (request.method == 'POST') {
            expect(request.path, '/api/storage/Save/$_tenderId');
            return ResponseBody.fromString('', 204);
          }
          expect(request.method, 'DELETE');
          expect(request.path, _deletePath);
          throw DioException.receiveTimeout(
            requestOptions: request,
            timeout: const Duration(seconds: 60),
          );
        }),
      );
      expect(await service.save(_tenderId), isTrue);
      expect(await service.delete(_tenderId), isFalse);
    },
  );

  test('anonymous login 401 leaves the current session intact', () async {
    final storage = _TokenStorage();
    final client = _client((request) {
      expect(request.headers.containsKey('Authorization'), isFalse);
      return ResponseBody.fromString('', 401);
    }, storage: storage);
    await expectLater(
      client.post('/api/auth/login', {}, anonymous: true),
      throwsA(isA<DioException>()),
    );
    expect(storage.token, 'test-token');
    expect(storage.clears, 0);
  });

  testWidgets('authenticated 401 clears the session and opens login', (
    tester,
  ) async {
    final storage = _TokenStorage();
    final response = Completer<ResponseBody>();
    final client = _client((_) => response.future, storage: storage);
    final router = GoRouter(
      navigatorKey: navigatorKey,
      routes: [
        GoRoute(
          path: '/',
          builder: (_, _) => const Scaffold(body: Text('Home')),
        ),
        GoRoute(
          path: '/login',
          builder: (_, _) => const Scaffold(body: Text('Login')),
        ),
      ],
    );
    await tester.pumpWidget(MaterialApp.router(routerConfig: router));
    await tester.pumpAndSettle();
    final result = expectLater(
      client.get('/protected'),
      throwsA(isA<DioException>()),
    );
    await tester.pump();
    response.complete(ResponseBody.fromString('', 401));
    await tester.pumpAndSettle();
    await result;
    expect(storage.token, isNull);
    expect(storage.clears, 1);
    expect(find.text('Login'), findsOneWidget);
    await tester.pumpAndSettle(const Duration(seconds: 5));
    await tester.pumpWidget(const SizedBox.shrink());
    await tester.pumpAndSettle();
    router.dispose();
  });

  test('a late 401 leaves a newer session intact', () async {
    final storage = _TokenStorage();
    final client = _client((request) {
      expect(request.headers['Authorization'], 'Bearer test-token');
      storage.token = 'new-token';
      return ResponseBody.fromString('', 401);
    }, storage: storage);
    await expectLater(client.get('/protected'), throwsA(isA<DioException>()));
    expect(storage.token, 'new-token');
    expect(storage.clears, 0);
  });
}
