import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/customer.dart';
import 'package:tender_ai/core/models/customer_analytics.dart';
import 'package:tender_ai/core/services/customer_service.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/core/models/tender_procedure.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/models/tender_lot.dart';
import 'package:tender_ai/core/models/electronic_platform.dart';
import 'package:tender_ai/core/models/contract_execution.dart';
import 'package:tender_ai/core/models/financial_assurance_item.dart';
import 'package:tender_ai/core/models/participant_requirements.dart';
import 'package:tender_ai/core/models/contract_conditions.dart';
import 'package:tender_ai/core/models/bid_assurance.dart';
import 'package:tender_ai/core/models/execution_assurance.dart';
import 'package:tender_ai/core/models/quality_warranty.dart';
import 'package:tender_ai/core/models/tender_document.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:tender_ai/core/constants/region_map.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/features/customers/customer_screen.dart';
import 'package:url_launcher/url_launcher.dart';

// Самодостаточный экран тендера: лента отдаёт лёгкий объект (без лотов/документов/
// обеспечения), поэтому показываем его мгновенно как плейсхолдер и догружаем полный
// тендер по id. Публичный конструктор не меняется — вызовы остаются прежними.
class TenderScreen extends StatefulWidget {
  final Tender tender;
  final PersonalScore? personalScore;

  const TenderScreen({super.key, required this.tender, this.personalScore});

  @override
  State<TenderScreen> createState() => _TenderScreenState();
}

class _TenderScreenState extends State<TenderScreen> {
  late Tender _tender = widget.tender;

  @override
  void initState() {
    super.initState();
    _loadFull();
  }

  Future<void> _loadFull() async {
    try {
      final full = await TenderService().getTenderById(widget.tender.id);
      if (!mounted) return;
      setState(() => _tender = full);
    } catch (e) {
      // ignore: avoid_print
      print('[tender_screen] getTenderById failed: $e');
      // Оставляем переданный объект — карточные поля уже на экране.
    }
  }

  @override
  Widget build(BuildContext context) =>
      _TenderDetailView(tender: _tender, personalScore: widget.personalScore);
}

class _TenderDetailView extends StatelessWidget {
  final Tender tender;
  final PersonalScore? personalScore;

  const _TenderDetailView({required this.tender, this.personalScore});

  String _formatPrice(double? price) {
    if (price == null) return '—';
    final str = price.toStringAsFixed(0);
    return str.replaceAllMapped(
      RegExp(r'(\d)(?=(\d{3})+(?!\d))'),
      (m) => '${m[1]} ',
    );
  }

  String _formatDate(DateTime? date) {
    if (date == null) return '—';
    return '${date.day.toString().padLeft(2, '0')}.'
        '${date.month.toString().padLeft(2, '0')}.'
        '${date.year}';
  }

  ({Color fg, Color bg, Color border, String? badge}) _deadlineColors(
    AppPalette p,
    DateTime? d,
  ) {
    if (d == null) {
      return (fg: p.inkDim, bg: p.surface2, border: p.border, badge: null);
    }
    final days = _calendarDaysUntil(d);
    if (days <= 3) {
      return (
        fg: p.red,
        bg: p.red.withValues(alpha: 0.14),
        border: p.red.withValues(alpha: 0.25),
        badge: days < 0 ? 'истёк' : days == 0 ? 'сегодня' : '$days дн',
      );
    }
    if (days <= 10) {
      return (
        fg: p.orange,
        bg: p.orange.withValues(alpha: 0.14),
        border: p.orange.withValues(alpha: 0.25),
        badge: '$days дн',
      );
    }
    return (fg: p.inkDim, bg: p.surface2, border: p.border, badge: '$days дн');
  }

  int _calendarDaysUntil(DateTime date) {
    // date из API — UTC; сравниваем в локальном календаре пользователя, иначе
    // восточные пояса/вечерний UTC дают off-by-one в бейдже дедлайна.
    final local = date.toLocal();
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final target = DateTime(local.year, local.month, local.day);
    return target.difference(today).inDays;
  }

  String? _regionLabel(Customer? customer) {
    final region = customer?.region;
    if (region != null && region.isNotEmpty) return region;

    final code = tender.regionCode;
    if (code == null || code.isEmpty) return null;
    return RegionMap.nameOf(code) ?? code;
  }

  String? _formatDateTime(DateTime? date) {
    if (date == null) return null;
    final datePart = _formatDate(date);
    final hasTime = date.hour != 0 || date.minute != 0;
    if (!hasTime) return datePart;
    return '$datePart ${date.hour.toString().padLeft(2, '0')}:'
        '${date.minute.toString().padLeft(2, '0')}';
  }

  bool _hasVisibleRows(List<(String, String?)> rows) =>
      rows.any((r) => r.$2 != null && r.$2!.isNotEmpty && r.$2 != '—');

  List<Widget> _officialSections(
    AppPalette p,
    Customer? customer,
    TenderProcedure? procedure,
  ) {
    final widgets = <Widget>[];
    final region = _regionLabel(customer);

    final detailsRows = <(String, String?)>[
      ('Заказчик', customer?.organization),
      ('ИНН', customer?.inn),
      ('Закон', tender.lawType),
      ('Способ закупки', tender.tenderType),
      ('Этап', tender.stage),
      ('Регион', region),
      ('Первоисточник', tender.sourcePlatform),
      ('Место поставки', tender.contractConditions?.deliveryPlace),
      ('Дата публикации', _formatDateTime(tender.publishedAt)),
      ('Обновлено', _formatDateTime(tender.updatedAt)),
      ('Извещение №', tender.externalId),
    ];

    widgets.addAll([
      _SectionHead(
        icon: Icons.list_alt_rounded,
        iconColor: p.inkDim,
        title: 'ДЕТАЛИ ЗАКУПКИ',
      ),
      const SizedBox(height: 10),
      _DetailsCard(rows: detailsRows),
      const SizedBox(height: 18),
    ]);

    if (tender.lots.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.layers_rounded,
          iconColor: p.accent,
          title: tender.lots.length > 1
              ? 'ИНФОРМАЦИЯ ОБ ОБЪЕКТЕ ЗАКУПКИ (${tender.lots.length})'
              : 'ИНФОРМАЦИЯ ОБ ОБЪЕКТЕ ЗАКУПКИ',
        ),
        const SizedBox(height: 10),
        for (var i = 0; i < tender.lots.length; i++) ...[
          _LotCard(lot: tender.lots[i], formatPrice: _formatPrice),
          if (i < tender.lots.length - 1) const SizedBox(height: 10),
        ],
        const SizedBox(height: 18),
      ]);
    }

    final procedureRows = <(String, String?)>[
      (
        'Дата и время начала подачи заявок',
        _formatDateTime(procedure?.applicationStartAt),
      ),
      (
        'Дата и время окончания подачи заявок',
        _formatDateTime(procedure?.applicationDeadline),
      ),
      ('Дата проведения процедуры', _formatDateTime(procedure?.proposalDate)),
      (
        'Дата подведения итогов',
        _formatDateTime(procedure?.determiningSupplierTime),
      ),
      ('Место подведения итогов', procedure?.resultsLocation),
    ];
    final hasPlatform =
        tender.electronicPlatform != null ||
        (tender.planGraphPosition != null &&
            tender.planGraphPosition!.isNotEmpty);
    final hasProcedure = _hasVisibleRows(procedureRows);

    if (hasProcedure || hasPlatform) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.event_note_rounded,
          iconColor: p.green,
          title: 'ПОРЯДОК РАЗМЕЩЕНИЯ ЗАКАЗА',
        ),
        const SizedBox(height: 10),
      ]);
      if (hasProcedure) {
        widgets.add(_DetailsCard(rows: procedureRows));
      }
      if (hasPlatform) {
        if (hasProcedure) widgets.add(const SizedBox(height: 10));
        widgets.add(
          _PlatformCard(
            platform: tender.electronicPlatform,
            planGraphPosition: tender.planGraphPosition,
          ),
        );
      }
      widgets.add(const SizedBox(height: 18));
    }

    if (customer != null && _hasContactsData(customer)) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.contact_mail_rounded,
          iconColor: p.accent,
          title: 'КОНТАКТНАЯ ИНФОРМАЦИЯ',
        ),
        const SizedBox(height: 10),
        _ContactsCard(customer: customer),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.documents.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.folder_rounded,
          iconColor: p.accent,
          title: 'ДОКУМЕНТЫ ЗАКУПКИ (${tender.documents.length})',
        ),
        const SizedBox(height: 10),
        _DocumentsCard(documents: tender.documents),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.contractExecution != null &&
        _hasExecutionData(tender.contractExecution!)) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.event_available_rounded,
          iconColor: p.green,
          title: 'СРОКИ ИСПОЛНЕНИЯ',
        ),
        const SizedBox(height: 10),
        _ContractExecutionCard(exec: tender.contractExecution!),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.financialAssurance.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.account_balance_wallet_rounded,
          iconColor: p.accent,
          title: 'ФИНАНСОВОЕ ОБЕСПЕЧЕНИЕ',
        ),
        const SizedBox(height: 10),
        _FinancialAssuranceCard(
          items: tender.financialAssurance,
          formatPrice: _formatPrice,
        ),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.participantRequirements != null &&
        _hasRequirementsData(tender.participantRequirements!)) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.verified_user_rounded,
          iconColor: p.gold,
          title: 'ТРЕБОВАНИЯ К УЧАСТНИКАМ',
        ),
        const SizedBox(height: 10),
        _ParticipantRequirementsCard(req: tender.participantRequirements!),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.contractConditions != null &&
        _hasContractConditionsData(tender.contractConditions!)) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.assignment_rounded,
          iconColor: p.accent,
          title: 'УСЛОВИЯ КОНТРАКТА',
        ),
        const SizedBox(height: 10),
        _ContractConditionsCard(cond: tender.contractConditions!),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.nationalRegime != null && tender.nationalRegime!.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.public_rounded,
          iconColor: p.inkDim,
          title: 'НАЦИОНАЛЬНЫЙ РЕЖИМ',
        ),
        const SizedBox(height: 10),
        _NationalRegimeCard(text: tender.nationalRegime!),
        const SizedBox(height: 18),
      ]);
    }

    // Обеспечения показываем всегда: при отсутствии данных выводим «Не указано»
    // (в тендерплане поле присутствует всегда, а не исчезает из карточки).
    final hasBid =
        tender.bidAssurance != null &&
        _hasBidAssuranceData(tender.bidAssurance!);
    widgets.addAll([
      _SectionHead(
        icon: Icons.lock_clock_rounded,
        iconColor: p.accent,
        title: 'ОБЕСПЕЧЕНИЕ ЗАЯВКИ',
      ),
      const SizedBox(height: 10),
      hasBid
          ? _BidAssuranceCard(
              assurance: tender.bidAssurance!,
              formatPrice: _formatPrice,
            )
          : const _NotSpecifiedCard(),
      const SizedBox(height: 18),
    ]);

    final hasExec =
        tender.executionAssurance != null &&
        _hasExecutionAssuranceData(tender.executionAssurance!);
    widgets.addAll([
      _SectionHead(
        icon: Icons.shield_rounded,
        iconColor: p.gold,
        title: 'ОБЕСПЕЧЕНИЕ ИСПОЛНЕНИЯ',
      ),
      const SizedBox(height: 10),
      hasExec
          ? _ExecutionAssuranceCard(assurance: tender.executionAssurance!)
          : const _NotSpecifiedCard(),
      const SizedBox(height: 18),
    ]);

    if (tender.qualityWarranty != null &&
        _hasQualityWarrantyData(tender.qualityWarranty!)) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.verified_rounded,
          iconColor: p.green,
          title: 'ГАРАНТИЯ КАЧЕСТВА',
        ),
        const SizedBox(height: 10),
        _QualityWarrantyCard(warranty: tender.qualityWarranty!),
        const SizedBox(height: 18),
      ]);
    }

    if (tender.bankingSupport != null && tender.bankingSupport!.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.account_balance_rounded,
          iconColor: p.inkDim,
          title: 'БАНКОВСКОЕ СОПРОВОЖДЕНИЕ',
        ),
        const SizedBox(height: 10),
        _SimpleTextCard(text: tender.bankingSupport!),
        const SizedBox(height: 18),
      ]);
    }

    return widgets;
  }

  List<Widget> _aiSections(AppPalette p, bool isPro) {
    final widgets = <Widget>[];

    if (tender.tenderScore != null) {
      // Глубокий блок (Рекомендация + Сводка) — PRO. Free видит тизер; пока
      // анализа нет (pending/null) — «готовится».
      if (tender.tenderScore!.hasAnalysis) {
        if (isPro) {
          widgets.addAll([
            _SectionHead(
              icon: Icons.workspace_premium_rounded,
              iconColor: p.accent2,
              title: tender.tenderScore!.isOverallScoreFinal
                  ? 'РЕКОМЕНДАЦИЯ AI · ПОЛНЫЙ АНАЛИЗ'
                  : 'РЕКОМЕНДАЦИЯ AI · ПРЕДВАРИТЕЛЬНО',
            ),
            const SizedBox(height: 10),
            _OverallScoreCard(score: tender.tenderScore!),
            const SizedBox(height: 18),
          ]);
          if (tender.tenderScore!.summary != null) {
            widgets.addAll([
              _SectionHead(
                icon: Icons.description_outlined,
                iconColor: p.inkDim,
                title: 'СВОДКА AI',
              ),
              const SizedBox(height: 10),
              _SummaryCard(text: tender.tenderScore!.summary!),
              const SizedBox(height: 18),
            ]);
          }
        } else {
          widgets.addAll([
            const _ProAnalysisTeaser(),
            const SizedBox(height: 18),
          ]);
        }
      } else {
        widgets.addAll([
          const _AnalyzingNote(),
          const SizedBox(height: 18),
        ]);
      }

      // AI-ОЦЕНКА (балл + короткое «почему») — Free; только при наличии анализа.
      if (tender.tenderScore!.hasAnalysis) {
        widgets.addAll([
          _SectionHead(
            icon: Icons.auto_awesome,
            iconColor: p.accent2,
            title: 'AI-ОЦЕНКА ТЕНДЕРА',
          ),
          const SizedBox(height: 10),
          _AiScoreCard(score: tender.tenderScore!),
          const SizedBox(height: 18),
        ]);
      }

      // Разбор оценки — PRO.
      if (isPro && tender.tenderScore!.scoreBreakdown != null) {
        widgets.addAll([
          _SectionHead(
            icon: Icons.analytics_outlined,
            iconColor: p.inkDim,
            title: 'РАЗБОР AI-ОЦЕНКИ',
          ),
          const SizedBox(height: 10),
          _ScoreBreakdownCard(breakdown: tender.tenderScore!.scoreBreakdown!),
          const SizedBox(height: 18),
        ]);
      }
    }

    if (personalScore != null) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.gps_fixed_rounded,
          iconColor: p.gold,
          title: 'ПЕРСОНАЛЬНЫЙ ПРОГНОЗ',
        ),
        const SizedBox(height: 10),
        _PersonalScoreCard(score: personalScore!),
        const SizedBox(height: 18),
      ]);
    }

    if (isPro &&
        tender.tenderScore?.risks != null &&
        tender.tenderScore!.risks!.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.warning_amber_rounded,
          iconColor: p.red,
          title: 'РИСКИ AI',
        ),
        const SizedBox(height: 10),
        _RisksCard(risks: tender.tenderScore!.risks!),
        const SizedBox(height: 18),
      ]);
    }

    if (isPro &&
        tender.tenderScore?.requirementsForBidder != null &&
        tender.tenderScore!.requirementsForBidder!.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.fact_check_outlined,
          iconColor: p.accent2,
          title: 'ТРЕБОВАНИЯ К УЧАСТНИКУ AI',
        ),
        const SizedBox(height: 10),
        _RequirementsCard(items: tender.tenderScore!.requirementsForBidder!),
        const SizedBox(height: 18),
      ]);
    }

    if (isPro &&
        tender.tenderScore?.technicalRequirements != null &&
        tender.tenderScore!.technicalRequirements!.isNotEmpty) {
      widgets.addAll([
        _SectionHead(
          icon: Icons.settings_outlined,
          iconColor: p.inkDim,
          title: 'ТЕХНИЧЕСКИЕ ТРЕБОВАНИЯ AI',
        ),
        const SizedBox(height: 10),
        _TechRequirementsCard(
          items: tender.tenderScore!.technicalRequirements!,
        ),
        const SizedBox(height: 18),
      ]);
    }

    return widgets;
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final price = tender.contractPrice;
    final procedure = tender.tenderProcedure;
    final customer = tender.customer;
    final deadline = procedure?.applicationDeadline;
    final deadlineColors = _deadlineColors(p, deadline);

    return Scaffold(
      backgroundColor: p.bg,
      body: SafeArea(
        bottom: false,
        child: Stack(
          children: [
            Positioned.fill(
              bottom: 90,
              child: ListView(
                padding: const EdgeInsets.fromLTRB(18, 64, 18, 24),
                children: [
                  Wrap(
                    spacing: 6,
                    runSpacing: 6,
                    children: [
                      if (tender.lawType != null)
                        _Tag(text: tender.lawType!, kind: _TagKind.law),
                      if ((customer?.region ?? tender.regionCode) != null)
                        _Tag(
                          text: (customer?.region ?? tender.regionCode)!,
                          kind: _TagKind.normal,
                        ),
                      if (tender.stage != null)
                        _Tag(text: tender.stage!, kind: _TagKind.stage),
                    ],
                  ),
                  const SizedBox(height: 14),
                  Text(
                    tender.title ?? 'Без названия',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 22,
                      fontWeight: FontWeight.w800,
                      letterSpacing: -0.4,
                      color: p.ink,
                      height: 1.25,
                    ),
                  ),
                  const SizedBox(height: 14),
                  if (customer?.organization != null)
                    _CustomerBlock(
                      name: customer!.organization!,
                      inn: customer.inn,
                      publishedAt: tender.publishedAt,
                      onTap: customer.inn == null || customer.inn!.isEmpty
                          ? null
                          : () => Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) =>
                                    CustomerScreen(inn: customer.inn!),
                              ),
                            ),
                    ),
                  if (customer?.inn != null && customer!.inn!.isNotEmpty) ...[
                    const SizedBox(height: 10),
                    _CustomerContextCard(inn: customer.inn!),
                  ],
                  const SizedBox(height: 18),
                  _PriceCard(
                    price: _formatPrice(price?.startPrice),
                    currency: price?.currency ?? '₽',
                    deadline: deadline,
                    deadlineColors: deadlineColors,
                  ),
                  // §9 two-stage: предупреждение «оценка предварительная», пока
                  // customer-aware итог не готов (Free — всегда: бэк шлёт preliminary).
                  if (tender.tenderScore?.isOverallScorePreliminary == true)
                    FutureBuilder<bool>(
                      future: TokenStorage().getHasActivePro(),
                      builder: (context, snapshot) {
                        if (!snapshot.hasData) return const SizedBox.shrink();
                        return Padding(
                          padding: const EdgeInsets.only(top: 10),
                          child: _PreliminaryScoreBanner(isPro: snapshot.data!),
                        );
                      },
                    ),
                  const SizedBox(height: 10),
                  _AssuranceSummary(
                    bid: tender.bidAssurance,
                    execution: tender.executionAssurance,
                  ),
                  const SizedBox(height: 18),
                  ..._officialSections(p, customer, procedure),
                  FutureBuilder<bool>(
                    future: TokenStorage().getHasActivePro(),
                    builder: (context, snapshot) {
                      if (!snapshot.hasData) {
                        return const SizedBox.shrink();
                      }
                      return Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: _aiSections(p, snapshot.data!),
                      );
                    },
                  ),
                ],
              ),
            ),
            Positioned(
              top: 0,
              left: 0,
              right: 0,
              child: Container(
                color: p.bg,
                padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
                child: Row(
                  children: [
                    _AppBarBtn(
                      icon: Icons.arrow_back_rounded,
                      onTap: () => Navigator.of(context).maybePop(),
                    ),
                    const SizedBox(width: 6),
                    Expanded(
                      child: Center(
                        child: Text(
                          'Тендер',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 14,
                            fontWeight: FontWeight.w700,
                            color: p.inkDim,
                            letterSpacing: 0.5,
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 6),
                    _AppBarBtn(
                      icon: Icons.star_rounded,
                      color: p.gold,
                      onTap: () {},
                    ),
                    const SizedBox(width: 6),
                    _AppBarBtn(icon: Icons.share_outlined, onTap: () {}),
                  ],
                ),
              ),
            ),
            Positioned(
              left: 0,
              right: 0,
              bottom: 0,
              child: Container(
                padding: const EdgeInsets.fromLTRB(18, 14, 18, 22),
                decoration: BoxDecoration(
                  gradient: LinearGradient(
                    begin: Alignment.topCenter,
                    end: Alignment.bottomCenter,
                    colors: [Colors.transparent, p.bg],
                    stops: const [0.0, 0.4],
                  ),
                ),
                child: SizedBox(
                  height: 54,
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(14),
                      gradient: LinearGradient(
                        begin: Alignment.topCenter,
                        end: Alignment.bottomCenter,
                        colors: [const Color(0xFF5A86FF), p.accent],
                      ),
                      boxShadow: [
                        BoxShadow(
                          color: p.accent.withValues(alpha: 0.4),
                          blurRadius: 20,
                          offset: const Offset(0, 8),
                        ),
                      ],
                    ),
                    child: Material(
                      color: Colors.transparent,
                      child: InkWell(
                        borderRadius: BorderRadius.circular(14),
                        onTap: () async {
                          if (tender.url == null) return;
                          final uri = Uri.parse(tender.url!);
                          final ok = await launchUrl(
                            uri,
                            mode: LaunchMode.externalApplication,
                          );
                          if (!ok && context.mounted) {
                            ScaffoldMessenger.of(context).showAppSnackBar(
                              const SnackBar(
                                content: Text('Не удалось открыть ссылку'),
                                duration: Duration(seconds: 2),
                              ),
                            );
                          }
                        },
                        child: const Center(
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              Icon(
                                Icons.open_in_new_rounded,
                                size: 18,
                                color: Colors.white,
                              ),
                              SizedBox(width: 8),
                              Text(
                                'Открыть на сайте',
                                style: TextStyle(
                                  fontFamily: 'Manrope',
                                  fontWeight: FontWeight.w700,
                                  fontSize: 15,
                                  color: Colors.white,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

enum _TagKind { normal, law, stage }

class _Tag extends StatelessWidget {
  const _Tag({required this.text, required this.kind});
  final String text;
  final _TagKind kind;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    late Color fg, bg, border;
    switch (kind) {
      case _TagKind.law:
        fg = p.accent2;
        bg = p.accent2.withValues(alpha: 0.10);
        border = p.accent2.withValues(alpha: 0.22);
        break;
      case _TagKind.stage:
        fg = p.green;
        bg = p.green.withValues(alpha: 0.10);
        border = p.green.withValues(alpha: 0.22);
        break;
      case _TagKind.normal:
        fg = p.inkDim;
        bg = p.surface2;
        border = p.border;
    }
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(7),
        border: Border.all(color: border),
      ),
      child: Text(
        text.toUpperCase(),
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 10,
          fontWeight: FontWeight.w700,
          letterSpacing: 0.3,
          color: fg,
        ),
      ),
    );
  }
}

class _AppBarBtn extends StatelessWidget {
  const _AppBarBtn({required this.icon, this.color, required this.onTap});
  final IconData icon;
  final Color? color;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Material(
      color: p.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(color: p.border),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: SizedBox(
          width: 40,
          height: 40,
          child: Icon(icon, size: 18, color: color ?? p.ink),
        ),
      ),
    );
  }
}

// ============================================================
// CUSTOMER CONTEXT CARD — per-tender «win-контекст» по заказчику.
// Лениво грузит аналитику, рисует тон + ключевые сигналы, ведёт
// в полный портрет (CustomerScreen). Логика сигналов = _VerdictCard.
// ============================================================

enum _CtxTone { good, neutral, caution, bad, unknown }

class _CtxSig {
  final String name;
  final String status;
  final String? value;
  final _CtxTone tone;
  const _CtxSig(this.name, this.status, this.value, this.tone);
}

class _CustomerContextCard extends StatefulWidget {
  const _CustomerContextCard({required this.inn});
  final String inn;

  @override
  State<_CustomerContextCard> createState() => _CustomerContextCardState();
}

class _CustomerContextCardState extends State<_CustomerContextCard> {
  bool _loading = true;
  bool _error = false;
  bool _locked = false;
  CustomerProfileStats? _stats;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final analytics = await CustomerService().getByInn(widget.inn);
      if (!mounted) return;
      setState(() {
        _locked = analytics.statsLocked;
        _stats = analytics.stats;
        _loading = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _error = true;
        _loading = false;
      });
    }
  }

  void _openProfile() {
    Navigator.push(
      context,
      MaterialPageRoute(builder: (_) => CustomerScreen(inn: widget.inn)),
    );
  }

  // ---------- форматирование ----------
  String _fmtPct(double v) {
    if (v == v.truncateToDouble()) return '${v.toInt()}%';
    return '${v.toStringAsFixed(1).replaceAll('.', ',')}%';
  }

  Color _col(AppPalette p, _CtxTone t) {
    switch (t) {
      case _CtxTone.good:
        return p.green;
      case _CtxTone.caution:
        return p.orange;
      case _CtxTone.bad:
        return p.red;
      case _CtxTone.neutral:
        return p.inkDim;
      case _CtxTone.unknown:
        return p.inkMute;
    }
  }

  // ---------- сигналы ----------
  _CtxSig _competition(CustomerProfileStats s) {
    final avg = s.avgParticipantsPerContract;
    if (avg != null) {
      if (avg <= 2) {
        return _CtxSig(
          'Конкуренция',
          'Низкая',
          avg.toStringAsFixed(1),
          _CtxTone.good,
        );
      }
      if (avg <= 4) {
        return _CtxSig(
          'Конкуренция',
          'Средняя',
          avg.toStringAsFixed(1),
          _CtxTone.neutral,
        );
      }
      return _CtxSig(
        'Конкуренция',
        'Высокая',
        avg.toStringAsFixed(1),
        _CtxTone.caution,
      );
    }
    final w = s.contractsWithoutSavingsPercent;
    if (w >= 70) {
      return _CtxSig('Конкуренция', 'Низкая', _fmtPct(w), _CtxTone.good);
    }
    if (w >= 30) {
      return _CtxSig('Конкуренция', 'Средняя', _fmtPct(w), _CtxTone.neutral);
    }
    return _CtxSig('Конкуренция', 'Высокая', _fmtPct(w), _CtxTone.caution);
  }

  _CtxSig _savings(CustomerProfileStats s) {
    final v = s.avgSavingsPercent;
    if (v == null) {
      return const _CtxSig('Снижение', 'Нет данных', null, _CtxTone.unknown);
    }
    if (v < 5) return _CtxSig('Снижение', 'Слабое', _fmtPct(v), _CtxTone.good);
    if (v <= 20) {
      return _CtxSig('Снижение', 'Умеренное', _fmtPct(v), _CtxTone.caution);
    }
    return _CtxSig('Снижение', 'Сильное', _fmtPct(v), _CtxTone.bad);
  }

  _CtxSig _concentration(CustomerProfileStats s) {
    double? share;
    final adv = s.advancedStats?.suppliers;
    if (adv != null && adv.isNotEmpty) {
      share = adv.first.valueSharePercent;
    } else if (s.topSuppliers.isNotEmpty && s.totalContractsValue > 0) {
      share = s.topSuppliers.first.totalValue / s.totalContractsValue * 100;
    }
    if (share == null) {
      return const _CtxSig(
        'Концентрация',
        'Нет данных',
        null,
        _CtxTone.unknown,
      );
    }
    if (share < 30) {
      return _CtxSig('Концентрация', 'Низкая', _fmtPct(share), _CtxTone.good);
    }
    if (share <= 60) {
      return _CtxSig(
        'Концентрация',
        'Средняя',
        _fmtPct(share),
        _CtxTone.caution,
      );
    }
    return _CtxSig('Концентрация', 'Высокая', _fmtPct(share), _CtxTone.bad);
  }

  _CtxSig _reliability(CustomerProfileStats s) {
    final score = s.reliabilityScore;
    final term = s.terminatedContractsPercent;
    if (score != null) {
      _CtxTone tone;
      if (score >= 70) {
        tone = _CtxTone.good;
      } else if (score >= 40) {
        tone = _CtxTone.caution;
      } else {
        tone = _CtxTone.bad;
      }
      if (term > 10 && tone == _CtxTone.good) tone = _CtxTone.caution;
      final status = tone == _CtxTone.good
          ? 'Высокая'
          : tone == _CtxTone.caution
          ? 'Средняя'
          : 'Низкая';
      return _CtxSig('Надёжность', status, '$score/100', tone);
    }
    _CtxTone tone;
    if (term < 3) {
      tone = _CtxTone.good;
    } else if (term <= 10) {
      tone = _CtxTone.caution;
    } else {
      tone = _CtxTone.bad;
    }
    final status = tone == _CtxTone.good
        ? 'Высокая'
        : tone == _CtxTone.caution
        ? 'Средняя'
        : 'Низкая';
    return _CtxSig('Надёжность', status, _fmtPct(term), tone);
  }

  _CtxSig _smp(CustomerProfileStats s) {
    final v = s.smpContractsPercent;
    if (v >= 30) {
      return _CtxSig('Малый бизнес', 'Активно', _fmtPct(v), _CtxTone.good);
    }
    if (v >= 10) {
      return _CtxSig('Малый бизнес', 'Иногда', _fmtPct(v), _CtxTone.caution);
    }
    return _CtxSig('Малый бизнес', 'Редко', _fmtPct(v), _CtxTone.bad);
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;

    // Ошибка — карточки нет.
    if (_error) return const SizedBox.shrink();

    // Загрузка — компактный плейсхолдер.
    if (_loading) {
      return Container(
        decoration: BoxDecoration(
          color: p.surface,
          borderRadius: BorderRadius.circular(14),
          border: Border.all(color: p.border),
        ),
        padding: const EdgeInsets.all(14),
        child: Row(
          children: [
            SizedBox(
              width: 16,
              height: 16,
              child: CircularProgressIndicator(
                strokeWidth: 2,
                valueColor: AlwaysStoppedAnimation(p.inkMute),
              ),
            ),
            const SizedBox(width: 10),
            Text(
              'Анализируем заказчика…',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w600,
                color: p.inkDim,
              ),
            ),
          ],
        ),
      );
    }

    // Free-юзер: тизер-строка в Pro.
    if (_locked) {
      return Material(
        color: Colors.transparent,
        child: InkWell(
          onTap: _openProfile,
          borderRadius: BorderRadius.circular(14),
          child: Container(
            decoration: BoxDecoration(
              color: p.surface,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: p.border),
            ),
            padding: const EdgeInsets.all(14),
            child: Row(
              children: [
                Container(
                  width: 32,
                  height: 32,
                  decoration: BoxDecoration(
                    color: p.gold.withValues(alpha: 0.14),
                    borderRadius: BorderRadius.circular(9),
                    border: Border.all(color: p.gold.withValues(alpha: 0.28)),
                  ),
                  child: Icon(Icons.lock_rounded, size: 16, color: p.gold),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    'Аналитика заказчика — в Pro',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w700,
                      color: p.ink,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Icon(Icons.chevron_right_rounded, size: 22, color: p.inkMute),
              ],
            ),
          ),
        ),
      );
    }

    // Нет статистики — прячем.
    final s = _stats;
    if (s == null) return const SizedBox.shrink();

    final collectionComplete =
        s.advancedStats?.dataCompleteness.isComplete == true;

    // Сбор по заказчику завершён, но контрактов у него нет вовсе — это финальное
    // состояние, а не процесс. Иначе «собирается» висело бы вечно у заказчиков
    // без истории (и противоречило бы customer-aware оценке, которая уже готова).
    if (collectionComplete && s.totalContracts == 0) {
      return Material(
        color: Colors.transparent,
        child: InkWell(
          onTap: _openProfile,
          borderRadius: BorderRadius.circular(14),
          child: Container(
            decoration: BoxDecoration(
              color: p.surface,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: p.border),
            ),
            padding: const EdgeInsets.all(14),
            child: Row(
              children: [
                Icon(Icons.info_outline_rounded, size: 18, color: p.inkMute),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    'У заказчика нет истории контрактов',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w700,
                      color: p.inkDim,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Icon(Icons.chevron_right_rounded, size: 22, color: p.inkMute),
              ],
            ),
          ),
        ),
      );
    }

    // Пока данные заказчика не собраны полностью — не показываем вердикт из
    // неполных чисел. Тап ведёт в профиль, где виден прогресс сбора.
    final ready = collectionComplete && s.totalContracts > 0;
    if (!ready) {
      return Material(
        color: Colors.transparent,
        child: InkWell(
          onTap: _openProfile,
          borderRadius: BorderRadius.circular(14),
          child: Container(
            decoration: BoxDecoration(
              color: p.surface,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: p.border),
            ),
            padding: const EdgeInsets.all(14),
            child: Row(
              children: [
                Icon(
                  Icons.hourglass_empty_rounded,
                  size: 18,
                  color: p.inkMute,
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    'Данные о заказчике собираются',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w700,
                      color: p.inkDim,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Icon(Icons.chevron_right_rounded, size: 22, color: p.inkMute),
              ],
            ),
          ),
        ),
      );
    }

    final competition = _competition(s);
    final savings = _savings(s);
    final concentration = _concentration(s);
    final reliability = _reliability(s);
    final smp = _smp(s);
    final signals = [competition, savings, concentration, reliability, smp];

    final bad = signals.where((x) => x.tone == _CtxTone.bad).length;
    final caution = signals.where((x) => x.tone == _CtxTone.caution).length;

    String toneText;
    _CtxTone toneLevel;
    if (bad >= 2) {
      toneText = 'Высокие риски';
      toneLevel = _CtxTone.bad;
    } else if (bad == 1 || caution >= 2) {
      toneText = 'С осторожностью';
      toneLevel = _CtxTone.caution;
    } else {
      toneText = 'Скорее благоприятный заказчик';
      toneLevel = _CtxTone.good;
    }
    final toneColor = _col(p, toneLevel);

    // Сюда доходим только с собранными данными (гейт выше) — «предварительно»
    // лишь при малой выборке.
    final preliminary = s.totalContracts < 10;

    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: _openProfile,
        borderRadius: BorderRadius.circular(14),
        child: Container(
          decoration: BoxDecoration(
            color: p.surface,
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: p.border),
          ),
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // Заголовок: тон-точка + метка + тон + шеврон
              Row(
                children: [
                  Container(
                    width: 9,
                    height: 9,
                    decoration: BoxDecoration(
                      color: toneColor,
                      shape: BoxShape.circle,
                      boxShadow: [
                        BoxShadow(
                          color: toneColor.withValues(alpha: 0.45),
                          blurRadius: 6,
                          spreadRadius: 0.5,
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 9),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'ЗАКАЗЧИК',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 9.5,
                            fontWeight: FontWeight.w800,
                            letterSpacing: 0.8,
                            color: p.inkDim,
                          ),
                        ),
                        const SizedBox(height: 2),
                        Text(
                          toneText,
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 14.5,
                            fontWeight: FontWeight.w800,
                            color: toneColor,
                            height: 1.2,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 8),
                  Icon(Icons.chevron_right_rounded, size: 22, color: p.inkMute),
                ],
              ),
              const SizedBox(height: 13),

              // Два главных сигнала
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(child: _cell(p, competition)),
                  Container(
                    width: 1,
                    height: 34,
                    color: p.borderSoft,
                    margin: const EdgeInsets.symmetric(horizontal: 12),
                  ),
                  Expanded(child: _cell(p, reliability)),
                ],
              ),
              const SizedBox(height: 12),

              // Остальные три — точками
              Wrap(
                spacing: 14,
                runSpacing: 6,
                children: [
                  _dot(p, savings),
                  _dot(p, concentration),
                  _dot(p, smp),
                ],
              ),

              if (preliminary) ...[
                const SizedBox(height: 10),
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(
                      Icons.info_outline_rounded,
                      size: 12,
                      color: p.inkMute,
                    ),
                    const SizedBox(width: 5),
                    Expanded(
                      child: Text(
                        'Оценка предварительная — мало данных',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 10.5,
                          fontWeight: FontWeight.w600,
                          color: p.inkMute,
                          height: 1.3,
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }

  // Главный сигнал: имя + статус (цветом) + число.
  Widget _cell(AppPalette p, _CtxSig s) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          s.name.toUpperCase(),
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 9.5,
            fontWeight: FontWeight.w700,
            letterSpacing: 0.4,
            color: p.inkDim,
          ),
        ),
        const SizedBox(height: 3),
        Row(
          crossAxisAlignment: CrossAxisAlignment.baseline,
          textBaseline: TextBaseline.alphabetic,
          children: [
            Flexible(
              child: Text(
                s.status,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: FontWeight.w800,
                  color: _col(p, s.tone),
                ),
              ),
            ),
            if (s.value != null) ...[
              const SizedBox(width: 5),
              Text(
                s.value!,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w700,
                  color: p.inkDim,
                ),
              ),
            ],
          ],
        ),
      ],
    );
  }

  // Второстепенный сигнал: цветная точка + подпись.
  Widget _dot(AppPalette p, _CtxSig s) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(
          width: 7,
          height: 7,
          decoration: BoxDecoration(
            color: _col(p, s.tone),
            shape: BoxShape.circle,
          ),
        ),
        const SizedBox(width: 5),
        Text(
          s.name,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 11,
            fontWeight: FontWeight.w600,
            color: p.inkDim,
          ),
        ),
      ],
    );
  }
}

class _CustomerBlock extends StatelessWidget {
  const _CustomerBlock({
    required this.name,
    required this.inn,
    required this.publishedAt,
    this.onTap,
  });
  final String name;
  final String? inn;
  final DateTime? publishedAt;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final parts = <String>[];
    if (inn != null) parts.add('ИНН $inn');
    if (publishedAt != null) {
      parts.add(
        'Опубликовано ${publishedAt!.day.toString().padLeft(2, '0')}.'
        '${publishedAt!.month.toString().padLeft(2, '0')}.${publishedAt!.year}',
      );
    }
    return Material(
      color: p.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(color: p.border),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(
                  color: p.accent.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: p.accent.withValues(alpha: 0.22)),
                ),
                child: Icon(
                  Icons.account_balance_outlined,
                  size: 18,
                  color: p.accent2,
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      name,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 13,
                        fontWeight: FontWeight.w700,
                        color: p.ink,
                      ),
                    ),
                    if (parts.isNotEmpty) ...[
                      const SizedBox(height: 2),
                      Text(
                        parts.join(' · '),
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w500,
                          color: p.inkDim,
                        ),
                      ),
                    ],
                  ],
                ),
              ),
              if (onTap != null) ...[
                const SizedBox(width: 8),
                Icon(Icons.chevron_right_rounded, size: 22, color: p.inkMute),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

// Баннер «оценка предварительная» (§9 two-stage). Текст второй строки зависит
// от тарифа: Pro ждёт статистику заказчика, Free упирается в PRO-гейт.
class _PreliminaryScoreBanner extends StatelessWidget {
  const _PreliminaryScoreBanner({required this.isPro});
  final bool isPro;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final detail = isPro
        ? 'Полная оценка будет доступна после завершения сбора и анализа '
              'статистики заказчика.'
        : 'Полный анализ тендера доступен только для PRO.';
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.fromLTRB(12, 11, 12, 11),
      decoration: BoxDecoration(
        color: p.orange.withValues(alpha: 0.12),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.orange.withValues(alpha: 0.28)),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(Icons.warning_amber_rounded, size: 16, color: p.orange),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              'Внимание! Оценка тендера предварительная, так как основана '
              'на неполных данных. $detail',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12.5,
                fontWeight: FontWeight.w600,
                color: p.ink,
                height: 1.45,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _PriceCard extends StatelessWidget {
  const _PriceCard({
    required this.price,
    required this.currency,
    required this.deadline,
    required this.deadlineColors,
  });
  final String price;
  final String currency;
  final DateTime? deadline;
  final ({Color fg, Color bg, Color border, String? badge}) deadlineColors;

  // Дедлайн из API — UTC; показываем в локальном поясе, чтобы дата совпадала с
  // бейджем (его _calendarDaysUntil тоже локальный) и не было off-by-one.
  static String _fullDate(DateTime date) {
    final d = date.toLocal();
    return '${d.day.toString().padLeft(2, '0')}.'
        '${d.month.toString().padLeft(2, '0')}.'
        '${d.year}';
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.all(18),
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: const Alignment(-1, -1),
          end: const Alignment(1, 1),
          colors: [
            p.accent.withValues(alpha: 0.14),
            p.accent.withValues(alpha: 0.04),
          ],
        ),
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: p.accent.withValues(alpha: 0.25)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            'НАЧАЛЬНАЯ ЦЕНА КОНТРАКТА',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 10,
              fontWeight: FontWeight.w800,
              letterSpacing: 1.0,
              color: p.accent2,
            ),
          ),
          const SizedBox(height: 6),
          RichText(
            text: TextSpan(
              style: const TextStyle(fontFamily: 'Manrope'),
              children: [
                TextSpan(
                  text: price,
                  style: TextStyle(
                    fontSize: 32,
                    fontWeight: FontWeight.w800,
                    letterSpacing: -0.6,
                    color: p.ink,
                  ),
                ),
                TextSpan(
                  text: ' $currency',
                  style: TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w600,
                    color: p.inkDim,
                  ),
                ),
              ],
            ),
          ),
          if (deadline != null) ...[
            const SizedBox(height: 14),
            Container(
              padding: const EdgeInsets.only(top: 14),
              decoration: BoxDecoration(
                border: Border(top: BorderSide(color: p.borderSoft, width: 1)),
              ),
              child: Row(
                children: [
                  Container(
                    width: 36,
                    height: 36,
                    decoration: BoxDecoration(
                      color: deadlineColors.bg,
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: deadlineColors.border),
                    ),
                    child: Icon(
                      Icons.schedule_rounded,
                      size: 18,
                      color: deadlineColors.fg,
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Подача заявок до',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 11,
                            fontWeight: FontWeight.w500,
                            color: p.inkDim,
                          ),
                        ),
                        const SizedBox(height: 1),
                        Text(
                          _fullDate(deadline!),
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 14,
                            fontWeight: FontWeight.w700,
                            color: p.ink,
                          ),
                        ),
                      ],
                    ),
                  ),
                  if (deadlineColors.badge != null)
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 10,
                        vertical: 5,
                      ),
                      decoration: BoxDecoration(
                        color: deadlineColors.bg,
                        borderRadius: BorderRadius.circular(8),
                        border: Border.all(color: deadlineColors.border),
                      ),
                      child: Text(
                        deadlineColors.badge!,
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w800,
                          color: deadlineColors.fg,
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ],
        ],
      ),
    );
  }
}

// Компактная сводка обеспечений рядом с ценой (как в тендерплане): два пилла
// «Обеспечение заявки / контракта» с процентом (или суммой / «—»).
class _AssuranceSummary extends StatelessWidget {
  const _AssuranceSummary({required this.bid, required this.execution});
  final BidAssurance? bid;
  final ExecutionAssurance? execution;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: _AssurancePill(
            label: 'Обеспечение заявки',
            value: _bidValue(),
          ),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: _AssurancePill(
            label: 'Обеспечение контракта',
            value: _execValue(),
          ),
        ),
      ],
    );
  }

  String _bidValue() {
    final b = bid;
    if (b != null && b.percent != null) return '${_fmtPct(b.percent!)}%';
    if (b != null && b.amount != null) return _fmtMoney(b.amount!);
    if (b?.required == false) return 'Не требуется';
    return '—';
  }

  String _execValue() {
    final e = execution;
    if (e != null && e.percent != null) return '${_fmtPct(e.percent!)}%';
    if (e?.required == false) return 'Не требуется';
    return '—';
  }

  static String _fmtPct(double v) => v == v.truncateToDouble()
      ? v.toInt().toString()
      : v.toString().replaceAll('.', ',');

  static String _fmtMoney(double v) {
    final s = v
        .toStringAsFixed(0)
        .replaceAllMapped(RegExp(r'(\d)(?=(\d{3})+(?!\d))'), (m) => '${m[1]} ');
    return '$s ₽';
  }
}

class _AssurancePill extends StatelessWidget {
  const _AssurancePill({required this.label, required this.value});
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: p.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label.toUpperCase(),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 9.5,
              fontWeight: FontWeight.w700,
              letterSpacing: 0.4,
              color: p.inkDim,
            ),
          ),
          const SizedBox(height: 3),
          Text(
            value,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 15,
              fontWeight: FontWeight.w800,
              color: p.ink,
            ),
          ),
        ],
      ),
    );
  }
}

class _SectionHead extends StatelessWidget {
  const _SectionHead({
    required this.icon,
    required this.iconColor,
    required this.title,
  });
  final IconData icon;
  final Color iconColor;
  final String title;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Row(
      children: [
        Icon(icon, size: 14, color: iconColor),
        const SizedBox(width: 8),
        Expanded(
          child: Text(
            title,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w800,
              letterSpacing: 1.2,
              color: p.inkDim,
            ),
          ),
        ),
      ],
    );
  }
}

class _ProAnalysisTeaser extends StatelessWidget {
  const _ProAnalysisTeaser();

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Row(
        children: [
          Icon(Icons.lock_rounded, size: 18, color: p.accent2),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              'Полный AI-анализ доступен в Pro',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w700,
                color: p.ink,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _AnalyzingNote extends StatelessWidget {
  const _AnalyzingNote();

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: p.surface2,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Row(
        children: [
          SizedBox(
            width: 16,
            height: 16,
            child: CircularProgressIndicator(
              strokeWidth: 2,
              valueColor: AlwaysStoppedAnimation(p.inkMute),
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              'AI-анализ готовится',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w700,
                color: p.inkDim,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _AiScoreCard extends StatelessWidget {
  const _AiScoreCard({required this.score});
  final TenderScore score;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: _Metric(
                  label: 'Выгодность',
                  value: score.profitability,
                  color: p.green,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: _Metric(
                  label: 'Конкуренция',
                  value: score.competition,
                  color: p.orange,
                ),
              ),
            ],
          ),
          // description != summary — не дублируем текст СВОДКИ. Старые тендеры
          // могли сохранить description == summary до фикса DeepAnalysisJob.
          if (score.description != null &&
              score.description!.isNotEmpty &&
              score.description != score.summary) ...[
            const SizedBox(height: 14),
            Container(
              padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
              decoration: BoxDecoration(
                color: p.accent.withValues(alpha: 0.08),
                borderRadius: const BorderRadius.only(
                  topRight: Radius.circular(10),
                  bottomRight: Radius.circular(10),
                ),
                border: Border(left: BorderSide(color: p.accent, width: 2)),
              ),
              child: Text(
                score.description!,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w500,
                  color: p.ink,
                  height: 1.5,
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _Metric extends StatelessWidget {
  const _Metric({
    required this.label,
    required this.value,
    required this.color,
  });
  final String label;
  final int? value;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final pct = ((value ?? 0).clamp(0, 100)) / 100.0;
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: p.surface2,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: p.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label.toUpperCase(),
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 10,
              fontWeight: FontWeight.w700,
              letterSpacing: 0.5,
              color: p.inkDim,
            ),
          ),
          const SizedBox(height: 6),
          RichText(
            text: TextSpan(
              style: const TextStyle(fontFamily: 'Manrope'),
              children: [
                TextSpan(
                  text: value?.toString() ?? '—',
                  style: TextStyle(
                    fontSize: 24,
                    fontWeight: FontWeight.w800,
                    letterSpacing: -0.4,
                    color: color,
                    height: 1,
                  ),
                ),
                TextSpan(
                  text: '/100',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: p.inkDim,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 8),
          ClipRRect(
            borderRadius: BorderRadius.circular(3),
            child: Stack(
              children: [
                Container(height: 4, color: p.inkMute.withValues(alpha: 0.15)),
                FractionallySizedBox(
                  widthFactor: pct,
                  child: Container(
                    height: 4,
                    decoration: BoxDecoration(color: color),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _PersonalScoreCard extends StatelessWidget {
  const _PersonalScoreCard({required this.score});
  final PersonalScore score;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final pct = (score.winChance.clamp(0, 100)) / 100.0;
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [
            p.gold.withValues(alpha: 0.10),
            p.gold.withValues(alpha: 0.04),
          ],
        ),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.gold.withValues(alpha: 0.28)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 42,
                height: 42,
                decoration: BoxDecoration(
                  color: p.gold.withValues(alpha: 0.18),
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: p.gold.withValues(alpha: 0.32)),
                ),
                child: Icon(Icons.gps_fixed_rounded, size: 20, color: p.gold),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'ШАНС ПОБЕДЫ',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 10,
                        fontWeight: FontWeight.w800,
                        letterSpacing: 1.0,
                        color: p.gold,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      '${score.winChance}%',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 22,
                        fontWeight: FontWeight.w800,
                        letterSpacing: -0.4,
                        color: p.ink,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          ClipRRect(
            borderRadius: BorderRadius.circular(4),
            child: Stack(
              children: [
                Container(height: 6, color: p.inkMute.withValues(alpha: 0.15)),
                FractionallySizedBox(
                  widthFactor: pct,
                  child: Container(
                    height: 6,
                    decoration: BoxDecoration(
                      gradient: LinearGradient(
                        colors: [p.gold, const Color(0xFFFFD08A)],
                      ),
                      boxShadow: [
                        BoxShadow(
                          color: p.gold.withValues(alpha: 0.5),
                          blurRadius: 10,
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
          if (score.reasoning.isNotEmpty) ...[
            const SizedBox(height: 10),
            Text(
              score.reasoning,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w500,
                color: p.ink,
                height: 1.5,
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _DetailsCard extends StatelessWidget {
  const _DetailsCard({required this.rows});
  final List<(String, String?)> rows;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final visible = rows
        .where((r) => r.$2 != null && r.$2!.isNotEmpty && r.$2 != '—')
        .toList();
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Column(
        children: [
          for (var i = 0; i < visible.length; i++)
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
              decoration: BoxDecoration(
                border: Border(
                  bottom: i == visible.length - 1
                      ? BorderSide.none
                      : BorderSide(color: p.borderSoft),
                ),
              ),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  // Лейбл — гибкий, переносится без обрезки
                  Expanded(
                    flex: 4,
                    child: Text(
                      visible[i].$1,
                      softWrap: true,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12,
                        fontWeight: FontWeight.w500,
                        color: p.inkDim,
                        height: 1.3,
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  // Значение — больше места, переносится по словам,
                  // высота строки растёт по содержимому
                  Expanded(
                    flex: 6,
                    child: Text(
                      visible[i].$2!,
                      softWrap: true,
                      textAlign: TextAlign.right,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                        color: p.ink,
                        height: 1.35,
                      ),
                    ),
                  ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

bool _hasExecutionData(ContractExecution e) =>
    (e.startDescription != null && e.startDescription!.isNotEmpty) ||
    e.startDate != null ||
    e.endDate != null ||
    e.isOwnFunds != null ||
    (e.description != null && e.description!.isNotEmpty);

class _ContractExecutionCard extends StatelessWidget {
  const _ContractExecutionCard({required this.exec});
  final ContractExecution exec;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final rows = <(String, String)>[];

    if (exec.startDate != null) {
      rows.add(('Начало исполнения', _formatDate(exec.startDate!)));
    } else if (exec.startDescription != null &&
        exec.startDescription!.isNotEmpty) {
      rows.add(('Начало исполнения', exec.startDescription!));
    }
    if (exec.endDate != null) {
      rows.add(('Срок исполнения', _formatDate(exec.endDate!)));
    }
    if (exec.isOwnFunds != null) {
      rows.add((
        'За счёт собственных средств',
        exec.isOwnFunds! ? 'Да' : 'Нет',
      ));
    }

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (exec.description != null && exec.description!.isNotEmpty) ...[
            Text(
              exec.description!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
                height: 1.4,
              ),
            ),
            if (rows.isNotEmpty) const SizedBox(height: 10),
          ],
          for (var i = 0; i < rows.length; i++) ...[
            if (i > 0) Divider(height: 1, color: p.borderSoft),
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 10),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Text(
                      rows[i].$1,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12,
                        fontWeight: FontWeight.w500,
                        color: p.inkDim,
                      ),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Flexible(
                    child: Text(
                      rows[i].$2,
                      textAlign: TextAlign.right,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        color: p.ink,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ],
      ),
    );
  }

  static String _formatDate(DateTime d) =>
      '${d.day.toString().padLeft(2, '0')}.${d.month.toString().padLeft(2, '0')}.${d.year}';
}

bool _hasRequirementsData(ParticipantRequirements r) =>
    (r.privileges?.isNotEmpty ?? false) ||
    (r.requirements?.isNotEmpty ?? false) ||
    (r.additionalInfo != null && r.additionalInfo!.isNotEmpty);

bool _hasContractConditionsData(ContractConditions c) =>
    (c.deliveryPlace != null && c.deliveryPlace!.isNotEmpty) ||
    c.unilateralRefusal != null;

class _ParticipantRequirementsCard extends StatelessWidget {
  const _ParticipantRequirementsCard({required this.req});
  final ParticipantRequirements req;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final hasPrivileges = req.privileges?.isNotEmpty ?? false;
    final hasReqs = req.requirements?.isNotEmpty ?? false;
    final hasInfo =
        req.additionalInfo != null && req.additionalInfo!.isNotEmpty;

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (hasPrivileges) ...[
            _RequirementsGroup(
              title: 'Преимущества',
              items: req.privileges!,
              color: p.gold,
            ),
          ],
          if (hasReqs) ...[
            if (hasPrivileges) ...[
              const SizedBox(height: 12),
              Divider(height: 1, color: p.borderSoft),
              const SizedBox(height: 12),
            ],
            _RequirementsGroup(
              title: 'Требования к участникам',
              items: req.requirements!,
              color: p.accent,
            ),
          ],
          if (hasInfo) ...[
            if (hasPrivileges || hasReqs) ...[
              const SizedBox(height: 12),
              Divider(height: 1, color: p.borderSoft),
              const SizedBox(height: 12),
            ],
            Text(
              'Дополнительная информация',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w800,
                color: p.inkDim,
                letterSpacing: 0.5,
              ),
            ),
            const SizedBox(height: 6),
            Text(
              req.additionalInfo!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w500,
                color: p.ink,
                height: 1.45,
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _RequirementsGroup extends StatelessWidget {
  const _RequirementsGroup({
    required this.title,
    required this.items,
    required this.color,
  });
  final String title;
  final List<String> items;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          title,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 11,
            fontWeight: FontWeight.w800,
            color: color,
            letterSpacing: 0.5,
          ),
        ),
        const SizedBox(height: 8),
        for (final item in items)
          Padding(
            padding: const EdgeInsets.only(bottom: 6),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  margin: const EdgeInsets.only(top: 5, right: 8),
                  width: 5,
                  height: 5,
                  decoration: BoxDecoration(
                    color: color.withValues(alpha: 0.6),
                    shape: BoxShape.circle,
                  ),
                ),
                Expanded(
                  child: Text(
                    item,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w500,
                      color: p.ink,
                      height: 1.45,
                    ),
                  ),
                ),
              ],
            ),
          ),
      ],
    );
  }
}

class _ContractConditionsCard extends StatelessWidget {
  const _ContractConditionsCard({required this.cond});
  final ContractConditions cond;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (cond.deliveryPlace != null && cond.deliveryPlace!.isNotEmpty) ...[
            Text(
              'Место поставки',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w700,
                color: p.inkDim,
                letterSpacing: 0.3,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              cond.deliveryPlace!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w600,
                color: p.ink,
                height: 1.4,
              ),
            ),
          ],
          if (cond.unilateralRefusal != null) ...[
            if (cond.deliveryPlace != null &&
                cond.deliveryPlace!.isNotEmpty) ...[
              const SizedBox(height: 12),
              Divider(height: 1, color: p.borderSoft),
              const SizedBox(height: 12),
            ],
            Row(
              children: [
                Expanded(
                  child: Text(
                    'Возможность одностороннего отказа',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w500,
                      color: p.inkDim,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 9,
                    vertical: 3,
                  ),
                  decoration: BoxDecoration(
                    color: (cond.unilateralRefusal! ? p.green : p.inkDim)
                        .withValues(alpha: 0.14),
                    borderRadius: BorderRadius.circular(6),
                  ),
                  child: Text(
                    cond.unilateralRefusal! ? 'Да' : 'Нет',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w800,
                      color: cond.unilateralRefusal! ? p.green : p.inkDim,
                    ),
                  ),
                ),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

class _NationalRegimeCard extends StatelessWidget {
  const _NationalRegimeCard({required this.text});
  final String text;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Text(
        text,
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 12.5,
          fontWeight: FontWeight.w500,
          color: p.ink,
          height: 1.5,
        ),
      ),
    );
  }
}

bool _hasBidAssuranceData(BidAssurance b) =>
    b.required != null ||
    b.amount != null ||
    b.percent != null ||
    (b.order != null && b.order!.isNotEmpty) ||
    (b.bankDetails != null && b.bankDetails!.isNotEmpty);

bool _hasExecutionAssuranceData(ExecutionAssurance e) =>
    e.required != null ||
    e.percent != null ||
    (e.order != null && e.order!.isNotEmpty) ||
    (e.bankDetails != null && e.bankDetails!.isNotEmpty);

class _BidAssuranceCard extends StatelessWidget {
  const _BidAssuranceCard({required this.assurance, required this.formatPrice});
  final BidAssurance assurance;
  final String Function(double?) formatPrice;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (assurance.required != null)
            _YesNoRow(label: 'Требуется', value: assurance.required!),
          if (assurance.amount != null)
            _LabelValueRow(
              label: 'Сумма',
              value: '${formatPrice(assurance.amount)} ₽',
              accent: true,
            ),
          if (assurance.percent != null)
            _LabelValueRow(
              label: 'Размер (% от НМЦК)',
              value: '${_formatPercent(assurance.percent!)} %',
              accent: true,
            ),
          if (assurance.order != null && assurance.order!.isNotEmpty) ...[
            const SizedBox(height: 10),
            _StackedRow(label: 'Порядок внесения', value: assurance.order!),
          ],
          if (assurance.bankDetails != null &&
              assurance.bankDetails!.isNotEmpty) ...[
            const SizedBox(height: 12),
            Text(
              'Реквизиты счёта',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w700,
                color: p.inkDim,
                letterSpacing: 0.3,
              ),
            ),
            const SizedBox(height: 4),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: p.surface2,
                borderRadius: BorderRadius.circular(8),
              ),
              child: Text(
                assurance.bankDetails!,
                style: TextStyle(
                  fontFamily: 'JetBrains Mono',
                  fontSize: 12,
                  fontWeight: FontWeight.w500,
                  color: p.ink,
                  height: 1.55,
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }

  static String _formatPercent(double p) {
    if (p == p.truncateToDouble()) return p.toInt().toString();
    return p.toString().replaceAll('.', ',');
  }
}

bool _hasQualityWarrantyData(QualityWarranty w) =>
    w.required != null ||
    (w.period != null && w.period!.isNotEmpty) ||
    (w.serviceInfo != null && w.serviceInfo!.isNotEmpty) ||
    (w.producerRequirements != null && w.producerRequirements!.isNotEmpty);

bool _hasContactsData(Customer c) =>
    (c.organization != null && c.organization!.isNotEmpty) ||
    (c.location != null && c.location!.isNotEmpty) ||
    (c.responsiblePerson != null && c.responsiblePerson!.isNotEmpty) ||
    (c.email != null && c.email!.isNotEmpty) ||
    (c.phoneNumber != null && c.phoneNumber!.isNotEmpty) ||
    (c.fax != null && c.fax!.isNotEmpty) ||
    (c.postalAddress != null && c.postalAddress!.isNotEmpty) ||
    (c.additionalInformation != null && c.additionalInformation!.isNotEmpty);

class _ExecutionAssuranceCard extends StatelessWidget {
  const _ExecutionAssuranceCard({required this.assurance});
  final ExecutionAssurance assurance;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (assurance.required != null)
            _YesNoRow(label: 'Требуется', value: assurance.required!),
          if (assurance.percent != null)
            _LabelValueRow(
              label: 'Размер',
              value: '${_formatPercent(assurance.percent!)} %',
              accent: true,
            ),
          if (assurance.order != null && assurance.order!.isNotEmpty) ...[
            const SizedBox(height: 10),
            _StackedRow(
              label: 'Порядок предоставления',
              value: assurance.order!,
            ),
          ],
          if (assurance.bankDetails != null &&
              assurance.bankDetails!.isNotEmpty) ...[
            const SizedBox(height: 12),
            Text(
              'Платёжные реквизиты',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w700,
                color: p.inkDim,
                letterSpacing: 0.3,
              ),
            ),
            const SizedBox(height: 4),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: p.surface2,
                borderRadius: BorderRadius.circular(8),
              ),
              child: Text(
                assurance.bankDetails!,
                style: TextStyle(
                  fontFamily: 'JetBrains Mono',
                  fontSize: 12,
                  fontWeight: FontWeight.w500,
                  color: p.ink,
                  height: 1.55,
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }

  static String _formatPercent(double p) {
    if (p == p.truncateToDouble()) return p.toInt().toString();
    return p.toString().replaceAll('.', ',');
  }
}

// Карточка-заглушка для секций, которые показываем всегда (обеспечения),
// когда данных в источнике нет.
class _NotSpecifiedCard extends StatelessWidget {
  const _NotSpecifiedCard();

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Text(
        'Не указано',
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 13,
          fontWeight: FontWeight.w500,
          color: p.inkDim,
        ),
      ),
    );
  }
}

class _QualityWarrantyCard extends StatelessWidget {
  const _QualityWarrantyCard({required this.warranty});
  final QualityWarranty warranty;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (warranty.required != null)
            _YesNoRow(label: 'Требуется', value: warranty.required!),
          if (warranty.period != null && warranty.period!.isNotEmpty) ...[
            const SizedBox(height: 10),
            _StackedRow(label: 'Срок гарантии', value: warranty.period!),
          ],
          if (warranty.serviceInfo != null &&
              warranty.serviceInfo!.isNotEmpty) ...[
            const SizedBox(height: 10),
            _StackedRow(
              label: 'Гарантийное обслуживание',
              value: warranty.serviceInfo!,
            ),
          ],
          if (warranty.producerRequirements != null &&
              warranty.producerRequirements!.isNotEmpty) ...[
            const SizedBox(height: 10),
            _StackedRow(
              label: 'Гарантия производителя',
              value: warranty.producerRequirements!,
            ),
          ],
        ],
      ),
    );
  }
}

class _DocumentsCard extends StatelessWidget {
  const _DocumentsCard({required this.documents});
  final List<TenderDocument> documents;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Column(
        children: [
          for (var i = 0; i < documents.length; i++)
            _DocumentRow(doc: documents[i], isLast: i == documents.length - 1),
        ],
      ),
    );
  }
}

class _DocumentRow extends StatelessWidget {
  const _DocumentRow({required this.doc, required this.isLast});
  final TenderDocument doc;
  final bool isLast;

  Future<void> _open(BuildContext context) async {
    final uri = Uri.tryParse(doc.originalUrl);
    if (uri == null) return;
    final ok = await launchUrl(uri, mode: LaunchMode.externalApplication);
    if (!ok && context.mounted) {
      ScaffoldMessenger.of(context).showAppSnackBar(
        const SnackBar(
          content: Text('Не удалось открыть документ'),
          duration: Duration(seconds: 2),
        ),
      );
    }
  }

  IconData _iconForType(String? contentType, String fileName) {
    final lower = (contentType ?? fileName).toLowerCase();
    if (lower.contains('pdf')) return Icons.picture_as_pdf_rounded;
    if (lower.contains('xls') || lower.contains('sheet')) {
      return Icons.grid_on_rounded;
    }
    if (lower.contains('doc') || lower.contains('word')) {
      return Icons.description_rounded;
    }
    if (lower.contains('zip') ||
        lower.contains('rar') ||
        lower.contains('archive')) {
      return Icons.folder_zip_rounded;
    }
    if (lower.contains('image') ||
        lower.contains('png') ||
        lower.contains('jpg')) {
      return Icons.image_rounded;
    }
    return Icons.insert_drive_file_rounded;
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return InkWell(
      onTap: () => _open(context),
      borderRadius: BorderRadius.circular(14),
      child: Container(
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          border: Border(
            bottom: isLast ? BorderSide.none : BorderSide(color: p.borderSoft),
          ),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: p.accent.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(10),
              ),
              child: Icon(
                _iconForType(doc.contentType, doc.fileName),
                color: p.accent,
                size: 18,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (doc.section != null && doc.section!.isNotEmpty)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 3),
                      child: Text(
                        doc.section!,
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 10,
                          fontWeight: FontWeight.w700,
                          color: p.inkDim,
                          letterSpacing: 0.4,
                        ),
                      ),
                    ),
                  Text(
                    doc.fileName,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: p.ink,
                      height: 1.35,
                    ),
                  ),
                  if (doc.description != null && doc.description!.isNotEmpty)
                    Padding(
                      padding: const EdgeInsets.only(top: 3),
                      child: Text(
                        doc.description!,
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w500,
                          color: p.inkMute,
                          height: 1.35,
                        ),
                      ),
                    ),
                ],
              ),
            ),
            const SizedBox(width: 8),
            Icon(Icons.open_in_new_rounded, color: p.inkDim, size: 16),
          ],
        ),
      ),
    );
  }
}

class _ContactsCard extends StatelessWidget {
  const _ContactsCard({required this.customer});
  final Customer customer;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final rows = <(String, String)>[];
    if (customer.organization != null && customer.organization!.isNotEmpty) {
      rows.add(('Организатор', customer.organization!));
    }
    if (customer.location != null && customer.location!.isNotEmpty) {
      rows.add(('Фактический адрес', customer.location!));
    }
    if (customer.postalAddress != null && customer.postalAddress!.isNotEmpty) {
      rows.add(('Почтовый адрес', customer.postalAddress!));
    }
    if (customer.responsiblePerson != null &&
        customer.responsiblePerson!.isNotEmpty) {
      rows.add(('Контакты', customer.responsiblePerson!));
    }
    if (customer.phoneNumber != null && customer.phoneNumber!.isNotEmpty) {
      rows.add(('Телефон', customer.phoneNumber!));
    }
    if (customer.email != null && customer.email!.isNotEmpty) {
      rows.add(('Электронная почта', customer.email!));
    }
    if (customer.fax != null && customer.fax!.isNotEmpty) {
      rows.add(('Факс', customer.fax!));
    }
    if (customer.additionalInformation != null &&
        customer.additionalInformation!.isNotEmpty) {
      rows.add(('Дополнительно', customer.additionalInformation!));
    }

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (var i = 0; i < rows.length; i++) ...[
            if (i > 0) Divider(height: 1, color: p.borderSoft),
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 10),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    rows[i].$1,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w600,
                      color: p.inkDim,
                      letterSpacing: 0.3,
                    ),
                  ),
                  const SizedBox(height: 3),
                  Text(
                    rows[i].$2,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: p.ink,
                      height: 1.4,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _SimpleTextCard extends StatelessWidget {
  const _SimpleTextCard({required this.text});
  final String text;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Text(
        text,
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 13,
          fontWeight: FontWeight.w500,
          color: p.ink,
          height: 1.5,
        ),
      ),
    );
  }
}

class _LabelValueRow extends StatelessWidget {
  const _LabelValueRow({
    required this.label,
    required this.value,
    this.accent = false,
  });
  final String label;
  final String value;
  final bool accent;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(
        children: [
          Expanded(
            child: Text(
              label,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
              ),
            ),
          ),
          Text(
            value,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 14,
              fontWeight: accent ? FontWeight.w800 : FontWeight.w600,
              color: accent ? p.gold : p.ink,
            ),
          ),
        ],
      ),
    );
  }
}

class _YesNoRow extends StatelessWidget {
  const _YesNoRow({required this.label, required this.value});
  final String label;
  final bool value;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final color = value ? p.green : p.inkDim;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(
        children: [
          Expanded(
            child: Text(
              label,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
              ),
            ),
          ),
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
            decoration: BoxDecoration(
              color: color.withValues(alpha: 0.14),
              borderRadius: BorderRadius.circular(6),
            ),
            child: Text(
              value ? 'Да' : 'Нет',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w800,
                color: color,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _StackedRow extends StatelessWidget {
  const _StackedRow({required this.label, required this.value});
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 11,
            fontWeight: FontWeight.w600,
            color: p.inkDim,
            letterSpacing: 0.3,
          ),
        ),
        const SizedBox(height: 3),
        Text(
          value,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 13,
            fontWeight: FontWeight.w600,
            color: p.ink,
            height: 1.4,
          ),
        ),
      ],
    );
  }
}

class _FinancialAssuranceCard extends StatelessWidget {
  const _FinancialAssuranceCard({
    required this.items,
    required this.formatPrice,
  });
  final List<FinancialAssuranceItem> items;
  final String Function(double?) formatPrice;

  static const _categoryLabels = {
    'total': 'Всего',
    'extrabudgetary': 'Внебюджетные средства',
  };

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    // Группировка: category → year (null=Последующие) → amount
    final byCategory = <String, Map<int?, double>>{};
    for (final it in items) {
      byCategory.putIfAbsent(it.category, () => {})[it.year] = it.amount;
    }

    final categories = byCategory.keys.toList()
      ..sort((a, b) {
        int weight(String c) {
          if (c == 'total') return 0;
          if (c == 'extrabudgetary') return 1;
          return 2;
        }

        return weight(a).compareTo(weight(b));
      });

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (var i = 0; i < categories.length; i++) ...[
            if (i > 0) ...[
              const SizedBox(height: 14),
              Divider(height: 1, color: p.borderSoft),
              const SizedBox(height: 14),
            ],
            _FinancialCategoryBlock(
              label: _resolveLabel(categories[i]),
              yearAmounts: byCategory[categories[i]]!,
              formatPrice: formatPrice,
              isTotal: categories[i] == 'total',
            ),
          ],
        ],
      ),
    );
  }

  String _resolveLabel(String category) {
    if (_categoryLabels.containsKey(category)) {
      return _categoryLabels[category]!;
    }
    if (category.startsWith('kvr-')) return 'КВР ${category.substring(4)}';
    return category;
  }
}

class _FinancialCategoryBlock extends StatelessWidget {
  const _FinancialCategoryBlock({
    required this.label,
    required this.yearAmounts,
    required this.formatPrice,
    required this.isTotal,
  });
  final String label;
  final Map<int?, double> yearAmounts;
  final String Function(double?) formatPrice;
  final bool isTotal;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    // Сортируем: годы по возрастанию, null (последующие) в конец
    final entries = yearAmounts.entries.toList()
      ..sort((a, b) {
        if (a.key == null) return 1;
        if (b.key == null) return -1;
        return a.key!.compareTo(b.key!);
      });
    final total = entries.fold<double>(0, (sum, e) => sum + e.value);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 11,
            fontWeight: FontWeight.w800,
            color: isTotal ? p.accent : p.inkDim,
            letterSpacing: 0.5,
          ),
        ),
        const SizedBox(height: 8),
        for (final e in entries)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 3),
            child: Row(
              children: [
                Expanded(
                  child: Text(
                    e.key != null ? '${e.key} год' : 'Последующие годы',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w500,
                      color: p.inkDim,
                    ),
                  ),
                ),
                Text(
                  '${formatPrice(e.value)} ₽',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 13,
                    fontWeight: FontWeight.w600,
                    color: p.ink,
                  ),
                ),
              ],
            ),
          ),
        const SizedBox(height: 6),
        Container(
          padding: const EdgeInsets.symmetric(vertical: 6, horizontal: 8),
          decoration: BoxDecoration(
            color: p.surface2,
            borderRadius: BorderRadius.circular(6),
          ),
          child: Row(
            children: [
              Expanded(
                child: Text(
                  'Итого',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: p.ink,
                  ),
                ),
              ),
              Text(
                '${formatPrice(total)} ₽',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w800,
                  color: p.accent,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _PlatformCard extends StatelessWidget {
  const _PlatformCard({this.platform, this.planGraphPosition});
  final ElectronicPlatform? platform;
  final String? planGraphPosition;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (platform?.name != null && platform!.name!.isNotEmpty)
            _PlatformRow(label: 'Площадка', value: platform!.name!),
          if (platform?.url != null && platform!.url!.isNotEmpty)
            _PlatformRow(label: 'Адрес', value: platform!.url!, isLink: true),
          if (planGraphPosition != null && planGraphPosition!.isNotEmpty)
            _PlatformRow(
              label: 'План-график',
              value: planGraphPosition!,
              mono: true,
            ),
        ],
      ),
    );
  }
}

class _PlatformRow extends StatelessWidget {
  const _PlatformRow({
    required this.label,
    required this.value,
    this.isLink = false,
    this.mono = false,
  });
  final String label;
  final String value;
  final bool isLink;
  final bool mono;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w600,
              color: p.inkDim,
              letterSpacing: 0.3,
            ),
          ),
          const SizedBox(height: 3),
          Text(
            value,
            style: TextStyle(
              fontFamily: mono ? 'JetBrains Mono' : 'Manrope',
              fontSize: 13,
              fontWeight: FontWeight.w600,
              color: isLink ? p.accent : p.ink,
              height: 1.35,
            ),
          ),
        ],
      ),
    );
  }
}

class _LotCard extends StatelessWidget {
  const _LotCard({required this.lot, required this.formatPrice});
  final TenderLot lot;
  final String Function(double?) formatPrice;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final hasOkpd = lot.okpdCode != null && lot.okpdCode!.isNotEmpty;
    final hasOkved = lot.okvedCode != null && lot.okvedCode!.isNotEmpty;
    final hasPrice = lot.startPrice != null;

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                decoration: BoxDecoration(
                  color: p.accent.withValues(alpha: 0.14),
                  borderRadius: BorderRadius.circular(6),
                ),
                child: Text(
                  'Лот ${lot.lotNumber}',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: p.accent,
                    letterSpacing: 0.3,
                  ),
                ),
              ),
              if (lot.hasNationalRegime == true) ...[
                const SizedBox(width: 6),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 8,
                    vertical: 3,
                  ),
                  decoration: BoxDecoration(
                    color: p.orange.withValues(alpha: 0.14),
                    borderRadius: BorderRadius.circular(6),
                  ),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(Icons.public_off_rounded, size: 11, color: p.orange),
                      const SizedBox(width: 3),
                      Text(
                        'Нацрежим',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                          color: p.orange,
                          letterSpacing: 0.3,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
              if (hasPrice) ...[
                const Spacer(),
                Text(
                  '${formatPrice(lot.startPrice)} ${lot.currency == 'РОССИЙСКИЙ РУБЛЬ' ? '₽' : (lot.currency ?? '')}',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ],
            ],
          ),
          if (lot.title != null && lot.title!.isNotEmpty) ...[
            const SizedBox(height: 10),
            Text(
              lot.title!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w600,
                color: p.ink,
                height: 1.35,
              ),
            ),
          ],
          if (lot.detailedDescription != null &&
              lot.detailedDescription!.isNotEmpty) ...[
            const SizedBox(height: 8),
            Text(
              lot.detailedDescription!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
                height: 1.4,
              ),
            ),
          ],
          if (hasOkpd) ...[
            const SizedBox(height: 10),
            _LotMetaRow(
              label: 'ОКПД2',
              code: lot.okpdCode!,
              description: lot.okpdDescription,
            ),
          ],
          if (hasOkved) ...[
            const SizedBox(height: 6),
            _LotMetaRow(
              label: 'ОКВЭД2',
              code: lot.okvedCode!,
              description: lot.okvedDescription,
            ),
          ],
          if (lot.unit != null ||
              lot.quantity != null ||
              lot.pricePerUnit != null) ...[
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: p.surface2,
                borderRadius: BorderRadius.circular(10),
                border: Border.all(color: p.borderSoft),
              ),
              child: Column(
                children: [
                  if (lot.unit != null && lot.unit!.isNotEmpty)
                    _LotItemRow(
                      label: 'Единица измерения',
                      value: lot.unit!,
                      // unit может быть длинным («тысяча квадратных метров…»),
                      // числовые поля ниже короткие — оставляем их row’ом.
                      forceStack: true,
                    ),
                  if (lot.quantity != null)
                    _LotItemRow(
                      label: 'Количество',
                      value: _formatQty(lot.quantity!),
                    ),
                  if (lot.pricePerUnit != null)
                    _LotItemRow(
                      label: 'Цена за ед.',
                      value: '${formatPrice(lot.pricePerUnit)} ₽',
                    ),
                  if (lot.startPrice != null)
                    _LotItemRow(
                      label: 'Стоимость',
                      value: '${formatPrice(lot.startPrice)} ₽',
                      accent: true,
                    ),
                ],
              ),
            ),
          ],
        ],
      ),
    );
  }

  static String _formatQty(double q) {
    // Целые числа без дробной части: "7,00" → "7"; "1,5" остаётся "1,5"
    if (q == q.truncateToDouble()) return q.toInt().toString();
    return q.toString().replaceAll('.', ',');
  }
}

class _LotItemRow extends StatelessWidget {
  const _LotItemRow({
    required this.label,
    required this.value,
    this.accent = false,
    this.forceStack = false,
  });
  final String label;
  final String value;
  final bool accent;
  // true — лейбл и значение всегда в две строки (lebel сверху, value снизу).
  // Используем для полей, у которых value может быть длинным текстом (unit,
  // описания ОКПД и т.д.). Числовые поля (цена, количество) — оставляем row.
  final bool forceStack;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final labelStyle = TextStyle(
      fontFamily: 'Manrope',
      fontSize: 12,
      fontWeight: FontWeight.w500,
      color: p.inkDim,
    );
    final valueStyle = TextStyle(
      fontFamily: 'Manrope',
      fontSize: 13,
      fontWeight: accent ? FontWeight.w800 : FontWeight.w600,
      color: accent ? p.accent : p.ink,
      height: 1.3,
    );

    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: forceStack
          ? Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(label, style: labelStyle),
                const SizedBox(height: 3),
                Text(
                  value,
                  maxLines: 6,
                  overflow: TextOverflow.ellipsis,
                  softWrap: true,
                  style: valueStyle,
                ),
              ],
            )
          : Row(
              children: [
                Expanded(
                  child: Text(
                    label,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: labelStyle,
                  ),
                ),
                const SizedBox(width: 10),
                Flexible(
                  child: Text(
                    value,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    textAlign: TextAlign.right,
                    style: valueStyle,
                  ),
                ),
              ],
            ),
    );
  }
}

class _LotMetaRow extends StatelessWidget {
  const _LotMetaRow({
    required this.label,
    required this.code,
    this.description,
  });
  final String label;
  final String code;
  final String? description;

  static String? _compactDescription(String? raw) {
    if (raw == null) return null;
    final text = raw.replaceAll(RegExp(r'\s+'), ' ').trim();
    if (text.isEmpty) return null;

    final codeRegex = RegExp(r'\b\d{2}\.\d{2}(?:\.\d+)*\b');
    final matches = codeRegex.allMatches(text).toList();
    if (matches.isEmpty) {
      return text.length > 700 ? '${text.substring(0, 700).trim()}…' : text;
    }

    final parts = <String>[];
    final seen = <String>{};

    final prefix = text.substring(0, matches.first.start).trim();
    if (prefix.isNotEmpty) {
      final value = prefix.length > 220
          ? '${prefix.substring(0, 220).trim()}…'
          : prefix;
      parts.add(value);
      seen.add(value.toLowerCase());
    }

    for (var i = 0; i < matches.length && parts.length < 8; i++) {
      final start = matches[i].start;
      final end = i + 1 < matches.length ? matches[i + 1].start : text.length;
      final value = text.substring(start, end).trim();
      if (value.isEmpty) continue;

      final key = value.toLowerCase().replaceAll(RegExp(r'\s+'), ' ');
      if (!seen.add(key)) continue;
      parts.add(value);
    }

    final compact = parts.join(' · ');
    return compact.length > 700
        ? '${compact.substring(0, 700).trim()}…'
        : compact;
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final compactDescription = _compactDescription(description);
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 56,
          child: Text(
            label,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w700,
              color: p.inkDim,
              letterSpacing: 0.3,
            ),
          ),
        ),
        Expanded(
          child: RichText(
            maxLines: 5,
            overflow: TextOverflow.ellipsis,
            text: TextSpan(
              children: [
                TextSpan(
                  text: code,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: p.ink,
                  ),
                ),
                if (compactDescription != null && compactDescription.isNotEmpty)
                  TextSpan(
                    text: '  $compactDescription',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w500,
                      color: p.inkDim,
                      height: 1.35,
                    ),
                  ),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

// ============================================================
// DEEP ANALYSIS WIDGETS
// ============================================================

class _OverallScoreCard extends StatelessWidget {
  const _OverallScoreCard({required this.score});
  final TenderScore score;

  ({Color bg, Color fg, Color border, String label}) _recColors(AppPalette p) {
    final overall = score.overallScore ?? 50;
    final rec = score.recommendation;
    if (rec == 'participate' || overall >= 70) {
      return (
        bg: p.green.withValues(alpha: 0.14),
        fg: p.green,
        border: p.green.withValues(alpha: 0.30),
        label: overall >= 90 ? 'УЧАСТВУЙ ОБЯЗАТЕЛЬНО' : 'СТОИТ УЧАСТВОВАТЬ',
      );
    }
    if (rec == 'skip' || overall <= 35) {
      return (
        bg: p.red.withValues(alpha: 0.14),
        fg: p.red,
        border: p.red.withValues(alpha: 0.30),
        label: 'ПРОПУСТИТЬ',
      );
    }
    return (
      bg: p.orange.withValues(alpha: 0.14),
      fg: p.orange,
      border: p.orange.withValues(alpha: 0.30),
      label: 'ВНИМАТЕЛЬНО ОЦЕНИТЬ',
    );
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final c = _recColors(p);
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: c.border, width: 1.5),
      ),
      padding: const EdgeInsets.all(16),
      child: Row(
        children: [
          Container(
            width: 84,
            height: 84,
            decoration: BoxDecoration(
              color: c.bg,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: c.border),
            ),
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text(
                  '${score.profitability ?? '—'}',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 32,
                    fontWeight: FontWeight.w900,
                    color: c.fg,
                    height: 1.0,
                  ),
                ),
                Text(
                  '/100',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w600,
                    color: c.fg.withValues(alpha: 0.7),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  c.label,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 13,
                    fontWeight: FontWeight.w800,
                    color: c.fg,
                    letterSpacing: 0.4,
                  ),
                ),
                const SizedBox(height: 6),
                if (score.confidence != null)
                  Text(
                    'Уверенность AI: ${score.confidence}%',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w500,
                      color: p.inkDim,
                    ),
                  ),
                if (score.deepAnalyzedAt != null) ...[
                  const SizedBox(height: 4),
                  Text(
                    'Анализ от ${score.deepAnalyzedAt!.day.toString().padLeft(2, '0')}.${score.deepAnalyzedAt!.month.toString().padLeft(2, '0')}.${score.deepAnalyzedAt!.year}',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w500,
                      color: p.inkMute,
                    ),
                  ),
                ],
                if (score.overallScore != null) ...[
                  const SizedBox(height: 4),
                  Text(
                    'Итог AI: ${score.overallScore}/100',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w500,
                      color: p.inkMute,
                    ),
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _SummaryCard extends StatelessWidget {
  const _SummaryCard({required this.text});
  final String text;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: _renderMarkdown(p),
      ),
    );
  }

  // Лёгкий рендер markdown под формат summary от GPT: заголовки (#/##/###),
  // инлайновый **жирный**, пустые строки как отступы. Полноценный парсер не
  // нужен — список markdown-элементов в summary узкий.
  List<Widget> _renderMarkdown(AppPalette p) {
    final widgets = <Widget>[];
    final lines = text.split('\n');
    var first = true;

    for (final raw in lines) {
      final line = raw.trimRight();
      if (line.trim().isEmpty) continue;

      final heading = RegExp(r'^#{1,6}\s+(.*)$').firstMatch(line);
      if (heading != null) {
        widgets.add(SizedBox(height: first ? 0 : 14));
        widgets.add(Text(
          heading.group(1)!,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 13,
            fontWeight: FontWeight.w800,
            color: p.ink,
            height: 1.3,
          ),
        ));
        widgets.add(const SizedBox(height: 5));
      } else {
        if (!first) widgets.add(const SizedBox(height: 6));
        widgets.add(Text.rich(
          _inlineSpans(line, p),
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 13,
            fontWeight: FontWeight.w500,
            color: p.ink,
            height: 1.5,
          ),
        ));
      }
      first = false;
    }

    return widgets;
  }

  // Разбивает строку по **жирный** на чередующиеся обычные/жирные спаны.
  TextSpan _inlineSpans(String line, AppPalette p) {
    final spans = <TextSpan>[];
    final parts = line.split('**');
    for (var i = 0; i < parts.length; i++) {
      if (parts[i].isEmpty) continue;
      spans.add(TextSpan(
        text: parts[i],
        style: i.isOdd ? const TextStyle(fontWeight: FontWeight.w800) : null,
      ));
    }
    return TextSpan(children: spans);
  }
}

class _ScoreBreakdownCard extends StatelessWidget {
  const _ScoreBreakdownCard({required this.breakdown});
  final ScoreBreakdown breakdown;

  static const _componentLabels = {
    'marginPotential': 'Маржинальный потенциал',
    'customerReliability': 'Надёжность заказчика',
    'executionSimplicity': 'Простота исполнения',
    'expectedBidders': 'Ожидаемая конкуренция',
    'requirementsStrictness': 'Жёсткость требований',
    'regionalAvailability': 'Региональная доступность',
  };

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (breakdown.profitability != null) ...[
            _breakdownSection(
              context,
              title: 'Выгодность',
              total: breakdown.profitability!.total,
              components: breakdown.profitability!.components,
            ),
          ],
          if (breakdown.profitability != null &&
              breakdown.competition != null) ...[
            const SizedBox(height: 14),
            Divider(color: p.borderSoft, height: 1),
            const SizedBox(height: 14),
          ],
          if (breakdown.competition != null) ...[
            _breakdownSection(
              context,
              title: 'Конкуренция',
              total: breakdown.competition!.total,
              components: breakdown.competition!.components,
            ),
          ],
        ],
      ),
    );
  }

  Widget _breakdownSection(
    BuildContext context, {
    required String title,
    required int total,
    required Map<String, ComponentScore> components,
  }) {
    final p = context.pal;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            Text(
              title.toUpperCase(),
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w800,
                color: p.inkDim,
                letterSpacing: 0.5,
              ),
            ),
            const Spacer(),
            Text(
              '$total',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 16,
                fontWeight: FontWeight.w800,
                color: p.ink,
              ),
            ),
            Text(
              '/100',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w500,
                color: p.inkMute,
              ),
            ),
          ],
        ),
        const SizedBox(height: 12),
        for (final entry in components.entries) ...[
          Row(
            children: [
              Expanded(
                child: Text(
                  _componentLabels[entry.key] ?? entry.key,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: p.ink,
                  ),
                ),
              ),
              Text(
                '${entry.value.score}',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w700,
                  color: _scoreColor(p, entry.value.score),
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          ClipRRect(
            borderRadius: BorderRadius.circular(3),
            child: LinearProgressIndicator(
              value: entry.value.score / 100,
              backgroundColor: p.surface2,
              valueColor: AlwaysStoppedAnimation(
                _scoreColor(p, entry.value.score),
              ),
              minHeight: 5,
            ),
          ),
          if (entry.value.reasoning != null &&
              entry.value.reasoning!.isNotEmpty) ...[
            const SizedBox(height: 4),
            Text(
              entry.value.reasoning!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
                height: 1.4,
              ),
            ),
          ],
          const SizedBox(height: 10),
        ],
      ],
    );
  }

  Color _scoreColor(AppPalette p, int score) {
    if (score >= 70) return p.green;
    if (score >= 50) return p.gold;
    if (score >= 30) return p.orange;
    return p.red;
  }
}

class _RisksCard extends StatelessWidget {
  const _RisksCard({required this.risks});
  final List<RiskItem> risks;

  static const _categoryLabels = {
    'legal': 'Юридический',
    'commercial': 'Коммерческий',
    'deadlines': 'Сроки',
    'documentation': 'Документы',
    'technical': 'Технический',
  };

  ({Color fg, Color bg, IconData icon}) _severityStyle(
    AppPalette p,
    String severity,
  ) {
    switch (severity) {
      case 'high':
        return (
          fg: p.red,
          bg: p.red.withValues(alpha: 0.14),
          icon: Icons.error_rounded,
        );
      case 'medium':
        return (
          fg: p.orange,
          bg: p.orange.withValues(alpha: 0.14),
          icon: Icons.warning_amber_rounded,
        );
      default:
        return (fg: p.inkDim, bg: p.surface2, icon: Icons.info_outline_rounded);
    }
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Column(
        children: [
          for (var i = 0; i < risks.length; i++)
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                border: Border(
                  bottom: i == risks.length - 1
                      ? BorderSide.none
                      : BorderSide(color: p.borderSoft),
                ),
              ),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Builder(
                    builder: (_) {
                      final s = _severityStyle(p, risks[i].severity);
                      return Container(
                        width: 28,
                        height: 28,
                        decoration: BoxDecoration(
                          color: s.bg,
                          borderRadius: BorderRadius.circular(8),
                        ),
                        child: Icon(s.icon, color: s.fg, size: 16),
                      );
                    },
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          _categoryLabels[risks[i].category] ??
                              risks[i].category,
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 11,
                            fontWeight: FontWeight.w700,
                            color: p.inkDim,
                            letterSpacing: 0.3,
                          ),
                        ),
                        const SizedBox(height: 3),
                        Text(
                          risks[i].text,
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 13,
                            fontWeight: FontWeight.w500,
                            color: p.ink,
                            height: 1.4,
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

class _RequirementsCard extends StatelessWidget {
  const _RequirementsCard({required this.items});
  final List<BidderRequirement> items;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      child: Column(
        children: [
          for (var i = 0; i < items.length; i++)
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
              decoration: BoxDecoration(
                border: Border(
                  bottom: i == items.length - 1
                      ? BorderSide.none
                      : BorderSide(color: p.borderSoft),
                ),
              ),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Icon(
                    items[i].isCritical
                        ? Icons.priority_high_rounded
                        : Icons.check_circle_outline_rounded,
                    color: items[i].isCritical ? p.red : p.accent2,
                    size: 18,
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Text(
                      items[i].requirement,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 13,
                        fontWeight: items[i].isCritical
                            ? FontWeight.w700
                            : FontWeight.w500,
                        color: p.ink,
                        height: 1.4,
                      ),
                    ),
                  ),
                  if (items[i].isCritical) ...[
                    const SizedBox(width: 8),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 6,
                        vertical: 2,
                      ),
                      decoration: BoxDecoration(
                        color: p.red.withValues(alpha: 0.14),
                        borderRadius: BorderRadius.circular(5),
                      ),
                      child: Text(
                        'критично',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 10,
                          fontWeight: FontWeight.w700,
                          color: p.red,
                          letterSpacing: 0.3,
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
        ],
      ),
    );
  }
}

class _TechRequirementsCard extends StatelessWidget {
  const _TechRequirementsCard({required this.items});
  final List<String> items;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (var i = 0; i < items.length; i++) ...[
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  margin: const EdgeInsets.only(top: 6),
                  width: 4,
                  height: 4,
                  decoration: BoxDecoration(
                    color: p.accent,
                    borderRadius: BorderRadius.circular(2),
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    items[i],
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w500,
                      color: p.ink,
                      height: 1.4,
                    ),
                  ),
                ),
              ],
            ),
            if (i < items.length - 1) const SizedBox(height: 8),
          ],
        ],
      ),
    );
  }
}
