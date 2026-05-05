class TenderScore {
  int? profitability;
  int? competition;
  String? description;

  TenderScore({
    this.profitability,
    this.competition,
    this.description,
  });

  factory TenderScore.fromJson(Map<String, dynamic> json) {
    return TenderScore(
      profitability: json['profitability'],
      competition: json['competition'],
      description: json['description'],
    );
  }
}
