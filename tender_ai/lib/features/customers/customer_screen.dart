import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/customer_analytics.dart';
import 'package:tender_ai/core/services/customer_service.dart';
import 'package:tender_ai/core/theme/app_palette.dart';

class CustomerScreen extends StatefulWidget {
  final String inn;

  const CustomerScreen({super.key, required this.inn});

  @override
  State<CustomerScreen> createState() => _CustomerScreenState();
}

class _CustomerScreenState extends State<CustomerScreen> {
  final CustomerService _service = CustomerService();
  late Future<CustomerAnalytics> _future;

  @override
  void initState() {
    super.initState();
    _future = _service.getByInn(widget.inn);
  }

  String _formatMoney(double? value) {
    if (value == null) return '—';
    final str = value
        .toStringAsFixed(0)
        .replaceAllMapped(RegExp(r'(\d)(?=(\d{3})+(?!\d))'), (m) => '${m[1]} ');
    return '$str ₽';
  }

  String _formatPct(double? value) {
    if (value == null) return '—';
    return '${value.toStringAsFixed(value.truncateToDouble() == value ? 0 : 1)}%';
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Scaffold(
      backgroundColor: p.bg,
      body: SafeArea(
        child: FutureBuilder<CustomerAnalytics>(
          future: _future,
          builder: (context, snapshot) {
            return CustomScrollView(
              slivers: [
                SliverToBoxAdapter(
                  child: _Header(onBack: () => Navigator.pop(context)),
                ),
                if (snapshot.connectionState != ConnectionState.done)
                  SliverFillRemaining(
                    child: Center(
                      child: CircularProgressIndicator(color: p.accent),
                    ),
                  )
                else if (snapshot.hasError)
                  SliverFillRemaining(child: _ErrorState(error: snapshot.error))
                else
                  SliverPadding(
                    padding: const EdgeInsets.fromLTRB(18, 10, 18, 28),
                    sliver: SliverList(
                      delegate: SliverChildListDelegate(
                        _content(snapshot.data!),
                      ),
                    ),
                  ),
              ],
            );
          },
        ),
      ),
    );
  }

  List<Widget> _content(CustomerAnalytics analytics) {
    final profile = analytics.profile;
    final stats = analytics.stats;
    final advanced = stats?.advancedStats;
    final hasAdvancedSuppliers = advanced?.suppliers.isNotEmpty == true;
    final hasAdvancedOkpd = advanced?.okpdGroups.isNotEmpty == true;
    return [
      _ProfileCard(profile: profile),
      const SizedBox(height: 14),
      if (stats == null) ...[
        _LockedStatsCard(statsLocked: analytics.statsLocked),
      ] else ...[
        _VerdictCard(stats: stats, formatPct: _formatPct),
        const SizedBox(height: 14),
        if (advanced != null) ...[
          _DataCompletenessCard(
            data: advanced.dataCompleteness,
            formatPct: _formatPct,
          ),
          const SizedBox(height: 14),
          if (advanced.contractDynamics.isNotEmpty) ...[
            _ContractDynamicsCard(
              items: advanced.contractDynamics,
              formatMoney: _formatMoney,
            ),
            const SizedBox(height: 14),
          ],
          if (advanced.savingsHistogram.isNotEmpty) ...[
            _SavingsHistogramCard(
              items: advanced.savingsHistogram,
              formatMoney: _formatMoney,
              formatPct: _formatPct,
            ),
            const SizedBox(height: 14),
          ],
          if (advanced.lawBreakdown.isNotEmpty ||
              advanced.stageBreakdown.isNotEmpty ||
              advanced.procurementMethodBreakdown.isNotEmpty ||
              advanced.procurementTypeBreakdown.isNotEmpty) ...[
            _ContractStructureCard(
              lawItems: advanced.lawBreakdown,
              stageItems: advanced.stageBreakdown,
              methodItems: advanced.procurementMethodBreakdown,
              typeItems: advanced.procurementTypeBreakdown,
              formatMoney: _formatMoney,
              formatPct: _formatPct,
            ),
            const SizedBox(height: 14),
          ],
        ],
        _MetricsGrid(
          items: [
            _Metric('Контрактов', stats.totalContracts.toString()),
            _Metric('Сумма', _formatMoney(stats.totalContractsValue)),
            _Metric('Снижение', _formatPct(stats.avgSavingsPercent)),
            _Metric('Поставщиков', stats.uniqueSuppliersCount.toString()),
            _Metric(
              'Без снижения',
              _formatPct(stats.contractsWithoutSavingsPercent),
            ),
            _Metric(
              'Расторгнуты',
              _formatPct(stats.terminatedContractsPercent),
            ),
          ],
        ),
        const SizedBox(height: 14),
        if (hasAdvancedSuppliers)
          _AdvancedSuppliersCard(
            items: advanced!.suppliers,
            formatMoney: _formatMoney,
            formatPct: _formatPct,
          )
        else if (stats.topSuppliers.isNotEmpty)
          _TopSuppliersCard(
            items: stats.topSuppliers,
            formatMoney: _formatMoney,
          ),
        if (hasAdvancedSuppliers || stats.topSuppliers.isNotEmpty)
          const SizedBox(height: 14),
        if (hasAdvancedOkpd)
          _AdvancedOkpdCard(
            items: advanced!.okpdGroups,
            formatMoney: _formatMoney,
            formatPct: _formatPct,
          )
        else if (stats.topOkpd.isNotEmpty)
          _TopOkpdCard(items: stats.topOkpd, formatMoney: _formatMoney),
        if (advanced?.supplierRegions.isNotEmpty == true) ...[
          const SizedBox(height: 14),
          _SupplierRegionsCard(
            items: advanced!.supplierRegions,
            formatMoney: _formatMoney,
            formatPct: _formatPct,
          ),
        ],
        const SizedBox(height: 14),
        _AiSummaryCard(stats: stats),
      ],
    ];
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.onBack});

  final VoidCallback onBack;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      color: p.bg,
      padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
      child: Row(
        children: [
          Material(
            color: p.surface,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(12),
              side: BorderSide(color: p.border),
            ),
            child: InkWell(
              borderRadius: BorderRadius.circular(12),
              onTap: onBack,
              child: SizedBox(
                width: 40,
                height: 40,
                child: Icon(Icons.arrow_back_rounded, size: 18, color: p.ink),
              ),
            ),
          ),
          const Expanded(
            child: Center(
              child: Text(
                'Заказчик',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
          ),
          const SizedBox(width: 40),
        ],
      ),
    );
  }
}

class _ProfileCard extends StatelessWidget {
  const _ProfileCard({required this.profile});

  final CustomerProfile profile;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Container(
                width: 42,
                height: 42,
                decoration: BoxDecoration(
                  color: p.accent.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: p.accent.withValues(alpha: 0.25)),
                ),
                child: Icon(Icons.account_balance_rounded, color: p.accent2),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      profile.shortName ?? profile.name ?? 'Заказчик',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 19,
                        fontWeight: FontWeight.w800,
                        color: p.ink,
                        height: 1.22,
                      ),
                    ),
                    const SizedBox(height: 6),
                    Text(
                      'ИНН ${profile.inn}${profile.kpp == null ? '' : ' · КПП ${profile.kpp}'}',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12,
                        fontWeight: FontWeight.w600,
                        color: p.inkDim,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
          if (profile.address != null && profile.address!.isNotEmpty) ...[
            const SizedBox(height: 14),
            _InfoRow(icon: Icons.place_rounded, text: profile.address!),
          ],
          if (profile.okveds.isNotEmpty) ...[
            const SizedBox(height: 12),
            Wrap(
              spacing: 6,
              runSpacing: 6,
              children: profile.okveds
                  .take(4)
                  .map((o) => _Chip(text: o))
                  .toList(),
            ),
          ],
        ],
      ),
    );
  }
}

enum _SignalLevel { good, neutral, caution, bad, unknown }

class _VerdictSignal {
  final String name;
  final String status; // короткий статус-слово
  final String detail; // фраза по-человечески
  final String? value; // число справа (% / балл), может быть null
  final _SignalLevel level;

  const _VerdictSignal({
    required this.name,
    required this.status,
    required this.detail,
    required this.value,
    required this.level,
  });
}

class _VerdictCard extends StatelessWidget {
  const _VerdictCard({required this.stats, required this.formatPct});

  final CustomerProfileStats stats;
  final String Function(double?) formatPct;

  Color _levelColor(dynamic p, _SignalLevel level) {
    switch (level) {
      case _SignalLevel.good:
        return p.green;
      case _SignalLevel.caution:
        return p.orange;
      case _SignalLevel.bad:
        return p.red;
      case _SignalLevel.neutral:
      case _SignalLevel.unknown:
        return p.inkDim;
    }
  }

  // 1) Конкуренция (шанс выиграть)
  _VerdictSignal _competition() {
    final avgP = stats.avgParticipantsPerContract;
    if (avgP != null) {
      if (avgP <= 2) {
        return _VerdictSignal(
          name: 'Конкуренция',
          status: 'Низкая',
          detail: 'Мало участников — выше шанс выиграть',
          value: avgP.toStringAsFixed(1),
          level: _SignalLevel.good,
        );
      }
      if (avgP <= 4) {
        return _VerdictSignal(
          name: 'Конкуренция',
          status: 'Средняя',
          detail: 'Умеренное число участников',
          value: avgP.toStringAsFixed(1),
          level: _SignalLevel.neutral,
        );
      }
      return _VerdictSignal(
        name: 'Конкуренция',
        status: 'Высокая',
        detail: 'Лоты активно торгуются',
        value: avgP.toStringAsFixed(1),
        level: _SignalLevel.caution,
      );
    }

    // Фолбэк по снижению цены осмыслен только при наличии данных о снижении.
    // Иначе 0% «без снижения» — это отсутствие данных, а не «активные торги».
    if (stats.avgSavingsPercent == null) {
      return const _VerdictSignal(
        name: 'Конкуренция',
        status: 'Нет данных',
        detail: 'Недостаточно данных о торгах',
        value: null,
        level: _SignalLevel.unknown,
      );
    }

    final w = stats.contractsWithoutSavingsPercent;
    if (w >= 70) {
      return _VerdictSignal(
        name: 'Конкуренция',
        status: 'Низкая',
        detail: 'Многие лоты без снижения — выше шанс',
        value: formatPct(w),
        level: _SignalLevel.good,
      );
    }
    if (w >= 30) {
      return _VerdictSignal(
        name: 'Конкуренция',
        status: 'Средняя',
        detail: 'Умеренная борьба за лоты',
        value: formatPct(w),
        level: _SignalLevel.neutral,
      );
    }
    return _VerdictSignal(
      name: 'Конкуренция',
      status: 'Высокая',
      detail: 'Лоты активно торгуются',
      value: formatPct(w),
      level: _SignalLevel.caution,
    );
  }

  // 2) Снижение цены (выживет ли маржа)
  _VerdictSignal _savings() {
    final s = stats.avgSavingsPercent;
    if (s == null) {
      return const _VerdictSignal(
        name: 'Снижение цены',
        status: 'Нет данных',
        detail: 'Недостаточно данных о снижении цены',
        value: null,
        level: _SignalLevel.unknown,
      );
    }
    if (s < 5) {
      return _VerdictSignal(
        name: 'Снижение цены',
        status: 'Слабое',
        detail: 'Почти не режут цену — маржа сохраняется',
        value: formatPct(s),
        level: _SignalLevel.good,
      );
    }
    if (s <= 20) {
      return _VerdictSignal(
        name: 'Снижение цены',
        status: 'Умеренное',
        detail: 'Умеренно снижают цену',
        value: formatPct(s),
        level: _SignalLevel.caution,
      );
    }
    return _VerdictSignal(
      name: 'Снижение цены',
      status: 'Сильное',
      detail: 'Агрессивно режут цену — маржа под давлением',
      value: formatPct(s),
      level: _SignalLevel.bad,
    );
  }

  // 3) Концентрация / инкумбент
  _VerdictSignal _concentration() {
    double? share;
    final advSuppliers = stats.advancedStats?.suppliers;
    if (advSuppliers != null && advSuppliers.isNotEmpty) {
      share = advSuppliers.first.valueSharePercent;
    } else if (stats.topSuppliers.isNotEmpty &&
        stats.totalContractsValue > 0) {
      share =
          stats.topSuppliers.first.totalValue / stats.totalContractsValue * 100;
    }

    if (share == null) {
      return const _VerdictSignal(
        name: 'Концентрация',
        status: 'Нет данных',
        detail: 'Недостаточно данных о поставщиках',
        value: null,
        level: _SignalLevel.unknown,
      );
    }
    if (share < 30) {
      return _VerdictSignal(
        name: 'Концентрация',
        status: 'Низкая',
        detail: 'Нет доминирующего поставщика',
        value: formatPct(share),
        level: _SignalLevel.good,
      );
    }
    if (share <= 60) {
      return _VerdictSignal(
        name: 'Концентрация',
        status: 'Средняя',
        detail: 'Есть крупный игрок среди поставщиков',
        value: formatPct(share),
        level: _SignalLevel.caution,
      );
    }
    return _VerdictSignal(
      name: 'Концентрация',
      status: 'Высокая',
      detail: 'Вероятно, заточено под своего поставщика',
      value: formatPct(share),
      level: _SignalLevel.bad,
    );
  }

  // 4) Надёжность
  _VerdictSignal _reliability() {
    if (stats.totalContracts == 0) {
      return const _VerdictSignal(
        name: 'Надёжность',
        status: 'Нет данных',
        detail: 'Недостаточно данных о расторжениях',
        value: null,
        level: _SignalLevel.unknown,
      );
    }
    final score = stats.reliabilityScore;
    final terminated = stats.terminatedContractsPercent;

    if (score != null) {
      _SignalLevel level;
      if (score >= 70) {
        level = _SignalLevel.good;
      } else if (score >= 40) {
        level = _SignalLevel.caution;
      } else {
        level = _SignalLevel.bad;
      }
      // Много расторжений — не выше оранжевого.
      if (terminated > 10 && level == _SignalLevel.good) {
        level = _SignalLevel.caution;
      }
      return _VerdictSignal(
        name: 'Надёжность',
        status: level == _SignalLevel.good
            ? 'Высокая'
            : level == _SignalLevel.caution
                ? 'Средняя'
                : 'Низкая',
        detail: level == _SignalLevel.good
            ? 'Контракты доводятся до конца'
            : 'Есть расторжения — стоит проверить',
        value: '$score/100',
        level: level,
      );
    }

    _SignalLevel level;
    if (terminated < 3) {
      level = _SignalLevel.good;
    } else if (terminated <= 10) {
      level = _SignalLevel.caution;
    } else {
      level = _SignalLevel.bad;
    }
    return _VerdictSignal(
      name: 'Надёжность',
      status: level == _SignalLevel.good
          ? 'Высокая'
          : level == _SignalLevel.caution
              ? 'Средняя'
              : 'Низкая',
      detail: level == _SignalLevel.good
          ? 'Почти нет расторжений'
          : level == _SignalLevel.caution
              ? 'Есть расторжения — стоит проверить'
              : 'Много расторжений — повышенный риск',
      value: formatPct(terminated),
      level: level,
    );
  }

  // 5) Работа с СМП (малый бизнес)
  _VerdictSignal _smp() {
    if (stats.totalContracts == 0) {
      return const _VerdictSignal(
        name: 'Малый бизнес',
        status: 'Нет данных',
        detail: 'Недостаточно данных о малом бизнесе',
        value: null,
        level: _SignalLevel.unknown,
      );
    }
    final smp = stats.smpContractsPercent;
    if (smp >= 30) {
      return _VerdictSignal(
        name: 'Малый бизнес',
        status: 'Активно',
        detail: 'Активно берут малый бизнес',
        value: formatPct(smp),
        level: _SignalLevel.good,
      );
    }
    if (smp >= 10) {
      return _VerdictSignal(
        name: 'Малый бизнес',
        status: 'Иногда',
        detail: 'Иногда работают с малым бизнесом',
        value: formatPct(smp),
        level: _SignalLevel.caution,
      );
    }
    return _VerdictSignal(
      name: 'Малый бизнес',
      status: 'Редко',
      detail: 'Почти не берут малый бизнес',
      value: formatPct(smp),
      level: _SignalLevel.bad,
    );
  }

  // Плейсхолдер, пока данные заказчика не собраны полностью.
  Widget _collectingState(dynamic p, {required bool firstTime}) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(Icons.hourglass_empty_rounded, size: 20, color: p.inkDim),
        const SizedBox(width: 11),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                firstTime ? 'Данные пока не собраны' : 'Данные собираются',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 15,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                'Портрет появится после сбора данных',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  height: 1.35,
                  fontWeight: FontWeight.w600,
                  color: p.inkDim,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }

  // Относительная дата последнего полного сбора: сегодня / вчера / N дн. назад.
  static String _relativeUpdated(DateTime dtUtc) {
    final now = DateTime.now();
    final d = dtUtc.toLocal();
    final days = DateTime(now.year, now.month, now.day)
        .difference(DateTime(d.year, d.month, d.day))
        .inDays;
    if (days <= 0) return 'сегодня';
    if (days == 1) return 'вчера';
    return '$days дн. назад';
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;

    // Гейт: пока данные не собраны полностью — портрета нет (иначе показали бы
    // вердикт из неполных/разбавленных чисел). Прогресс виден в «Готовности данных».
    final completeness = stats.advancedStats?.dataCompleteness;
    if (completeness?.isComplete != true) {
      final firstTime = (completeness?.detailsParsedContracts ?? 0) == 0;
      return _Card(child: _collectingState(p, firstTime: firstTime));
    }

    final signals = <_VerdictSignal>[
      _competition(),
      _savings(),
      _concentration(),
      _reliability(),
      _smp(),
    ];

    // Общий тон (unknown не считаем).
    final badCount =
        signals.where((s) => s.level == _SignalLevel.bad).length;
    final cautionCount =
        signals.where((s) => s.level == _SignalLevel.caution).length;
    final knownCount =
        signals.where((s) => s.level != _SignalLevel.unknown).length;

    String toneText;
    _SignalLevel toneLevel;
    if (knownCount == 0) {
      toneText = 'Недостаточно данных';
      toneLevel = _SignalLevel.unknown;
    } else if (badCount >= 2) {
      toneText = 'Высокие риски';
      toneLevel = _SignalLevel.bad;
    } else if (badCount == 1 || cautionCount >= 2) {
      toneText = 'С осторожностью';
      toneLevel = _SignalLevel.caution;
    } else {
      toneText = 'Скорее благоприятный заказчик';
      toneLevel = _SignalLevel.good;
    }
    final toneColor = _levelColor(p, toneLevel);

    // Сюда доходим только с собранными данными (гейт выше) — «предварительно»
    // оставляем лишь для малой выборки.
    final preliminary = stats.totalContracts < 10;

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          // Заголовок-тон
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
            decoration: BoxDecoration(
              color: toneColor.withValues(alpha: 0.10),
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: toneColor.withValues(alpha: 0.25)),
            ),
            child: Row(
              children: [
                Icon(Icons.traffic_rounded, size: 20, color: toneColor),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'ПОРТРЕТ ЗАКАЗЧИКА',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 10,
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
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: toneColor,
                          height: 1.2,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),

          // Сигналы-светофор
          for (var i = 0; i < signals.length; i++) ...[
            _SignalRow(signal: signals[i], color: _levelColor(p, signals[i].level)),
            if (i != signals.length - 1) const SizedBox(height: 13),
          ],

          if (completeness?.statsCompletedAt != null) ...[
            const SizedBox(height: 14),
            Row(
              children: [
                Icon(Icons.history_rounded, size: 13, color: p.inkDim),
                const SizedBox(width: 6),
                Text(
                  'Обновлено ${_relativeUpdated(completeness!.statsCompletedAt!)}',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w600,
                    color: p.inkDim,
                  ),
                ),
              ],
            ),
          ],

          if (preliminary) ...[
            const SizedBox(height: 14),
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Icon(Icons.info_outline_rounded, size: 13, color: p.inkDim),
                const SizedBox(width: 6),
                Expanded(
                  child: Text(
                    'Оценка предварительная — мало данных',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      height: 1.35,
                      fontWeight: FontWeight.w600,
                      color: p.inkDim,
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

class _SignalRow extends StatelessWidget {
  const _SignalRow({required this.signal, required this.color});

  final _VerdictSignal signal;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        // Цветной маркер-«лампочка»
        Padding(
          padding: const EdgeInsets.only(top: 3),
          child: Container(
            width: 11,
            height: 11,
            decoration: BoxDecoration(
              color: color,
              shape: BoxShape.circle,
              boxShadow: [
                BoxShadow(
                  color: color.withValues(alpha: 0.45),
                  blurRadius: 6,
                  spreadRadius: 0.5,
                ),
              ],
            ),
          ),
        ),
        const SizedBox(width: 11),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                signal.name,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 2),
              Text(
                signal.detail,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 11,
                  height: 1.3,
                  fontWeight: FontWeight.w600,
                  color: p.inkDim,
                ),
              ),
            ],
          ),
        ),
        const SizedBox(width: 10),
        Column(
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            Text(
              signal.status,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w900,
                color: color,
              ),
            ),
            if (signal.value != null) ...[
              const SizedBox(height: 2),
              Text(
                signal.value!,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 11,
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
}

class _AiSummaryCard extends StatelessWidget {
  const _AiSummaryCard({required this.stats});

  final CustomerProfileStats stats;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final hasSummary = stats.aiSummary != null && stats.aiSummary!.isNotEmpty;
    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.auto_awesome_rounded, size: 18, color: p.gold),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Анализ заказчика',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
              if (stats.reliabilityScore != null)
                Text(
                  '${stats.reliabilityScore}/100',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 13,
                    fontWeight: FontWeight.w900,
                    color: p.green,
                  ),
                ),
            ],
          ),
          if (hasSummary) ...[
            const SizedBox(height: 12),
            Text(
              stats.aiSummary!,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                height: 1.45,
                color: p.ink,
              ),
            ),
          ] else ...[
            const SizedBox(height: 12),
            Container(
              width: double.infinity,
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: p.surface2.withValues(alpha: 0.65),
                borderRadius: BorderRadius.circular(10),
                border: Border.all(color: p.border.withValues(alpha: 0.8)),
              ),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Icon(
                    Icons.hourglass_empty_rounded,
                    size: 18,
                    color: p.inkDim,
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'ИИ анализ заказчика пока не готов',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 13,
                            fontWeight: FontWeight.w800,
                            color: p.ink,
                          ),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          'Портрет появится после завершения сбора данных и генерации вывода.',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 12,
                            height: 1.35,
                            color: p.inkDim,
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ],
          if (stats.redFlags.isNotEmpty) ...[
            const SizedBox(height: 12),
            for (final flag in stats.redFlags)
              Padding(
                padding: const EdgeInsets.only(bottom: 6),
                child: _InfoRow(
                  icon: Icons.warning_amber_rounded,
                  text: flag,
                  color: p.orange,
                ),
              ),
          ],
        ],
      ),
    );
  }
}

class _DataCompletenessCard extends StatelessWidget {
  const _DataCompletenessCard({required this.data, required this.formatPct});

  final CustomerDataCompleteness data;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final noData = data.totalContracts == 0;
    final statusColor = noData
        ? p.inkDim
        : data.isComplete
            ? p.green
            : p.orange;
    final statusText = noData
        ? 'Нет данных'
        : data.isComplete
            ? 'Готово'
            : 'Собирается';

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.data_usage_rounded, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Готовность данных',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
                decoration: BoxDecoration(
                  color: statusColor.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(
                    color: statusColor.withValues(alpha: 0.25),
                  ),
                ),
                child: Text(
                  statusText,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w800,
                    color: statusColor,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          _CompletenessRow(
            label: 'Детали',
            value: '${data.detailsParsedContracts} / ${data.totalContracts}',
            percent: data.detailsParsedPercent,
            formatPct: formatPct,
          ),
          const SizedBox(height: 10),
          _CompletenessRow(
            label: 'Экономия',
            value:
                '${data.contractsWithSavingsPercent} / ${data.totalContracts}',
            percent: data.savingsCoveragePercent,
            formatPct: formatPct,
          ),
          const SizedBox(height: 10),
          _CompletenessRow(
            label: 'Поставщики',
            value: '${data.contractsWithSupplier} / ${data.totalContracts}',
            percent: data.supplierCoveragePercent,
            formatPct: formatPct,
          ),
        ],
      ),
    );
  }
}

class _CompletenessRow extends StatelessWidget {
  const _CompletenessRow({
    required this.label,
    required this.value,
    required this.percent,
    required this.formatPct,
  });

  final String label;
  final String value;
  final double percent;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final normalized = (percent / 100).clamp(0.0, 1.0).toDouble();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w700,
                  color: p.ink,
                ),
              ),
            ),
            const SizedBox(width: 8),
            Text(
              '$value · ${formatPct(percent)}',
              maxLines: 1,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 11,
                fontWeight: FontWeight.w700,
                color: p.inkDim,
              ),
            ),
          ],
        ),
        const SizedBox(height: 6),
        ClipRRect(
          borderRadius: BorderRadius.circular(999),
          child: LinearProgressIndicator(
            value: normalized,
            minHeight: 6,
            backgroundColor: p.surface2,
            valueColor: AlwaysStoppedAnimation<Color>(p.accent),
          ),
        ),
      ],
    );
  }
}

class _SavingsHistogramCard extends StatelessWidget {
  const _SavingsHistogramCard({
    required this.items,
    required this.formatMoney,
    required this.formatPct,
  });

  final List<CustomerSavingsBucket> items;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final maxCount = items.fold<int>(
      0,
      (max, item) => item.count > max ? item.count : max,
    );

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.trending_down_rounded, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Снижение цены',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          for (var i = 0; i < items.length; i++) ...[
            _SavingsBucketRow(
              item: items[i],
              maxCount: maxCount,
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
            if (i != items.length - 1) const SizedBox(height: 10),
          ],
        ],
      ),
    );
  }
}

class _SavingsBucketRow extends StatelessWidget {
  const _SavingsBucketRow({
    required this.item,
    required this.maxCount,
    required this.formatMoney,
    required this.formatPct,
  });

  final CustomerSavingsBucket item;
  final int maxCount;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final normalized = maxCount > 0
        ? (item.count / maxCount).clamp(0.0, 1.0).toDouble()
        : 0.0;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    item.label,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w800,
                      color: p.ink,
                    ),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    formatMoney(item.totalValue),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w600,
                      color: p.inkDim,
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(width: 10),
            Text(
              '${item.count} · ${formatPct(item.percent)}',
              maxLines: 1,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w900,
                color: p.ink,
              ),
            ),
          ],
        ),
        const SizedBox(height: 7),
        ClipRRect(
          borderRadius: BorderRadius.circular(999),
          child: LinearProgressIndicator(
            value: normalized,
            minHeight: 6,
            backgroundColor: p.surface2,
            valueColor: AlwaysStoppedAnimation<Color>(p.gold),
          ),
        ),
      ],
    );
  }
}

class _ContractDynamicsCard extends StatelessWidget {
  const _ContractDynamicsCard({required this.items, required this.formatMoney});

  final List<CustomerMonthlyPoint> items;
  final String Function(double?) formatMoney;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final visible = items.length > 6 ? items.sublist(items.length - 6) : items;
    final maxValue = visible.fold<double>(
      0,
      (max, item) => item.totalValue > max ? item.totalValue : max,
    );
    final maxCount = visible.fold<int>(
      0,
      (max, item) => item.count > max ? item.count : max,
    );

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.timeline_rounded, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Динамика контрактов',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          for (var i = 0; i < visible.length; i++) ...[
            _MonthlyDynamicsRow(
              item: visible[i],
              maxValue: maxValue,
              maxCount: maxCount,
              formatMoney: formatMoney,
            ),
            if (i != visible.length - 1) const SizedBox(height: 10),
          ],
        ],
      ),
    );
  }
}

class _MonthlyDynamicsRow extends StatelessWidget {
  const _MonthlyDynamicsRow({
    required this.item,
    required this.maxValue,
    required this.maxCount,
    required this.formatMoney,
  });

  final CustomerMonthlyPoint item;
  final double maxValue;
  final int maxCount;
  final String Function(double?) formatMoney;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final valueRatio = maxValue > 0 ? item.totalValue / maxValue : 0.0;
    final countRatio = maxCount > 0 ? item.count / maxCount : 0.0;
    final normalized = (maxValue > 0 ? valueRatio : countRatio)
        .clamp(0.0, 1.0)
        .toDouble();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            SizedBox(
              width: 54,
              child: Text(
                _monthLabel(item.month, item.year),
                maxLines: 1,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                '${item.count} контр.',
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w700,
                  color: p.inkDim,
                ),
              ),
            ),
            const SizedBox(width: 10),
            Flexible(
              child: Text(
                formatMoney(item.totalValue),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                textAlign: TextAlign.right,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 11,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 7),
        ClipRRect(
          borderRadius: BorderRadius.circular(999),
          child: LinearProgressIndicator(
            value: normalized,
            minHeight: 6,
            backgroundColor: p.surface2,
            valueColor: AlwaysStoppedAnimation<Color>(p.accent),
          ),
        ),
      ],
    );
  }

  String _monthLabel(int month, int year) {
    const names = [
      'янв',
      'фев',
      'мар',
      'апр',
      'май',
      'июн',
      'июл',
      'авг',
      'сен',
      'окт',
      'ноя',
      'дек',
    ];
    final monthName = month >= 1 && month <= 12 ? names[month - 1] : 'мес';
    return '$monthName ${year.toString().padLeft(4, '0').substring(2)}';
  }
}

class _ContractStructureCard extends StatelessWidget {
  const _ContractStructureCard({
    required this.lawItems,
    required this.stageItems,
    required this.methodItems,
    required this.typeItems,
    required this.formatMoney,
    required this.formatPct,
  });

  final List<CustomerBreakdownItem> lawItems;
  final List<CustomerBreakdownItem> stageItems;
  final List<CustomerBreakdownItem> methodItems;
  final List<CustomerBreakdownItem> typeItems;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.account_tree_rounded, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Структура контрактов',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          if (lawItems.isNotEmpty) ...[
            const SizedBox(height: 12),
            _BreakdownSection(
              title: 'Законы',
              items: lawItems,
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          ],
          if (stageItems.isNotEmpty) ...[
            if (lawItems.isNotEmpty) const SizedBox(height: 14),
            _BreakdownSection(
              title: 'Статусы',
              items: stageItems.take(5).toList(),
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          ],
          if (methodItems.isNotEmpty) ...[
            if (lawItems.isNotEmpty || stageItems.isNotEmpty)
              const SizedBox(height: 14),
            _BreakdownSection(
              title: 'Способы',
              items: methodItems.take(5).toList(),
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          ],
          if (typeItems.isNotEmpty) ...[
            if (lawItems.isNotEmpty ||
                stageItems.isNotEmpty ||
                methodItems.isNotEmpty)
              const SizedBox(height: 14),
            _BreakdownSection(
              title: 'Конкурентность',
              items: typeItems,
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          ],
        ],
      ),
    );
  }
}

class _BreakdownSection extends StatelessWidget {
  const _BreakdownSection({
    required this.title,
    required this.items,
    required this.formatMoney,
    required this.formatPct,
  });

  final String title;
  final List<CustomerBreakdownItem> items;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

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
            fontSize: 12,
            fontWeight: FontWeight.w800,
            color: p.inkDim,
          ),
        ),
        const SizedBox(height: 8),
        for (var i = 0; i < items.length; i++) ...[
          _BreakdownRow(
            item: items[i],
            formatMoney: formatMoney,
            formatPct: formatPct,
          ),
          if (i != items.length - 1) const SizedBox(height: 10),
        ],
      ],
    );
  }
}

class _BreakdownRow extends StatelessWidget {
  const _BreakdownRow({
    required this.item,
    required this.formatMoney,
    required this.formatPct,
  });

  final CustomerBreakdownItem item;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final normalized = (item.countPercent / 100).clamp(0.0, 1.0).toDouble();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    item.label,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w800,
                      color: p.ink,
                      height: 1.2,
                    ),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    formatMoney(item.totalValue),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w600,
                      color: p.inkDim,
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(width: 10),
            Text(
              '${item.count} · ${formatPct(item.countPercent)}',
              maxLines: 1,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w900,
                color: p.ink,
              ),
            ),
          ],
        ),
        const SizedBox(height: 7),
        ClipRRect(
          borderRadius: BorderRadius.circular(999),
          child: LinearProgressIndicator(
            value: normalized,
            minHeight: 6,
            backgroundColor: p.surface2,
            valueColor: AlwaysStoppedAnimation<Color>(p.accent2),
          ),
        ),
      ],
    );
  }
}

class _MetricsGrid extends StatelessWidget {
  const _MetricsGrid({required this.items});

  final List<_Metric> items;

  @override
  Widget build(BuildContext context) {
    return GridView.builder(
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      itemCount: items.length,
      gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
        crossAxisCount: 2,
        crossAxisSpacing: 10,
        mainAxisSpacing: 10,
        mainAxisExtent: 88,
      ),
      itemBuilder: (context, i) => _MetricTile(metric: items[i]),
    );
  }
}

class _MetricTile extends StatelessWidget {
  const _MetricTile({required this.metric});

  final _Metric metric;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final valueFontSize = _valueFontSize(metric.value);
    return _Card(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            metric.label,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w600,
              color: p.inkDim,
            ),
          ),
          const Spacer(),
          SizedBox(
            width: double.infinity,
            child: FittedBox(
              alignment: Alignment.centerLeft,
              fit: BoxFit.scaleDown,
              child: Text(
                metric.value,
                maxLines: 1,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: valueFontSize,
                  fontWeight: FontWeight.w900,
                  color: p.ink,
                  height: 1.05,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  double _valueFontSize(String value) {
    if (value.length > 18) return 15;
    if (value.length > 12) return 16;
    return 19;
  }
}

class _AdvancedSuppliersCard extends StatelessWidget {
  const _AdvancedSuppliersCard({
    required this.items,
    required this.formatMoney,
    required this.formatPct,
  });

  final List<CustomerSupplierAnalyticsItem> items;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    return _ShareListCard(
      title: 'Поставщики',
      icon: Icons.groups_rounded,
      children: items
          .take(5)
          .map(
            (s) => _ShareRow(
              title: s.name ?? 'ИНН ${s.inn}',
              subtitle: 'ИНН ${s.inn} · ${s.count} контр.',
              totalValue: s.totalValue,
              sharePercent: s.valueSharePercent,
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          )
          .toList(),
    );
  }
}

class _AdvancedOkpdCard extends StatelessWidget {
  const _AdvancedOkpdCard({
    required this.items,
    required this.formatMoney,
    required this.formatPct,
  });

  final List<CustomerOkpdAnalyticsItem> items;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    return _ShareListCard(
      title: 'Группы ОКПД2',
      icon: Icons.category_rounded,
      children: items
          .take(5)
          .map(
            (o) => _ShareRow(
              title: o.name ?? o.code,
              subtitle: '${o.code} · ${o.count} контр.',
              totalValue: o.totalValue,
              sharePercent: o.valueSharePercent,
              formatMoney: formatMoney,
              formatPct: formatPct,
            ),
          )
          .toList(),
    );
  }
}

class _SupplierRegionsCard extends StatelessWidget {
  const _SupplierRegionsCard({
    required this.items,
    required this.formatMoney,
    required this.formatPct,
  });

  final List<CustomerRegionItem> items;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  static const _maxRows = 8;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final visible =
        items.length > _maxRows ? items.take(_maxRows).toList() : items;
    final hidden = items.length - visible.length;

    return _ShareListCard(
      title: 'География поставщиков',
      icon: Icons.public_rounded,
      children: [
        for (final r in visible)
          _RegionShareRow(
            item: r,
            formatMoney: formatMoney,
            formatPct: formatPct,
          ),
        if (hidden > 0)
          Text(
            '+$hidden ${_pluralRegions(hidden)}',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 12,
              fontWeight: FontWeight.w700,
              color: p.inkDim,
            ),
          ),
      ],
    );
  }

  String _pluralRegions(int n) {
    final mod10 = n % 10;
    final mod100 = n % 100;
    if (mod10 == 1 && mod100 != 11) return 'регион';
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 10 || mod100 >= 20)) {
      return 'региона';
    }
    return 'регионов';
  }
}

class _RegionShareRow extends StatelessWidget {
  const _RegionShareRow({
    required this.item,
    required this.formatMoney,
    required this.formatPct,
  });

  final CustomerRegionItem item;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final normalized =
        (item.supplierSharePercent / 100).clamp(0.0, 1.0).toDouble();
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      item.name,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 13,
                        fontWeight: FontWeight.w800,
                        color: p.ink,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      '${formatMoney(item.totalValue)} · ${formatPct(item.valueSharePercent)} от суммы',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 11,
                        fontWeight: FontWeight.w600,
                        color: p.inkDim,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 10),
              Flexible(
                child: Text(
                  '${item.supplierCount} · ${formatPct(item.supplierSharePercent)}',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  textAlign: TextAlign.right,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w900,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 7),
          ClipRRect(
            borderRadius: BorderRadius.circular(999),
            child: LinearProgressIndicator(
              value: normalized,
              minHeight: 6,
              backgroundColor: p.surface2,
              valueColor: AlwaysStoppedAnimation<Color>(p.accent),
            ),
          ),
        ],
      ),
    );
  }
}

class _ShareListCard extends StatelessWidget {
  const _ShareListCard({
    required this.title,
    required this.icon,
    required this.children,
  });

  final String title;
  final IconData icon;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(icon, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  title,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          ...children,
        ],
      ),
    );
  }
}

class _ShareRow extends StatelessWidget {
  const _ShareRow({
    required this.title,
    required this.subtitle,
    required this.totalValue,
    required this.sharePercent,
    required this.formatMoney,
    required this.formatPct,
  });

  final String title;
  final String subtitle;
  final double totalValue;
  final double sharePercent;
  final String Function(double?) formatMoney;
  final String Function(double?) formatPct;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final normalized = (sharePercent / 100).clamp(0.0, 1.0).toDouble();
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      title,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 13,
                        fontWeight: FontWeight.w800,
                        color: p.ink,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      subtitle,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 11,
                        fontWeight: FontWeight.w600,
                        color: p.inkDim,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 10),
              Flexible(
                child: Text(
                  '${formatPct(sharePercent)} · ${formatMoney(totalValue)}',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  textAlign: TextAlign.right,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w900,
                    color: p.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 7),
          ClipRRect(
            borderRadius: BorderRadius.circular(999),
            child: LinearProgressIndicator(
              value: normalized,
              minHeight: 6,
              backgroundColor: p.surface2,
              valueColor: AlwaysStoppedAnimation<Color>(p.accent),
            ),
          ),
        ],
      ),
    );
  }
}

class _TopSuppliersCard extends StatelessWidget {
  const _TopSuppliersCard({required this.items, required this.formatMoney});

  final List<CustomerTopSupplier> items;
  final String Function(double?) formatMoney;

  @override
  Widget build(BuildContext context) {
    return _TopListCard(
      title: 'Топ поставщиков',
      icon: Icons.groups_rounded,
      children: items
          .map(
            (s) => _TopRow(
              title: s.name ?? 'ИНН ${s.inn}',
              subtitle: 'ИНН ${s.inn} · ${s.count} контр.',
              value: formatMoney(s.totalValue),
            ),
          )
          .toList(),
    );
  }
}

class _TopOkpdCard extends StatelessWidget {
  const _TopOkpdCard({required this.items, required this.formatMoney});

  final List<CustomerTopOkpd> items;
  final String Function(double?) formatMoney;

  @override
  Widget build(BuildContext context) {
    return _TopListCard(
      title: 'Топ ОКПД2',
      icon: Icons.category_rounded,
      children: items
          .map(
            (o) => _TopRow(
              title: o.name ?? o.code,
              subtitle: o.code,
              value: '${o.count} · ${formatMoney(o.totalValue)}',
            ),
          )
          .toList(),
    );
  }
}

class _TopListCard extends StatelessWidget {
  const _TopListCard({
    required this.title,
    required this.icon,
    required this.children,
  });

  final String title;
  final IconData icon;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(icon, size: 18, color: p.accent2),
              const SizedBox(width: 8),
              Text(
                title,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 15,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          ...children,
        ],
      ),
    );
  }
}

class _TopRow extends StatelessWidget {
  const _TopRow({
    required this.title,
    required this.subtitle,
    required this.value,
  });

  final String title;
  final String subtitle;
  final String value;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 13,
                    fontWeight: FontWeight.w700,
                    color: p.ink,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  subtitle,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w500,
                    color: p.inkDim,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: 10),
          Text(
            value,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 12,
              fontWeight: FontWeight.w800,
              color: p.ink,
            ),
          ),
        ],
      ),
    );
  }
}

class _LockedStatsCard extends StatelessWidget {
  const _LockedStatsCard({required this.statsLocked});

  final bool statsLocked;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return _Card(
      child: Row(
        children: [
          Icon(
            statsLocked ? Icons.lock_rounded : Icons.hourglass_empty_rounded,
            color: p.gold,
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Text(
              statsLocked
                  ? 'Полный анализ заказчика доступен в PRO.'
                  : 'Статистика заказчика ещё собирается.',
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

class _ErrorState extends StatelessWidget {
  const _ErrorState({required this.error});

  final Object? error;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final isNotFound =
        error is DioException &&
        (error as DioException).response?.statusCode == 404;
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Text(
          isNotFound
              ? 'Профиль заказчика пока не найден.'
              : 'Не удалось загрузить заказчика.',
          textAlign: TextAlign.center,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 14,
            fontWeight: FontWeight.w700,
            color: p.inkDim,
          ),
        ),
      ),
    );
  }
}

class _Card extends StatelessWidget {
  const _Card({required this.child, this.padding = const EdgeInsets.all(14)});

  final Widget child;
  final EdgeInsets padding;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      width: double.infinity,
      padding: padding,
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: p.border),
      ),
      child: child,
    );
  }
}

class _Chip extends StatelessWidget {
  const _Chip({required this.text});

  final String text;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
      decoration: BoxDecoration(
        color: p.surface2,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: p.border),
      ),
      child: Text(
        text,
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 11,
          fontWeight: FontWeight.w700,
          color: p.inkDim,
        ),
      ),
    );
  }
}

class _InfoRow extends StatelessWidget {
  const _InfoRow({required this.icon, required this.text, this.color});

  final IconData icon;
  final String text;
  final Color? color;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(icon, size: 16, color: color ?? p.inkDim),
        const SizedBox(width: 8),
        Expanded(
          child: Text(
            text,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 12,
              height: 1.35,
              fontWeight: FontWeight.w600,
              color: p.inkDim,
            ),
          ),
        ),
      ],
    );
  }
}

class _Metric {
  final String label;
  final String value;

  const _Metric(this.label, this.value);
}
