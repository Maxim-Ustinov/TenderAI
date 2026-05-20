class TenderLot {
  String id;
  String tenderId;
  int lotNumber;
  String? lotExternalId;
  String? title;
  double? startPrice;
  String? currency;
  bool? isCentralized;
  String? okpdCode;
  String? okpdDescription;
  String? okvedCode;
  String? okvedDescription;
  String? unit;
  double? quantity;
  double? pricePerUnit;
  String? detailedDescription;
  bool? hasNationalRegime;
  DateTime? createdAt;
  DateTime? updatedAt;

  TenderLot({
    required this.id,
    required this.tenderId,
    required this.lotNumber,
    this.lotExternalId,
    this.title,
    this.startPrice,
    this.currency,
    this.isCentralized,
    this.okpdCode,
    this.okpdDescription,
    this.okvedCode,
    this.okvedDescription,
    this.unit,
    this.quantity,
    this.pricePerUnit,
    this.detailedDescription,
    this.hasNationalRegime,
    this.createdAt,
    this.updatedAt,
  });

  factory TenderLot.fromJson(Map<String, dynamic> json) {
    return TenderLot(
      id: json['id'],
      tenderId: json['tenderId'],
      lotNumber: (json['lotNumber'] as num).toInt(),
      lotExternalId: json['lotExternalId'],
      title: json['title'],
      startPrice: (json['startPrice'] as num?)?.toDouble(),
      currency: json['currency'],
      isCentralized: json['isCentralized'],
      okpdCode: json['okpdCode'],
      okpdDescription: json['okpdDescription'],
      okvedCode: json['okvedCode'],
      okvedDescription: json['okvedDescription'],
      unit: json['unit'],
      quantity: (json['quantity'] as num?)?.toDouble(),
      pricePerUnit: (json['pricePerUnit'] as num?)?.toDouble(),
      detailedDescription: json['detailedDescription'],
      hasNationalRegime: json['hasNationalRegime'],
      createdAt: json['createdAt'] != null
          ? DateTime.parse(json['createdAt'])
          : null,
      updatedAt: json['updatedAt'] != null
          ? DateTime.parse(json['updatedAt'])
          : null,
    );
  }
}
