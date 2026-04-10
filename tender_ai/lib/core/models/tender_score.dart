class TenderScore
{
  String? profitability;
  String? competition;
  String? winChance;
  String? reasoning;

  TenderScore({
    this.profitability,
    this.competition,
    this.reasoning,
    this.winChance,
  });

  factory TenderScore.fromJson(Map<String, dynamic> json) {
  return TenderScore(
    profitability: json['profitability'],
    competition: json['competition'],
    winChance: json['winChance'],
    reasoning: json['reasoning'],
  );
}

}