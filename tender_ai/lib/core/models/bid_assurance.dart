class BidAssurance {
  bool? required;
  double? amount;     // в ₽ (если задано суммой)
  double? percent;    // % от НМЦК (если задано процентом)
  String? order;
  String? bankDetails;

  BidAssurance({this.required, this.amount, this.percent, this.order, this.bankDetails});

  factory BidAssurance.fromJson(Map<String, dynamic> json) {
    return BidAssurance(
      required: json['required'],
      amount: (json['amount'] as num?)?.toDouble(),
      percent: (json['percent'] as num?)?.toDouble(),
      order: json['order'],
      bankDetails: json['bankDetails'],
    );
  }
}
