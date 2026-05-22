import 'package:dio/dio.dart';
import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/chat_message.dart';
import 'package:tender_ai/core/models/chat_action_result.dart';
import 'package:tender_ai/core/models/chat_result.dart';

class ChatService {
  final ApiClient apiClient = ApiClient();

  Future<ChatResult> sendMessage({
    required String profileId,
    required String message,
    required List<ChatMessage> history,
  }) async {
    try {
      final response = await apiClient.post('/api/gpt/chat/$profileId', {
        'message': message,
        'history': history.map((m) => m.toJson()).toList(),
      });
      return ChatResult.success(ChatActionResult.fromJson(response.data));
    } on DioException catch (e) {
      final status = e.response?.statusCode;
      final data = e.response?.data;
      final serverMessage = _extractServerMessage(e.response?.data);
      switch (status) {
        case 401:
          return ChatResult.error(
            ChatErrorKind.unauthorized,
            serverMessage ?? 'Войдите заново',
          );
        case 429:
          // Единственный надёжный дискриминатор — error == 'daily_limit'
          // (бэк шлёт его явно). Любой другой 429 — это rate-limit (5/мин).
          final isDailyLimit = data is Map && data['error'] == 'daily_limit';
          if (isDailyLimit) {
            return ChatResult.error(
              ChatErrorKind.dailyLimit,
              serverMessage ??
                  'Дневной лимит чата исчерпан. Чат без ограничений доступен для PRO-статуса.',
              resetAt: _extractResetAt(data),
              limit: _extractInt(data['limit']),
              used: _extractInt(data['used']),
            );
          }
          return ChatResult.error(
            ChatErrorKind.rateLimit,
            'Слишком частые запросы, подожди немного',
          );
        case 502:
        case 503:
        case 504:
          return ChatResult.error(
            ChatErrorKind.aiUnavailable,
            serverMessage ?? 'AI временно недоступен',
          );
        case null:
          return ChatResult.error(
            ChatErrorKind.network,
            'Нет подключения к серверу',
          );
        default:
          return ChatResult.error(
            ChatErrorKind.unknown,
            serverMessage ?? 'Что-то пошло не так',
          );
      }
    } catch (_) {
      return ChatResult.error(ChatErrorKind.unknown, 'Что-то пошло не так');
    }
  }

  String? _extractServerMessage(dynamic data) {
    if (data is Map) {
      final v = data['error'] ?? data['message'];
      if (v is String && v.isNotEmpty) return v;
    }
    return null;
  }

  DateTime? _extractResetAt(dynamic data) {
    if (data is! Map) return null;
    final raw = data['resetAt']?.toString();
    if (raw == null || raw.isEmpty) return null;
    return DateTime.tryParse(raw);
  }

  int? _extractInt(dynamic value) {
    if (value is num) return value.toInt();
    if (value is String) return int.tryParse(value);
    return null;
  }
}
