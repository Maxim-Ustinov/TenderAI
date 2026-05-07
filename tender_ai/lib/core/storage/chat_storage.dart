import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:tender_ai/core/models/chat_message.dart';

class ChatStorage {
  final _storage = const FlutterSecureStorage();

  String _key(String profileId) => 'chat_history_$profileId';

  Future<List<ChatMessage>> load(String profileId) async {
    final raw = await _storage.read(key: _key(profileId));
    if (raw == null) return [];
    try {
      final list = jsonDecode(raw) as List;
      return list.map((j) => ChatMessage.fromJson(j)).toList();
    } catch (_) {
      await _storage.delete(key: _key(profileId));
      return [];
    }
  }

  Future<void> save(String profileId, List<ChatMessage> history) async {
    final json = jsonEncode(history.map((m) => m.toJson()).toList());
    await _storage.write(key: _key(profileId), value: json);
  }

  Future<void> clear(String profileId) async {
    await _storage.delete(key: _key(profileId));
  }
}
