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
  final DateTime? resetAt;
  final int? limit;
  final int? used;

  ChatResult._({
    this.data,
    this.errorKind,
    this.message,
    this.resetAt,
    this.limit,
    this.used,
  });

  factory ChatResult.success(ChatActionResult data) => ChatResult._(data: data);

  factory ChatResult.error(
    ChatErrorKind kind,
    String? message, {
    DateTime? resetAt,
    int? limit,
    int? used,
  }) => ChatResult._(
    errorKind: kind,
    message: message,
    resetAt: resetAt,
    limit: limit,
    used: used,
  );

  bool get isSuccess => data != null;
}
