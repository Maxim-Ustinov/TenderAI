class ExecutionAssurance {
  bool? required;
  double? percent;
  String? order;
  String? bankDetails;

  ExecutionAssurance({this.required, this.percent, this.order, this.bankDetails});

  factory ExecutionAssurance.fromJson(Map<String, dynamic> json) {
    return ExecutionAssurance(
      required: json['required'],
      percent: (json['percent'] as num?)?.toDouble(),
      order: json['order'],
      bankDetails: json['bankDetails'],
    );
  }
}
