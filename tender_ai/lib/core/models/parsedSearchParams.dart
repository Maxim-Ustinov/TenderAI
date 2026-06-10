class ParsedSearchParams {
  List<String>? keywords;
  List<String>? regionCodes;
  List<String>? stage;
  List<String>? lawType;
  List<String>? scoreReadiness;
  int? minProfitability;
  int? maxCompetition;
  double? priceFrom;
  double? priceTo;
  String? sort;

  ParsedSearchParams({
    this.keywords,
    this.regionCodes,
    this.stage,
    this.lawType,
    this.scoreReadiness,
    this.minProfitability,
    this.maxCompetition,
    this.priceFrom,
    this.priceTo,
    this.sort,
  });

  factory ParsedSearchParams.fromJson(Map<String, dynamic> json) {
    return ParsedSearchParams(
      keywords: json['keywords'] != null
          ? List<String>.from(json['keywords'])
          : <String>[],
      regionCodes: json['regionCodes'] != null
          ? List<String>.from(json['regionCodes'])
          : <String>[],
      stage: json['stage'] != null
          ? List<String>.from(json['stage'])
          : <String>[],
      lawType: json['lawType'] != null
          ? List<String>.from(json['lawType'])
          : <String>[],
      scoreReadiness: json['scoreReadiness'] != null
          ? List<String>.from(json['scoreReadiness'])
          : <String>[],
      minProfitability: (json['minProfitability'] as num?)?.toInt(),
      maxCompetition: (json['maxCompetition'] as num?)?.toInt(),
      priceFrom: (json['priceFrom'] as num?)?.toDouble(),
      priceTo: (json['priceTo'] as num?)?.toDouble(),
      sort: json['sort'] as String?,
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'keywords': keywords ?? <String>[],
      'regionCodes': regionCodes ?? <String>[],
      'stage': stage ?? <String>[],
      'lawType': lawType ?? <String>[],
      'scoreReadiness': scoreReadiness ?? <String>[],
      'minProfitability': minProfitability,
      'maxCompetition': maxCompetition,
      'priceFrom': priceFrom,
      'priceTo': priceTo,
      'sort': sort,
    };
  }

  bool get isEmpty =>
      (keywords?.isEmpty ?? true) &&
      (regionCodes?.isEmpty ?? true) &&
      (stage?.isEmpty ?? true) &&
      (lawType?.isEmpty ?? true) &&
      (scoreReadiness?.isEmpty ?? true) &&
      minProfitability == null &&
      maxCompetition == null &&
      priceFrom == null &&
      priceTo == null;
}
