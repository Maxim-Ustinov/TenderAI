class ParsedSearchParams
{
    List<String>? keywords = [];
    List<String>? regionCodes = [];
    List<String>? stage = [];
    List<String>? lawType = [];
    String? minProfitability; // "high", "medium", "low"
    double? priceFrom;
    double? priceTo;

    ParsedSearchParams({
      this.keywords,
      this.regionCodes,
      this.stage,
      this.lawType,
      this.minProfitability,
      this.priceFrom,
      this.priceTo,
    });

    factory ParsedSearchParams.fromJson(Map<String, dynamic> json)
    {
      return ParsedSearchParams
      (
        keywords: json['keywords'] != null ? List<String>.from(json['keywords']) : null,
        regionCodes: json['regionCodes'] != null ? List<String>.from(json['regionCodes']) : null,
        stage: json['stage'] != null ? List<String>.from(json['stage']) : null,
        lawType: json['lawType'] != null ? List<String>.from(json['lawType']) : null,
        minProfitability: json['minProfitability'],
        priceFrom: json['priceFrom']?.toDouble(),
        priceTo: json['priceTo']?.toDouble(),
      );
    }

    Map<String, dynamic> toJson() {
  return {
    'keywords': keywords,
    'regionCodes': regionCodes,
    'stage': stage,
    'lawType': lawType,
    'minProfitability': minProfitability,
    'priceFrom': priceFrom,
    'priceTo': priceTo,
  };
}
    
}