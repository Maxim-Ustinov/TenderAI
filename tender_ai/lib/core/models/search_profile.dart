class SearchProfile
{
  String? name;
  String? id;
  String? userId;
  String? rawQuery;
  String? parsedParams;
  DateTime? createdAt;
  bool isActive;
  bool notificationsEnabled;

  SearchProfile({
    this.name,
    this.id,
    this.userId,
    this.rawQuery,
    this.parsedParams,
    this.createdAt,
    required this.isActive,
    this.notificationsEnabled = false,
  });

  factory SearchProfile.fromJson(Map<String, dynamic> json) {
  return SearchProfile(
    name: json['name'],
    id: json['id'],
    userId: json['userId'],
    rawQuery: json['rawQuery'],
    parsedParams: json['parsedParams'],
    createdAt: json['createdAt'] != null ? DateTime.tryParse(json['createdAt']) : null,
    isActive: json['isActive'] ?? true,
    notificationsEnabled: json['notificationsEnabled'] ?? false,
  );
}
}