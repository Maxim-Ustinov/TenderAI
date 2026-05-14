class ParsedSearchParams {
  List<String>? keywords;
  List<String>? regionCodes;
  List<String>? stage;
  List<String>? lawType;
  int? minProfitability;
  int? maxCompetition;
  double? priceFrom;
  double? priceTo;

  ParsedSearchParams({
    this.keywords,
    this.regionCodes,
    this.stage,
    this.lawType,
    this.minProfitability,
    this.maxCompetition,
    this.priceFrom,
    this.priceTo,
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
      minProfitability: (json['minProfitability'] as num?)?.toInt(),
      maxCompetition: (json['maxCompetition'] as num?)?.toInt(),
      priceFrom: (json['priceFrom'] as num?)?.toDouble(),
      priceTo: (json['priceTo'] as num?)?.toDouble(),
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'keywords': keywords ?? <String>[],
      'regionCodes': regionCodes ?? <String>[],
      'stage': stage ?? <String>[],
      'lawType': lawType ?? <String>[],
      'minProfitability': minProfitability,
      'maxCompetition': maxCompetition,
      'priceFrom': priceFrom,
      'priceTo': priceTo,
    };
  }

  bool get isEmpty =>
      (keywords?.isEmpty ?? true) &&
      (regionCodes?.isEmpty ?? true) &&
      (stage?.isEmpty ?? true) &&
      (lawType?.isEmpty ?? true) &&
      minProfitability == null &&
      maxCompetition == null &&
      priceFrom == null &&
      priceTo == null;
}
