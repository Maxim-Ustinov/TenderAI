class ChatMessage {
  final String role; // "user" или "assistant"
  final String content;
  final String? filtersSummary;
  final bool noResults;

  ChatMessage({
    required this.role,
    required this.content,
    this.filtersSummary,
    this.noResults = false,
  });

  Map<String, dynamic> toJson() => {
        'role': role,
        'content': content,
        if (filtersSummary != null) 'filtersSummary': filtersSummary,
        if (noResults) 'noResults': true,
      };

  factory ChatMessage.fromJson(Map<String, dynamic> json) => ChatMessage(
        role: json['role'],
        content: json['content'],
        filtersSummary: json['filtersSummary'] as String?,
        noResults: json['noResults'] ?? false,
      );
}
