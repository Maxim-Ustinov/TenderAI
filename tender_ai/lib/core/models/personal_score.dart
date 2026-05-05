class PersonalScore {
  String tenderId;
  int winChance;
  String reasoning;

  PersonalScore({
    required this.tenderId,
    required this.winChance,
    required this.reasoning,
  });

  factory PersonalScore.fromJson(Map<String, dynamic> json) {
    return PersonalScore(
      tenderId: json['tenderId'],
      winChance: json['winChance'],
      reasoning: json['reasoning'] ?? '',
    );
  }
}
