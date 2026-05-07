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
      tenderId: json['tenderId']?.toString() ?? '',
      winChance: (json['winChance'] as num?)?.toInt() ?? 0,
      reasoning: json['reasoning'] ?? '',
    );
  }
}
