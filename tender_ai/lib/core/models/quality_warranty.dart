class QualityWarranty {
  bool? required;
  String? period;
  String? serviceInfo;
  String? producerRequirements;

  QualityWarranty({this.required, this.period, this.serviceInfo, this.producerRequirements});

  factory QualityWarranty.fromJson(Map<String, dynamic> json) {
    return QualityWarranty(
      required: json['required'],
      period: json['period'],
      serviceInfo: json['serviceInfo'],
      producerRequirements: json['producerRequirements'],
    );
  }
}
