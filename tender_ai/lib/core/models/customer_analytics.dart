class CustomerAnalytics {
  final CustomerProfile profile;
  final CustomerProfileStats? stats;
  final bool statsLocked;

  CustomerAnalytics({
    required this.profile,
    required this.stats,
    required this.statsLocked,
  });

  factory CustomerAnalytics.fromJson(Map<String, dynamic> json) {
    return CustomerAnalytics(
      profile: CustomerProfile.fromJson(json['profile'] ?? {}),
      stats: json['stats'] == null
          ? null
          : CustomerProfileStats.fromJson(json['stats']),
      statsLocked: json['statsLocked'] == true,
    );
  }
}

class CustomerProfile {
  final String inn;
  final String? kpp;
  final String? ogrn;
  final String? name;
  final String? shortName;
  final String? address;
  final DateTime? registeredAt;
  final List<String> okveds;
  final String? contactEmail;
  final String? contactPhone;
  final DateTime? profileSyncedAt;
  final DateTime? contractsSyncedAt;
  final String? syncStatus;

  CustomerProfile({
    required this.inn,
    this.kpp,
    this.ogrn,
    this.name,
    this.shortName,
    this.address,
    this.registeredAt,
    this.okveds = const [],
    this.contactEmail,
    this.contactPhone,
    this.profileSyncedAt,
    this.contractsSyncedAt,
    this.syncStatus,
  });

  factory CustomerProfile.fromJson(Map<String, dynamic> json) {
    return CustomerProfile(
      inn: json['inn']?.toString() ?? '',
      kpp: json['kpp'],
      ogrn: json['ogrn'],
      name: json['name'],
      shortName: json['shortName'],
      address: json['address'],
      registeredAt: DateTime.tryParse(json['registeredAt']?.toString() ?? ''),
      okveds: (json['okveds'] as List? ?? [])
          .map((e) => e.toString())
          .toList(),
      contactEmail: json['contactEmail'],
      contactPhone: json['contactPhone'],
      profileSyncedAt:
          DateTime.tryParse(json['profileSyncedAt']?.toString() ?? ''),
      contractsSyncedAt:
          DateTime.tryParse(json['contractsSyncedAt']?.toString() ?? ''),
      syncStatus: json['syncStatus'],
    );
  }
}

class CustomerProfileStats {
  final int totalContracts;
  final double totalContractsValue;
  final int contractsLast12Months;
  final double? avgSavingsPercent;
  final double? avgParticipantsPerContract;
  final int uniqueSuppliersCount;
  final double contractsWithoutSavingsPercent;
  final int smpContractsCount;
  final double smpContractsPercent;
  final int terminatedContractsCount;
  final double terminatedContractsPercent;
  final double? avgContractValue;
  final List<CustomerTopSupplier> topSuppliers;
  final List<CustomerTopOkpd> topOkpd;
  final String? aiSummary;
  final int? reliabilityScore;
  final List<String> redFlags;
  final DateTime? aiSummaryGeneratedAt;
  final int aiSummaryBasedOnContractCount;
  final DateTime? calculatedAt;

  CustomerProfileStats({
    required this.totalContracts,
    required this.totalContractsValue,
    required this.contractsLast12Months,
    this.avgSavingsPercent,
    this.avgParticipantsPerContract,
    required this.uniqueSuppliersCount,
    required this.contractsWithoutSavingsPercent,
    required this.smpContractsCount,
    required this.smpContractsPercent,
    required this.terminatedContractsCount,
    required this.terminatedContractsPercent,
    this.avgContractValue,
    this.topSuppliers = const [],
    this.topOkpd = const [],
    this.aiSummary,
    this.reliabilityScore,
    this.redFlags = const [],
    this.aiSummaryGeneratedAt,
    required this.aiSummaryBasedOnContractCount,
    this.calculatedAt,
  });

  factory CustomerProfileStats.fromJson(Map<String, dynamic> json) {
    return CustomerProfileStats(
      totalContracts: (json['totalContracts'] as num?)?.toInt() ?? 0,
      totalContractsValue:
          (json['totalContractsValue'] as num?)?.toDouble() ?? 0,
      contractsLast12Months:
          (json['contractsLast12Months'] as num?)?.toInt() ?? 0,
      avgSavingsPercent: (json['avgSavingsPercent'] as num?)?.toDouble(),
      avgParticipantsPerContract:
          (json['avgParticipantsPerContract'] as num?)?.toDouble(),
      uniqueSuppliersCount:
          (json['uniqueSuppliersCount'] as num?)?.toInt() ?? 0,
      contractsWithoutSavingsPercent:
          (json['contractsWithoutSavingsPercent'] as num?)?.toDouble() ?? 0,
      smpContractsCount: (json['smpContractsCount'] as num?)?.toInt() ?? 0,
      smpContractsPercent:
          (json['smpContractsPercent'] as num?)?.toDouble() ?? 0,
      terminatedContractsCount:
          (json['terminatedContractsCount'] as num?)?.toInt() ?? 0,
      terminatedContractsPercent:
          (json['terminatedContractsPercent'] as num?)?.toDouble() ?? 0,
      avgContractValue: (json['avgContractValue'] as num?)?.toDouble(),
      topSuppliers: (json['topSuppliers'] as List? ?? [])
          .map((e) => CustomerTopSupplier.fromJson(e))
          .toList(),
      topOkpd: (json['topOkpd'] as List? ?? [])
          .map((e) => CustomerTopOkpd.fromJson(e))
          .toList(),
      aiSummary: json['aiSummary'],
      reliabilityScore: (json['reliabilityScore'] as num?)?.toInt(),
      redFlags: (json['redFlags'] as List? ?? [])
          .map((e) => e.toString())
          .toList(),
      aiSummaryGeneratedAt:
          DateTime.tryParse(json['aiSummaryGeneratedAt']?.toString() ?? ''),
      aiSummaryBasedOnContractCount:
          (json['aiSummaryBasedOnContractCount'] as num?)?.toInt() ?? 0,
      calculatedAt: DateTime.tryParse(json['calculatedAt']?.toString() ?? ''),
    );
  }
}

class CustomerTopSupplier {
  final String inn;
  final String? name;
  final int count;
  final double totalValue;

  CustomerTopSupplier({
    required this.inn,
    this.name,
    required this.count,
    required this.totalValue,
  });

  factory CustomerTopSupplier.fromJson(Map<String, dynamic> json) {
    return CustomerTopSupplier(
      inn: json['inn']?.toString() ?? '',
      name: json['name'],
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerTopOkpd {
  final String code;
  final String? name;
  final int count;
  final double totalValue;

  CustomerTopOkpd({
    required this.code,
    this.name,
    required this.count,
    required this.totalValue,
  });

  factory CustomerTopOkpd.fromJson(Map<String, dynamic> json) {
    return CustomerTopOkpd(
      code: json['code']?.toString() ?? '',
      name: json['name'],
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
    );
  }
}
