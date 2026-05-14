import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:tender_ai/core/models/parsedSearchParams.dart';

class ChatActionResult {
  final String reply;
  final bool profileUpdated;
  final ParsedSearchParams? newFilters;
  final List<Tender>? tenders;
  final List<PersonalScore>? scores;
  final String? appliedFiltersSummary;
  final bool noResults;

  ChatActionResult({
    required this.reply,
    required this.profileUpdated,
    this.newFilters,
    this.tenders,
    this.scores,
    this.appliedFiltersSummary,
    this.noResults = false,
  });

  factory ChatActionResult.fromJson(Map<String, dynamic> json) {
    return ChatActionResult(
      reply: json['reply'] ?? '',
      profileUpdated: json['profileUpdated'] ?? false,
      newFilters: json['newFilters'] != null
          ? ParsedSearchParams.fromJson(json['newFilters'])
          : null,
      tenders: json['tenders'] != null
          ? (json['tenders'] as List).map((t) => Tender.fromJson(t)).toList()
          : null,
      scores: json['scores'] != null
          ? (json['scores'] as List).map((s) => PersonalScore.fromJson(s)).toList()
          : null,
      appliedFiltersSummary: json['appliedFiltersSummary'] as String?,
      noResults: json['noResults'] ?? false,
    );
  }
}
