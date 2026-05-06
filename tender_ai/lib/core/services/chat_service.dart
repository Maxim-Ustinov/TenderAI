import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/chat_message.dart';
import 'package:tender_ai/core/models/chat_action_result.dart';

class ChatService {
  final ApiClient apiClient = ApiClient();

  Future<ChatActionResult?> sendMessage({
    required String profileId,
    required String message,
    required List<ChatMessage> history,
  }) async {
    try {
      final response = await apiClient.post(
        '/api/gpt/chat/$profileId',
        {
          'message': message,
          'history': history.map((m) => m.toJson()).toList(),
        },
      );
      return ChatActionResult.fromJson(response.data);
    } catch (e) {
      print('ChatService error: $e');
      return null;
    }
  }
}
