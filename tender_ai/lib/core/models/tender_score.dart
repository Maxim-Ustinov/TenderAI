import 'dart:convert';

class TenderScore {
  // Быстрый scoring
  int? profitability;
  int? competition;
  String? description;

  // Глубокий анализ
  int? overallScore; // effective: бэк уже подменил по тарифу (Free — tender-only)
  // Двухступенчатый итог: состояние-1 (только тендер) / состояние-2 (с заказчиком).
  // customerAwareOverallScore для Free всегда null — бэк срезает.
  int? tenderOnlyOverallScore;
  int? customerAwareOverallScore;
  String? recommendation; // "participate" | "skip" | "review"
  int? confidence;
  String? summary;
  String? deepStatus; // null | "pending" | "done" | "failed" | "skipped" | "failed_budget"
  DateTime? deepAnalyzedAt;
  int? tokensUsed;

  // Распарсенные из JSON-строк бэкенда
  ScoreBreakdown? scoreBreakdown;
  List<RiskItem>? risks;
  List<BidderRequirement>? requirementsForBidder;
  List<String>? technicalRequirements;

  TenderScore({
    this.profitability,
    this.competition,
    this.description,
    this.overallScore,
    this.tenderOnlyOverallScore,
    this.customerAwareOverallScore,
    this.recommendation,
    this.confidence,
    this.summary,
    this.deepStatus,
    this.deepAnalyzedAt,
    this.tokensUsed,
    this.scoreBreakdown,
    this.risks,
    this.requirementsForBidder,
    this.technicalRequirements,
  });

  bool get hasDeepAnalysis => deepStatus == 'done' && summary != null;

  // Есть ли вообще оценка (состояние-1 или состояние-2). pending/null — ещё анализируется.
  bool get hasAnalysis => deepStatus == 'preliminary' || deepStatus == 'done';

  // Полный анализ с учётом заказчика (состояние-2). false = предварительный.
  bool get isFinal => deepStatus == 'done';

  bool get hasOverallScore => overallScore != null;

  // Итог финальный: customer-aware оценка готова. Для Free бэк всегда срезает
  // customerAwareOverallScore и шлёт deepStatus=preliminary — Free сюда не попадает.
  bool get isOverallScoreFinal =>
      deepStatus == 'done' && customerAwareOverallScore != null;

  // Оценка есть, но предварительная (без заказчика) — показываем warning.
  bool get isOverallScorePreliminary => hasOverallScore && !isOverallScoreFinal;

  factory TenderScore.fromJson(Map<String, dynamic> json) {
    return TenderScore(
      profitability: json['profitability'],
      competition: json['competition'],
      description: json['description'],
      overallScore: json['overallScore'],
      tenderOnlyOverallScore: json['tenderOnlyOverallScore'],
      customerAwareOverallScore: json['customerAwareOverallScore'],
      recommendation: json['recommendation'],
      confidence: json['confidence'],
      summary: json['summary'],
      deepStatus: json['deepStatus'],
      deepAnalyzedAt: json['deepAnalyzedAt'] != null
          ? DateTime.tryParse(json['deepAnalyzedAt'])
          : null,
      tokensUsed: json['tokensUsed'],
      scoreBreakdown: _decodeBreakdown(json['scoreBreakdown']),
      risks: _decodeRisks(json['risks']),
      requirementsForBidder: _decodeRequirements(json['requirementsForBidder']),
      technicalRequirements: _decodeStringList(json['technicalRequirements']),
    );
  }

  static ScoreBreakdown? _decodeBreakdown(dynamic raw) {
    if (raw == null) return null;
    try {
      final obj = raw is String ? jsonDecode(raw) : raw;
      if (obj is Map<String, dynamic>) return ScoreBreakdown.fromJson(obj);
    } catch (_) {}
    return null;
  }

  static List<RiskItem>? _decodeRisks(dynamic raw) {
    if (raw == null) return null;
    try {
      final list = raw is String ? jsonDecode(raw) : raw;
      if (list is List) {
        return list
            .whereType<Map<String, dynamic>>()
            .map(RiskItem.fromJson)
            .toList();
      }
    } catch (_) {}
    return null;
  }

  static List<BidderRequirement>? _decodeRequirements(dynamic raw) {
    if (raw == null) return null;
    try {
      final list = raw is String ? jsonDecode(raw) : raw;
      if (list is List) {
        return list
            .whereType<Map<String, dynamic>>()
            .map(BidderRequirement.fromJson)
            .toList();
      }
    } catch (_) {}
    return null;
  }

  static List<String>? _decodeStringList(dynamic raw) {
    if (raw == null) return null;
    try {
      final list = raw is String ? jsonDecode(raw) : raw;
      if (list is List) {
        return list.map((e) => e?.toString() ?? '').where((s) => s.isNotEmpty).toList();
      }
    } catch (_) {}
    return null;
  }
}

class ScoreBreakdown {
  final ScoreDetail? profitability;
  final ScoreDetail? competition;
  ScoreBreakdown({this.profitability, this.competition});

  factory ScoreBreakdown.fromJson(Map<String, dynamic> json) {
    return ScoreBreakdown(
      profitability: json['profitability'] is Map<String, dynamic>
          ? ScoreDetail.fromJson(json['profitability'])
          : null,
      competition: json['competition'] is Map<String, dynamic>
          ? ScoreDetail.fromJson(json['competition'])
          : null,
    );
  }
}

class ScoreDetail {
  final int total;
  final Map<String, ComponentScore> components;
  ScoreDetail({required this.total, required this.components});

  factory ScoreDetail.fromJson(Map<String, dynamic> json) {
    final compRaw = json['components'];
    final comps = <String, ComponentScore>{};
    if (compRaw is Map<String, dynamic>) {
      compRaw.forEach((key, value) {
        if (value is Map<String, dynamic>) {
          comps[key] = ComponentScore.fromJson(value);
        }
      });
    }
    return ScoreDetail(
      total: (json['total'] as num?)?.toInt() ?? 0,
      components: comps,
    );
  }
}

class ComponentScore {
  final int score;
  final String? reasoning;
  ComponentScore({required this.score, this.reasoning});

  factory ComponentScore.fromJson(Map<String, dynamic> json) {
    return ComponentScore(
      score: (json['score'] as num?)?.toInt() ?? 0,
      reasoning: json['reasoning'],
    );
  }
}

class RiskItem {
  final String category;
  final String severity;
  final String text;
  RiskItem({required this.category, required this.severity, required this.text});

  factory RiskItem.fromJson(Map<String, dynamic> json) {
    return RiskItem(
      category: json['category']?.toString() ?? '',
      severity: json['severity']?.toString() ?? '',
      text: json['text']?.toString() ?? '',
    );
  }
}

class BidderRequirement {
  final String requirement;
  final bool isCritical;
  BidderRequirement({required this.requirement, required this.isCritical});

  factory BidderRequirement.fromJson(Map<String, dynamic> json) {
    return BidderRequirement(
      requirement: json['requirement']?.toString() ?? '',
      isCritical: json['isCritical'] == true,
    );
  }
}
