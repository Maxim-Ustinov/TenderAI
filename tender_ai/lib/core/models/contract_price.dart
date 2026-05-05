class ContractPrice {
  double? startPrice;
  String? currency;
  String? ikz;

  ContractPrice({
    this.startPrice,
    this.currency,
    this.ikz,
  });

  factory ContractPrice.fromJson(Map<String, dynamic> json) {
    return ContractPrice(
      startPrice: (json['startPrice'] as num?)?.toDouble(),
      currency: json['currency'],
      ikz: json['ikz'],
    );
  }
}
