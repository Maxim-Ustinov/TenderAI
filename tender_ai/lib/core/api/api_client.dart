import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/main.dart';
import 'package:go_router/go_router.dart';

class ApiClient {
  // Базовый URL переопределяется через --dart-define=API_URL=...
  // По умолчанию — постоянный named-туннель dev.tenderscope.ru.
  // Для продакшна:  flutter run --dart-define=API_URL=https://api.tenderscope.ru
  static const String _baseUrl = String.fromEnvironment(
    'API_URL',
    defaultValue: 'https://dev.tenderscope.ru',
  );

  final TokenStorage tokenStorage;
  final Dio dio;
  static Future<void>? _sessionInvalidation;

  ApiClient({Dio? dio, TokenStorage? tokenStorage})
    : dio = dio ?? Dio(),
      tokenStorage = tokenStorage ?? TokenStorage() {
    final dio = this.dio;
    dio.options.baseUrl = _baseUrl;
    dio.options.connectTimeout = const Duration(seconds: 30);
    dio.options.receiveTimeout = const Duration(seconds: 60);
    dio.options.sendTimeout = const Duration(seconds: 30);

    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          try {
            if (options.extra['anonymous'] != true) {
              final token = await this.tokenStorage.getToken();
              if (token != null) {
                options.headers['Authorization'] = 'Bearer $token';
              }
            }
            handler.next(options);
          } catch (error, stackTrace) {
            handler.reject(
              DioException(
                requestOptions: options,
                error: error,
                stackTrace: stackTrace,
              ),
            );
          }
        },
        onError: (error, handler) async {
          try {
            if (error.response?.statusCode == 401 &&
                error.requestOptions.extra['anonymous'] != true) {
              await _invalidateSession(error);
            }
          } catch (error, stackTrace) {
            FlutterError.reportError(
              FlutterErrorDetails(
                exception: error,
                stack: stackTrace,
                library: 'TenderScope API client',
              ),
            );
          } finally {
            handler.next(error);
          }
        },
      ),
    );
  }

  Future<void> _invalidateSession(DioException error) async {
    final authorization = error.requestOptions.headers['Authorization'];
    if (authorization == null) return;
    final pending = _sessionInvalidation;
    if (pending != null) await pending;
    final currentToken = await tokenStorage.getToken();
    if (currentToken == null || authorization != 'Bearer $currentToken') return;
    if (_sessionInvalidation != null) return;

    final invalidation = _clearSession(error.response?.data);
    _sessionInvalidation = invalidation;
    try {
      await invalidation;
    } finally {
      _sessionInvalidation = null;
    }
  }

  Future<void> _clearSession(dynamic data) async {
    await tokenStorage.clearSession();
    final ctx = navigatorKey.currentContext;
    if (ctx == null || !ctx.mounted) return;
    final reason = _extractReason(data);
    final message = reason == 'session_revoked'
        ? 'Вы вошли в аккаунт на другом устройстве. Сессия завершена.'
        : 'Сессия истекла. Войдите снова.';
    ScaffoldMessenger.maybeOf(ctx)?.showAppSnackBar(
      SnackBar(content: Text(message), duration: const Duration(seconds: 3)),
    );
    ctx.go('/login');
  }

  Future<Response> post(String path, dynamic data, {bool anonymous = false}) {
    return dio.post(
      path,
      data: data,
      options: anonymous ? Options(extra: {'anonymous': true}) : null,
    );
  }

  Future<Response> get(String path) async {
    return await dio.get(path);
  }

  Future<Response> delete(String path, {dynamic data}) async {
    return await dio.delete(path, data: data);
  }

  Future<Response> put(String path, Map<String, dynamic> data) async {
    return await dio.put(path, data: data);
  }

  // Достаёт строковое поле "reason" из 401-body. Dio обычно сам парсит JSON
  // в Map<String, dynamic> (Content-Type: application/json от бэка), но
  // на всякий случай поддерживаем и сырую String.
  static String? _extractReason(dynamic data) {
    if (data is Map && data['reason'] is String) {
      return data['reason'] as String;
    }
    if (data is String && data.contains('reason')) {
      final match = RegExp(r'"reason"\s*:\s*"([^"]+)"').firstMatch(data);
      return match?.group(1);
    }
    return null;
  }
}
