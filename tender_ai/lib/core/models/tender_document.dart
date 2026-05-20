class TenderDocument {
  String id;
  String tenderId;
  String fileName;
  String originalUrl;
  String? contentType;
  String? section;
  String? description;
  DateTime? fetchedAt;

  TenderDocument({
    required this.id,
    required this.tenderId,
    required this.fileName,
    required this.originalUrl,
    this.contentType,
    this.section,
    this.description,
    this.fetchedAt,
  });

  factory TenderDocument.fromJson(Map<String, dynamic> json) {
    return TenderDocument(
      id: json['id'],
      tenderId: json['tenderId'],
      fileName: json['fileName'] ?? '',
      originalUrl: json['originalUrl'] ?? '',
      contentType: json['contentType'],
      section: json['section'],
      description: json['description'],
      fetchedAt: json['fetchedAt'] != null
          ? DateTime.tryParse(json['fetchedAt'])
          : null,
    );
  }
}
