import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class TokenStorage {
  final _storage = FlutterSecureStorage();

  Future<void> saveToken(String token) async {
    await _storage.write(key: 'jwt_token', value: token);
  }

  Future<String?> getToken() async {
    return await _storage.read(key: 'jwt_token');
  }

  Future<void> deleteToken() async {
    await _storage.delete(key: 'jwt_token');
  }

  Future<void> saveName(String name) async {
    await _storage.write(key: 'user_name', value: name);
  }

  Future<void> saveEmail(String email) async {
    await _storage.write(key: 'user_email', value: email);
  }

  Future<String?> getName() async {
    return await _storage.read(key: 'user_name');
  }

  Future<String?> getEmail() async {
    return await _storage.read(key: 'user_email');
  }

  Future<void> saveTheme(String theme) async {
    await _storage.write(key: 'theme', value: theme);
  }

  Future<String?> getTheme() async {
    return await _storage.read(key: 'theme');
  }

  Future<void> saveIsPro(bool isPro) async {
    await _storage.write(key: 'is_pro', value: isPro.toString());
  }

  Future<bool> getIsPro() async {
    final v = await _storage.read(key: 'is_pro');
    return v == 'true';
  }

  Future<void> saveProExpiresAt(String? value) async {
    if (value == null || value.isEmpty) {
      await _storage.delete(key: 'pro_expires_at');
      return;
    }
    await _storage.write(key: 'pro_expires_at', value: value);
  }

  Future<String?> getProExpiresAt() async {
    return await _storage.read(key: 'pro_expires_at');
  }

  Future<bool> getHasActivePro() async {
    final isPro = await getIsPro();
    if (!isPro) return false;

    final rawExpiresAt = await getProExpiresAt();
    if (rawExpiresAt == null || rawExpiresAt.isEmpty) return true;

    final expiresAt = DateTime.tryParse(rawExpiresAt);
    if (expiresAt == null) return false;
    return expiresAt.toUtc().isAfter(DateTime.now().toUtc());
  }

  // Полная очистка пользовательских данных — для разлогина (401, ручной logout,
  // force_logout push). Тему не трогаем: это глобальная настройка приложения,
  // переживает разлогин.
  Future<void> clearSession() async {
    await _storage.delete(key: 'jwt_token');
    await _storage.delete(key: 'user_name');
    await _storage.delete(key: 'user_email');
    await _storage.delete(key: 'is_pro');
    await _storage.delete(key: 'pro_expires_at');
  }
}
