class ParticipantRequirements {
  List<String>? privileges;
  List<String>? requirements;
  String? additionalInfo;

  ParticipantRequirements({this.privileges, this.requirements, this.additionalInfo});

  factory ParticipantRequirements.fromJson(Map<String, dynamic> json) {
    return ParticipantRequirements(
      privileges: (json['privileges'] as List?)?.map((e) => e.toString()).toList(),
      requirements: (json['requirements'] as List?)?.map((e) => e.toString()).toList(),
      additionalInfo: json['additionalInfo'],
    );
  }
}
