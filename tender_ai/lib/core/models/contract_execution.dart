class ContractExecution {
  String? description;
  String? startDescription;
  DateTime? startDate;
  DateTime? endDate;
  bool? isOwnFunds;

  ContractExecution({
    this.description,
    this.startDescription,
    this.startDate,
    this.endDate,
    this.isOwnFunds,
  });

  factory ContractExecution.fromJson(Map<String, dynamic> json) {
    return ContractExecution(
      description: json['description'],
      startDescription: json['startDescription'],
      startDate: json['startDate'] != null
          ? DateTime.tryParse(json['startDate'])
          : null,
      endDate: json['endDate'] != null
          ? DateTime.tryParse(json['endDate'])
          : null,
      isOwnFunds: json['isOwnFunds'],
    );
  }
}
