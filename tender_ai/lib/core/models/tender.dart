import 'package:tender_ai/core/models/customer.dart';
import 'package:tender_ai/core/models/tender_procedure.dart';
import 'package:tender_ai/core/models/contract_price.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:tender_ai/core/models/tender_lot.dart';
import 'package:tender_ai/core/models/electronic_platform.dart';
import 'package:tender_ai/core/models/contract_execution.dart';
import 'package:tender_ai/core/models/financial_assurance_item.dart';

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
