import 'package:dio/dio.dart';
import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/storage/token_storage.dart';

class SendCodeResult {
  final bool success;
  final int? retryAfterSeconds;
  final String? message;
  SendCodeResult._({
    required this.success,
    this.retryAfterSeconds,
    this.message,
  });

  factory SendCodeResult.ok() => SendCodeResult._(success: true);
  factory SendCodeResult.tooSoon(int seconds, String? msg) => SendCodeResult._(
    success: false,
    retryAfterSeconds: seconds,
    message: msg,
  );
  factory SendCodeResult.error(String msg) =>
      SendCodeResult._(success: false, message: msg);
}

class AuthService {
  final ApiClient apiClient;

  AuthService({ApiClient? apiClient}) : apiClient = apiClient ?? ApiClient();
  final TokenStorage tokenStorage = TokenStorage();

  Future<String?> login(String email, String password) async {
    try {
      final response = await apiClient.post('/api/auth/login', {
        'email': email,
        'password': password,
      }, anonymous: true);
      final user = response.data['user'];
      await tokenStorage.saveName(user?['name']?.toString() ?? '');
      await tokenStorage.saveEmail(user?['email']?.toString() ?? '');
      await tokenStorage.saveIsPro(user?['isPro'] ?? false);
      await tokenStorage.saveProExpiresAt(user?['proExpiresAt']?.toString());
      return response.data['token'];
    } catch (_) {
      return null;
    }
  }

  Future<SendCodeResult> sendCode(String email, {String? captchaToken}) async {
    try {
      await apiClient.post('/api/auth/send-code', {
        'email': email,
        'captchaToken': captchaToken,
      }, anonymous: true);
      return SendCodeResult.ok();
    } on DioException catch (e) {
      final code = e.response?.statusCode;
      final data = e.response?.data;
      if (code == 429 && data is Map && data['error'] == 'too_soon') {
        final retry = (data['retryAfterSeconds'] as num?)?.toInt() ?? 60;
        return SendCodeResult.tooSoon(retry, data['message']?.toString());
      }
      if (code == 403 && data is Map && data['error'] == 'captcha_failed') {
        return SendCodeResult.error(
          'Не удалось пройти проверку. Попробуйте снова',
        );
      }
      if (code == 400 && data is Map && data['errors'] != null) {
        return SendCodeResult.error('Введите корректный email');
      }
      if (code == 502) {
        return SendCodeResult.error(
          'Не удалось отправить письмо. Попробуйте позже',
        );
      }
      return SendCodeResult.error('Ошибка сети');
    } catch (_) {
      return SendCodeResult.error('Ошибка сети');
    }
  }

  // Отзыв текущей сессии на сервере. Ошибки глотаем: нет сети или токен уже
  // мёртв — выходить локально всё равно надо, падать тут нельзя.
  Future<void> logout() async {
    try {
      await apiClient.post('/api/auth/logout', null);
    } catch (_) {}
  }

  Future<String?> register(
    String name,
    String email,
    String password,
    String code,
  ) async {
    try {
      await apiClient.post('/api/auth/register', {
        'name': name,
        'email': email,
        'password': password,
        'code': code,
      }, anonymous: true);
      return null;
    } on DioException catch (e) {
      final status = e.response?.statusCode;
      final data = e.response?.data;
      if (status == 400 && data is Map) {
        if (data['error'] == 'wrong_code') {
          final left = data['attemptsLeft'];
          return left != null && (left as num) > 0
              ? 'Неверный код. Осталось попыток: $left'
              : 'Код неверный. Запросите новый';
        }
        if (data['error'] == 'expired_or_missing') {
          return 'Код истёк. Запросите новый';
        }
        final errors = data['errors'] as Map<String, dynamic>?;
        if (errors != null && errors.isNotEmpty) {
          final firstField = errors.values.first;
          return (firstField as List).first.toString();
        }
        return data['message']?.toString() ?? 'Неверные данные';
      }
      if (status == 409) {
        return 'Email уже занят';
      }
      return 'Ошибка сети';
    } catch (e) {
      return 'Ошибка: $e';
    }
  }

  Future<String?> deleteAccount({
    String? password,
    String? confirmation,
  }) async {
    try {
      await apiClient.delete(
        '/api/auth/account',
        data: {'password': password, 'confirmation': confirmation},
      );
      return null;
    } on DioException catch (e) {
      final status = e.response?.statusCode;
      final data = e.response?.data;
      if (status == 400 && data is Map) {
        return data['message']?.toString() ??
            'Введите пароль или слово «Подтверждаю»';
      }
      if (status == 401) {
        return 'Сессия истекла. Войдите снова';
      }
      if (status == 429) {
        return 'Слишком много попыток. Попробуйте позже';
      }
      if (status == 404) {
        return 'Аккаунт уже удалён';
      }
      return 'Не удалось удалить аккаунт';
    } catch (_) {
      return 'Ошибка сети';
    }
  }
}
