import 'dart:async';

import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';
import 'package:tender_ai/main.dart';

/// Регистрация устройства в FCM: спрашивает разрешение на уведомления,
/// получает токен и шлёт его на бэк (`/api/notifications/register-token`).
/// Вызывается после авторизации (из HomeScreen) — register-token требует JWT.
class PushService {
  final ApiClient _apiClient = ApiClient();
  final TenderService _tenderService = TenderService();

  static bool _messageHandlersAttached = false;
  static bool _initialMessageChecked = false;
  static bool _tokenRefreshAttached = false;

  Future<void> init() async {
    try {
      // Android 13+: системный диалог разрешения на уведомления.
      await FirebaseMessaging.instance.requestPermission();

      final token = await FirebaseMessaging.instance.getToken();
      if (token != null) await _registerToken(token);

      // FCM периодически ротирует токен — перерегистрируем новый.
      if (!_tokenRefreshAttached) {
        _tokenRefreshAttached = true;
        FirebaseMessaging.instance.onTokenRefresh.listen(_registerToken);
      }

      _attachMessageHandlers();
      await _handleInitialMessageOnce();
    } catch (e) {
      // Push — не критичный путь: нет Google Play Services, отказ в
      // разрешении, сбой сети — приложение работает дальше как обычно.
      debugPrint('PushService.init failed: $e');
    }
  }

  Future<void> _registerToken(String token) async {
    try {
      await _apiClient.post('/api/notifications/register-token', {
        'token': token,
      });
    } catch (e) {
      debugPrint('PushService: register-token failed: $e');
    }
  }

  Future<void> unregisterToken() async {
    try {
      await _apiClient.delete('/api/notifications/register-token');
    } catch (e) {
      // Logout не должен ломаться из-за сетевой ошибки или уже протухшей
      // сессии. В худшем случае новый логин перезапишет токен на бэке.
      debugPrint('PushService: unregister-token failed: $e');
    }
  }

  void _attachMessageHandlers() {
    if (_messageHandlersAttached) return;
    _messageHandlersAttached = true;

    FirebaseMessaging.onMessageOpenedApp.listen((message) {
      unawaited(_openTenderFromMessage(message));
    });

    FirebaseMessaging.onMessage.listen((message) {
      if (message.data['type'] == 'force_logout') {
        unawaited(_handleForceLogout());
        return;
      }
      _showForegroundNotification(message);
    });
  }

  // Single-session: бэк прислал силент push, потому что юзер залогинился на
  // другом устройстве. Чистим storage, тостим, редиректим на /login.
  // Background-кейс (app убит/свернут) обрабатывает firebaseMessagingBackgroundHandler
  // в main.dart — только clearSession; редирект случится при следующем открытии.
  Future<void> _handleForceLogout() async {
    await TokenStorage().clearSession();

    final ctx = navigatorKey.currentContext;
    if (ctx == null || !ctx.mounted) return;

    final messenger = scaffoldMessengerKey.currentState;
    messenger?.showAppSnackBar(
      const SnackBar(
        content: Text(
          'Вы вошли в аккаунт на другом устройстве. Сессия завершена.',
        ),
        duration: Duration(seconds: 3),
      ),
    );

    ctx.go('/login');
  }

  Future<void> _handleInitialMessageOnce() async {
    if (_initialMessageChecked) return;
    _initialMessageChecked = true;

    final message = await FirebaseMessaging.instance.getInitialMessage();
    if (message == null) return;
    await _openTenderFromMessage(message);
  }

  Future<void> _openTenderFromMessage(RemoteMessage message) async {
    final tenderId = _extractTenderId(message);
    if (tenderId == null) return;
    await _openTenderById(tenderId);
  }

  void _showForegroundNotification(RemoteMessage message) {
    final tenderId = _extractTenderId(message);
    if (tenderId == null) return;

    final notification = message.notification;
    final title = notification?.title ?? 'Новый тендер';
    final body = notification?.body ?? 'Тендер подходит под ваши фильтры';
    final messenger = scaffoldMessengerKey.currentState;
    if (messenger == null) {
      debugPrint('PushService: scaffoldMessengerKey is not ready');
      return;
    }

    messenger.showAppSnackBar(
      SnackBar(
        content: Text(
          '$title\n$body',
          maxLines: 3,
          overflow: TextOverflow.ellipsis,
        ),
        duration: const Duration(seconds: 2),
        action: SnackBarAction(
          label: 'Открыть',
          onPressed: () => unawaited(_openTenderById(tenderId)),
        ),
      ),
    );
  }

  Future<void> _openTenderById(String tenderId) async {
    try {
      final tender = await _tenderService.getTenderById(tenderId);
      _pushTenderScreen(tender);
    } catch (e) {
      // 401 обработает ApiClient: почистит токен и отправит на login.
      debugPrint('PushService: open tender failed: $e');
    }
  }

  void _pushTenderScreen(Tender tender) {
    final nav = navigatorKey.currentState;
    if (nav == null) {
      WidgetsBinding.instance.addPostFrameCallback(
        (_) => _pushTenderScreen(tender),
      );
      return;
    }

    nav.push(MaterialPageRoute(builder: (_) => TenderScreen(tender: tender)));
  }

  String? _extractTenderId(RemoteMessage message) {
    final raw = message.data['tenderId'] ?? message.data['TenderId'];
    if (raw == null) return null;

    final tenderId = raw.toString().trim();
    return tenderId.isEmpty ? null : tenderId;
  }
}
