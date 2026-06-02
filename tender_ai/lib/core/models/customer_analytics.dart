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
      okveds: (json['okveds'] as List? ?? []).map((e) => e.toString()).toList(),
      contactEmail: json['contactEmail'],
      contactPhone: json['contactPhone'],
      profileSyncedAt: DateTime.tryParse(
        json['profileSyncedAt']?.toString() ?? '',
      ),
      contractsSyncedAt: DateTime.tryParse(
        json['contractsSyncedAt']?.toString() ?? '',
      ),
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
  final CustomerAdvancedStats? advancedStats;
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
    this.advancedStats,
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
      avgParticipantsPerContract: (json['avgParticipantsPerContract'] as num?)
          ?.toDouble(),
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
      advancedStats: json['advancedStats'] is Map
          ? CustomerAdvancedStats.fromJson(
              Map<String, dynamic>.from(json['advancedStats'] as Map),
            )
          : null,
      aiSummary: json['aiSummary'],
      reliabilityScore: (json['reliabilityScore'] as num?)?.toInt(),
      redFlags: (json['redFlags'] as List? ?? [])
          .map((e) => e.toString())
          .toList(),
      aiSummaryGeneratedAt: DateTime.tryParse(
        json['aiSummaryGeneratedAt']?.toString() ?? '',
      ),
      aiSummaryBasedOnContractCount:
          (json['aiSummaryBasedOnContractCount'] as num?)?.toInt() ?? 0,
      calculatedAt: DateTime.tryParse(json['calculatedAt']?.toString() ?? ''),
    );
  }
}

class CustomerAdvancedStats {
  final int version;
  final DateTime? calculatedAt;
  final CustomerDataCompleteness dataCompleteness;
  final List<CustomerMonthlyPoint> contractDynamics;
  final List<CustomerBreakdownItem> lawBreakdown;
  final List<CustomerBreakdownItem> stageBreakdown;
  final List<CustomerBreakdownItem> procurementMethodBreakdown;
  final List<CustomerBreakdownItem> procurementTypeBreakdown;
  final List<CustomerSavingsBucket> savingsHistogram;
  final List<CustomerSupplierAnalyticsItem> suppliers;
  final List<CustomerOkpdAnalyticsItem> okpdGroups;
  final List<CustomerRegionItem> supplierRegions;

  CustomerAdvancedStats({
    required this.version,
    this.calculatedAt,
    required this.dataCompleteness,
    this.contractDynamics = const [],
    this.lawBreakdown = const [],
    this.stageBreakdown = const [],
    this.procurementMethodBreakdown = const [],
    this.procurementTypeBreakdown = const [],
    this.savingsHistogram = const [],
    this.suppliers = const [],
    this.okpdGroups = const [],
    this.supplierRegions = const [],
  });

  factory CustomerAdvancedStats.fromJson(Map<String, dynamic> json) {
    return CustomerAdvancedStats(
      version: (json['version'] as num?)?.toInt() ?? 1,
      calculatedAt: DateTime.tryParse(json['calculatedAt']?.toString() ?? ''),
      dataCompleteness: CustomerDataCompleteness.fromJson(
        Map<String, dynamic>.from(json['dataCompleteness'] as Map? ?? {}),
      ),
      contractDynamics: _parseList(
        json['contractDynamics'],
        CustomerMonthlyPoint.fromJson,
      ),
      lawBreakdown: _parseList(
        json['lawBreakdown'],
        CustomerBreakdownItem.fromJson,
      ),
      stageBreakdown: _parseList(
        json['stageBreakdown'],
        CustomerBreakdownItem.fromJson,
      ),
      procurementMethodBreakdown: _parseList(
        json['procurementMethodBreakdown'],
        CustomerBreakdownItem.fromJson,
      ),
      procurementTypeBreakdown: _parseList(
        json['procurementTypeBreakdown'],
        CustomerBreakdownItem.fromJson,
      ),
      savingsHistogram: _parseList(
        json['savingsHistogram'],
        CustomerSavingsBucket.fromJson,
      ),
      suppliers: _parseList(
        json['suppliers'],
        CustomerSupplierAnalyticsItem.fromJson,
      ),
      okpdGroups: _parseList(
        json['okpdGroups'],
        CustomerOkpdAnalyticsItem.fromJson,
      ),
      supplierRegions: _parseList(
        json['supplierRegions'],
        CustomerRegionItem.fromJson,
      ),
    );
  }
}

class CustomerDataCompleteness {
  final int totalContracts;
  final int detailsParsedContracts;
  final int contractsWithSavingsPercent;
  final int contractsWithSupplier;
  final double detailsParsedPercent;
  final double savingsCoveragePercent;
  final double supplierCoveragePercent;
  final bool isComplete;
  final DateTime? statsCompletedAt;

  CustomerDataCompleteness({
    required this.totalContracts,
    required this.detailsParsedContracts,
    required this.contractsWithSavingsPercent,
    required this.contractsWithSupplier,
    required this.detailsParsedPercent,
    required this.savingsCoveragePercent,
    required this.supplierCoveragePercent,
    required this.isComplete,
    this.statsCompletedAt,
  });

  factory CustomerDataCompleteness.fromJson(Map<String, dynamic> json) {
    return CustomerDataCompleteness(
      totalContracts: (json['totalContracts'] as num?)?.toInt() ?? 0,
      detailsParsedContracts:
          (json['detailsParsedContracts'] as num?)?.toInt() ?? 0,
      contractsWithSavingsPercent:
          (json['contractsWithSavingsPercent'] as num?)?.toInt() ?? 0,
      contractsWithSupplier:
          (json['contractsWithSupplier'] as num?)?.toInt() ?? 0,
      detailsParsedPercent:
          (json['detailsParsedPercent'] as num?)?.toDouble() ?? 0,
      savingsCoveragePercent:
          (json['savingsCoveragePercent'] as num?)?.toDouble() ?? 0,
      supplierCoveragePercent:
          (json['supplierCoveragePercent'] as num?)?.toDouble() ?? 0,
      isComplete: json['isComplete'] == true,
      statsCompletedAt: DateTime.tryParse(
        json['statsCompletedAt']?.toString() ?? '',
      ),
    );
  }
}

class CustomerMonthlyPoint {
  final int year;
  final int month;
  final int count;
  final double totalValue;

  CustomerMonthlyPoint({
    required this.year,
    required this.month,
    required this.count,
    required this.totalValue,
  });

  factory CustomerMonthlyPoint.fromJson(Map<String, dynamic> json) {
    return CustomerMonthlyPoint(
      year: (json['year'] as num?)?.toInt() ?? 0,
      month: (json['month'] as num?)?.toInt() ?? 0,
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerBreakdownItem {
  final String key;
  final String label;
  final int count;
  final double totalValue;
  final double countPercent;
  final double valuePercent;

  CustomerBreakdownItem({
    required this.key,
    required this.label,
    required this.count,
    required this.totalValue,
    required this.countPercent,
    required this.valuePercent,
  });

  factory CustomerBreakdownItem.fromJson(Map<String, dynamic> json) {
    return CustomerBreakdownItem(
      key: json['key']?.toString() ?? '',
      label: json['label']?.toString() ?? '',
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
      countPercent: (json['countPercent'] as num?)?.toDouble() ?? 0,
      valuePercent: (json['valuePercent'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerSavingsBucket {
  final String key;
  final String label;
  final double? fromPercent;
  final double? toPercent;
  final int count;
  final double percent;
  final double totalValue;

  CustomerSavingsBucket({
    required this.key,
    required this.label,
    this.fromPercent,
    this.toPercent,
    required this.count,
    required this.percent,
    required this.totalValue,
  });

  factory CustomerSavingsBucket.fromJson(Map<String, dynamic> json) {
    return CustomerSavingsBucket(
      key: json['key']?.toString() ?? '',
      label: json['label']?.toString() ?? '',
      fromPercent: (json['fromPercent'] as num?)?.toDouble(),
      toPercent: (json['toPercent'] as num?)?.toDouble(),
      count: (json['count'] as num?)?.toInt() ?? 0,
      percent: (json['percent'] as num?)?.toDouble() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerSupplierAnalyticsItem {
  final String inn;
  final String? name;
  final int count;
  final double totalValue;
  final double valueSharePercent;

  CustomerSupplierAnalyticsItem({
    required this.inn,
    this.name,
    required this.count,
    required this.totalValue,
    required this.valueSharePercent,
  });

  factory CustomerSupplierAnalyticsItem.fromJson(Map<String, dynamic> json) {
    return CustomerSupplierAnalyticsItem(
      inn: json['inn']?.toString() ?? '',
      name: json['name']?.toString(),
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
      valueSharePercent: (json['valueSharePercent'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerOkpdAnalyticsItem {
  final String code;
  final String? name;
  final int count;
  final double totalValue;
  final double valueSharePercent;

  CustomerOkpdAnalyticsItem({
    required this.code,
    this.name,
    required this.count,
    required this.totalValue,
    required this.valueSharePercent,
  });

  factory CustomerOkpdAnalyticsItem.fromJson(Map<String, dynamic> json) {
    return CustomerOkpdAnalyticsItem(
      code: json['code']?.toString() ?? '',
      name: json['name']?.toString(),
      count: (json['count'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
      valueSharePercent: (json['valueSharePercent'] as num?)?.toDouble() ?? 0,
    );
  }
}

class CustomerRegionItem {
  final String code;
  final String name;
  final int supplierCount;
  final int contractCount;
  final double totalValue;
  final double supplierSharePercent;
  final double valueSharePercent;

  CustomerRegionItem({
    required this.code,
    required this.name,
    required this.supplierCount,
    required this.contractCount,
    required this.totalValue,
    required this.supplierSharePercent,
    required this.valueSharePercent,
  });

  factory CustomerRegionItem.fromJson(Map<String, dynamic> json) {
    return CustomerRegionItem(
      code: json['code']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      supplierCount: (json['supplierCount'] as num?)?.toInt() ?? 0,
      contractCount: (json['contractCount'] as num?)?.toInt() ?? 0,
      totalValue: (json['totalValue'] as num?)?.toDouble() ?? 0,
      supplierSharePercent:
          (json['supplierSharePercent'] as num?)?.toDouble() ?? 0,
      valueSharePercent: (json['valueSharePercent'] as num?)?.toDouble() ?? 0,
    );
  }
}

List<T> _parseList<T>(dynamic raw, T Function(Map<String, dynamic>) fromJson) {
  return (raw as List? ?? [])
      .whereType<Map>()
      .map((e) => fromJson(Map<String, dynamic>.from(e)))
      .toList();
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
