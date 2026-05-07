import 'package:tender_ai/core/models/chat_action_result.dart';

enum ChatErrorKind {
  dailyLimit,
  rateLimit,
  aiUnavailable,
  network,
  unauthorized,
  unknown,
}

class ChatResult {
  final ChatActionResult? data;
  final ChatErrorKind? errorKind;
  final String? message;

  ChatResult._({this.data, this.errorKind, this.message});

  factory ChatResult.success(ChatActionResult data) =>
      ChatResult._(data: data);

  factory ChatResult.error(ChatErrorKind kind, String? message) =>
      ChatResult._(errorKind: kind, message: message);

  bool get isSuccess => data != null;
}
