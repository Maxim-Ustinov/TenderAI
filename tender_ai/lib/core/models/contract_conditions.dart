class ContractConditions {
  String? deliveryPlace;
  bool? unilateralRefusal;

  ContractConditions({this.deliveryPlace, this.unilateralRefusal});

  factory ContractConditions.fromJson(Map<String, dynamic> json) {
    return ContractConditions(
      deliveryPlace: json['deliveryPlace'],
      unilateralRefusal: json['unilateralRefusal'],
    );
  }
}
