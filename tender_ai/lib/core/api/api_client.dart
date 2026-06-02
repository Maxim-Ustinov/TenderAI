import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/main.dart';
import 'package:go_router/go_router.dart';

class ApiClient {
  // Базовый URL переопределяется через --dart-define=API_URL=...
  // По умолчанию — постоянный named-туннель dev.smarttenderai.ru.
  // Для продакшна:  flutter run --dart-define=API_URL=https://api.smarttenderai.ru
  static const String _baseUrl = String.fromEnvironment(
    'API_URL',
    defaultValue: 'https://dev.smarttenderai.ru',
  );

  final TokenStorage tokenStorage = TokenStorage();
  final Dio dio = Dio();

  ApiClient() {
    dio.options.baseUrl = _baseUrl;
    dio.options.connectTimeout = const Duration(seconds: 30);
    dio.options.receiveTimeout = const Duration(seconds: 60);
    dio.options.sendTimeout = const Duration(seconds: 30);

    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          final token = await tokenStorage.getToken();
          if (token != null) {
            options.headers['Authorization'] = 'Bearer $token';
          }
          handler.next(options);
        },
        onError: (e, handler) async {
          if (e.response?.statusCode == 401) {
            // Бэк возвращает body вида {"reason":"session_revoked"|"token_invalid"|...}
            // Достаём reason, чтобы показать понятный тост пользователю.
            final reason = _extractReason(e.response?.data);

            await tokenStorage.clearSession();

            final ctx = navigatorKey.currentContext;
            if (ctx != null && ctx.mounted) {
              final message = reason == 'session_revoked'
                  ? 'Вы вошли в аккаунт на другом устройстве. Сессия завершена.'
                  : 'Сессия истекла. Войдите снова.';
              ScaffoldMessenger.of(ctx).showAppSnackBar(
                SnackBar(
                  content: Text(message),
                  duration: const Duration(seconds: 3),
                ),
              );
              ctx.go('/login');
            }
          }
          handler.next(e);
        },
      ),
    );
  }

  Future<Response> post(String path, dynamic data) async {
    return await dio.post(path, data: data);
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
