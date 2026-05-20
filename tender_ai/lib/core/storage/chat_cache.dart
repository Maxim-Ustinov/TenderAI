import 'package:tender_ai/core/models/chat_message.dart';
import 'package:tender_ai/core/storage/chat_storage.dart';

/// Двухуровневый кэш истории чата.
/// Память — мгновенный доступ при повторных открытиях ChatScreen в сессии.
/// flutter_secure_storage — персистенция между запусками (медленно: до 3 сек).
///
/// Запись сквозная: меняем память сразу, диск пишем в фоне.
class ChatCache {
  ChatCache._();
  static final ChatCache instance = ChatCache._();

  final Map<String, List<ChatMessage>> _memory = {};
  final ChatStorage _storage = ChatStorage();

  /// Синхронный доступ. null если кэш ещё не прогрет для этого профиля.
  List<ChatMessage>? getCached(String profileId) => _memory[profileId];

  /// Если в кэше — мгновенно. Иначе тянет с диска и кэширует.
  Future<List<ChatMessage>> load(String profileId) async {
    final cached = _memory[profileId];
    if (cached != null) return cached;
    final loaded = await _storage.load(profileId);
    _memory[profileId] = loaded;
    return loaded;
  }

  /// Фоновый прогрев кэша. После него getCached() вернёт историю синхронно —
  /// экран чата откроется сразу с диалогом, без задержки на чтение с диска.
  /// Безопасно вызывать многократно: для уже прогретого профиля — no-op.
  void prewarm(String profileId) {
    if (_memory.containsKey(profileId)) return;
    load(profileId).catchError((_) => <ChatMessage>[]);
  }

  /// Память — синхронно. Диск — fire-and-forget. Ошибки записи проглатываем
  /// (чат продолжает работать, в худшем случае история не доживёт до перезапуска).
  void save(String profileId, List<ChatMessage> history) {
    _memory[profileId] = List.of(history);
    _storage.save(profileId, history).catchError((_) {});
  }

  void clear(String profileId) {
    _memory.remove(profileId);
    _storage.clear(profileId).catchError((_) {});
  }
}
