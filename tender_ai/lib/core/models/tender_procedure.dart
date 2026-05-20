class TenderProcedure {
  DateTime? applicationStartAt;
  DateTime? applicationDeadline;
  DateTime? proposalDate;
  DateTime? determiningSupplierTime;
  String? resultsLocation;

  TenderProcedure({
    this.applicationStartAt,
    this.applicationDeadline,
    this.proposalDate,
    this.determiningSupplierTime,
    this.resultsLocation,
  });

  factory TenderProcedure.fromJson(Map<String, dynamic> json) {
    return TenderProcedure(
      applicationStartAt: json['applicationStartAt'] != null
          ? DateTime.parse(json['applicationStartAt'])
          : null,
      applicationDeadline: json['applicationDeadline'] != null
          ? DateTime.parse(json['applicationDeadline'])
          : null,
      proposalDate: json['proposalDate'] != null
          ? DateTime.parse(json['proposalDate'])
          : null,
      determiningSupplierTime: json['determiningSupplierTime'] != null
          ? DateTime.parse(json['determiningSupplierTime'])
          : null,
      resultsLocation: json['resultsLocation'],
    );
  }
}
