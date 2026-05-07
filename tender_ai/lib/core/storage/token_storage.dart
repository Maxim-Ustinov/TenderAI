import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class TokenStorage {
  final _storage = FlutterSecureStorage();

  Future<void> saveToken(String token) async 
  {
    await _storage.write(key: 'jwt_token', value: token);
  }

  Future<String?> getToken() async 
  {
    return await _storage.read(key: 'jwt_token');
  }

  Future<void> deleteToken() async 
  {
    await _storage.delete(key: 'jwt_token');
  }

  Future<void> saveName(String name) async
  {
    await _storage.write(key: 'user_name', value:name);
  }

  Future<void> saveEmail(String email) async 
  {
    await _storage.write(key: 'user_email', value:email);
  }

  Future<String?> getName() async
  {
    return await _storage.read(key: 'user_name');
  }

  Future<String?> getEmail() async
  {
    return await _storage.read(key: 'user_email');
  }

  Future<void> saveTheme(String theme) async
  {
    await _storage.write(key: 'theme', value: theme);
  }

  Future<String?> getTheme() async
  {
    return await _storage.read(key: 'theme');
  }

  Future<void> saveNotificationsEnabled(bool enabled) async {
    await _storage.write(
      key: 'notifications_enabled',
      value: enabled.toString(),
    );
  }

  Future<bool> getNotificationsEnabled() async {
    final v = await _storage.read(key: 'notifications_enabled');
    if (v == null) return true;
    return v == 'true';
  }
}
