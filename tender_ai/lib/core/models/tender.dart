import 'package:tender_ai/core/models/customer.dart';
import 'package:tender_ai/core/models/tender_procedure.dart';
import 'package:tender_ai/core/models/contract_price.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:tender_ai/core/models/tender_lot.dart';
import 'package:tender_ai/core/models/electronic_platform.dart';
import 'package:tender_ai/core/models/contract_execution.dart';
import 'package:tender_ai/core/models/financial_assurance_item.dart';
import 'package:tender_ai/core/models/participant_requirements.dart';
import 'package:tender_ai/core/models/contract_conditions.dart';
import 'package:tender_ai/core/models/execution_assurance.dart';
import 'package:tender_ai/core/models/quality_warranty.dart';

class Tender {
  String id;
  String? externalId;
  String? title;
  String? tenderType;
  String? regionCode;
  String? url;
  String? lawType;
  String? stage;
  DateTime? publishedAt;
  DateTime? updatedAt;

  Customer? customer;
  TenderProcedure? tenderProcedure;
  ContractPrice? contractPrice;
  TenderScore? tenderScore;
  ElectronicPlatform? electronicPlatform;
  String? planGraphPosition;
  ContractExecution? contractExecution;
  ParticipantRequirements? participantRequirements;
  ContractConditions? contractConditions;
  String? nationalRegime;
  ExecutionAssurance? executionAssurance;
  QualityWarranty? qualityWarranty;
  String? bankingSupport;
  List<TenderLot> lots;
  List<FinancialAssuranceItem> financialAssurance;

  Tender({
    required this.id,
    this.externalId,
    this.title,
    this.tenderType,
    this.regionCode,
    this.url,
    this.lawType,
    this.stage,
    this.publishedAt,
    this.updatedAt,
    this.customer,
    this.tenderProcedure,
    this.contractPrice,
    this.tenderScore,
    this.electronicPlatform,
    this.planGraphPosition,
    this.contractExecution,
    this.participantRequirements,
    this.contractConditions,
    this.nationalRegime,
    this.executionAssurance,
    this.qualityWarranty,
    this.bankingSupport,
    this.lots = const [],
    this.financialAssurance = const [],
  });

  factory Tender.fromJson(Map<String, dynamic> json) {
    return Tender(
      id: json['id'],
      externalId: json['externalId'],
      title: json['title'],
      tenderType: json['tenderType'],
      regionCode: json['regionCode'],
      url: json['url'],
      lawType: json['lawType'],
      stage: json['stage'],
      publishedAt: json['publishedAt'] != null
          ? DateTime.parse(json['publishedAt'])
          : null,
      updatedAt: json['updatedAt'] != null
          ? DateTime.parse(json['updatedAt'])
          : null,
      customer: json['customer'] != null
          ? Customer.fromJson(json['customer'])
          : null,
      tenderProcedure: json['tenderProcedure'] != null
          ? TenderProcedure.fromJson(json['tenderProcedure'])
          : null,
      contractPrice: json['contractPrice'] != null
          ? ContractPrice.fromJson(json['contractPrice'])
          : null,
      tenderScore: json['tenderScore'] != null
          ? TenderScore.fromJson(json['tenderScore'])
          : null,
      electronicPlatform: json['electronicPlatform'] != null
          ? ElectronicPlatform.fromJson(json['electronicPlatform'])
          : null,
      planGraphPosition: json['planGraphPosition'],
      contractExecution: json['contractExecution'] != null
          ? ContractExecution.fromJson(json['contractExecution'])
          : null,
      participantRequirements: json['participantRequirements'] != null
          ? ParticipantRequirements.fromJson(json['participantRequirements'])
          : null,
      contractConditions: json['contractConditions'] != null
          ? ContractConditions.fromJson(json['contractConditions'])
          : null,
      nationalRegime: json['nationalRegime'],
      executionAssurance: json['executionAssurance'] != null
          ? ExecutionAssurance.fromJson(json['executionAssurance'])
          : null,
      qualityWarranty: json['qualityWarranty'] != null
          ? QualityWarranty.fromJson(json['qualityWarranty'])
          : null,
      bankingSupport: json['bankingSupport'],
      lots: json['lots'] != null
          ? (json['lots'] as List)
              .map((e) => TenderLot.fromJson(e as Map<String, dynamic>))
              .toList()
          : const [],
      financialAssurance: json['financialAssurance'] != null
          ? (json['financialAssurance'] as List)
              .map((e) => FinancialAssuranceItem.fromJson(e as Map<String, dynamic>))
              .toList()
          : const [],
    );
  }
}
