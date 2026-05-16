class FinancialAssuranceItem {
  String id;
  String tenderId;
  String category;       // "total" | "extrabudgetary" | "kvr-244" | ...
  int? year;             // null = "На последующие годы"
  double amount;

  FinancialAssuranceItem({
    required this.id,
    required this.tenderId,
    required this.category,
    this.year,
    required this.amount,
  });

  factory FinancialAssuranceItem.fromJson(Map<String, dynamic> json) {
    return FinancialAssuranceItem(
      id: json['id'],
      tenderId: json['tenderId'],
      category: json['category'] ?? '',
      year: json['year'],
      amount: (json['amount'] as num?)?.toDouble() ?? 0,
    );
  }
}
