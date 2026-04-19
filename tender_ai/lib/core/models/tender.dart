import 'package:tender_ai/core/models/tender_score.dart';

class Tender
{
  String id;
  String? externalId;
  String? title;
  String? tenderType;
  double? budget;
  DateTime? deadLine;
  String? customerName;
  String? regionCode;
  String? url;
  String? lawType;
  String? stage;
  TenderScore? tenderScore;
  DateTime? publishedAt;
  DateTime? updatedAt;

  Tender(
  {
    required this.id,
    this.externalId,
    this.title,
    this.tenderType,
    this.budget,
    this.deadLine,
    this.customerName,
    this.regionCode,
    this.url,
    this.lawType,
    this.stage,
    this.tenderScore,
    this.publishedAt,
    this.updatedAt,
  });

  factory Tender.fromJson(Map<String, dynamic> json) 
  {
    return Tender(
      id: json['id'],
      title: json['title'],
      budget: json['budget']?.toDouble(),
      customerName: json['customerName'],
      stage: json['stage'],
      lawType: json['lawType'],
      url: json['url'],
      tenderScore: json['tenderScore'] != null ? TenderScore.fromJson(json['tenderScore']) : null,
      publishedAt: json['publishedAt'] != null ? DateTime.parse(json['publishedAt']) : null,
    );
  }
}
