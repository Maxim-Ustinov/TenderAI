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
    return [
      _ProfileCard(profile: profile),
      const SizedBox(height: 14),
      if (stats == null) ...[
        _LockedStatsCard(statsLocked: analytics.statsLocked),
      ] else ...[
        _AiSummaryCard(stats: stats),
        const SizedBox(height: 14),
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
        if (stats.topSuppliers.isNotEmpty)
          _TopSuppliersCard(
            items: stats.topSuppliers,
            formatMoney: _formatMoney,
          ),
        if (stats.topSuppliers.isNotEmpty) const SizedBox(height: 14),
        if (stats.topOkpd.isNotEmpty)
          _TopOkpdCard(items: stats.topOkpd, formatMoney: _formatMoney),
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

class _AiSummaryCard extends StatelessWidget {
  const _AiSummaryCard({required this.stats});

  final CustomerProfileStats stats;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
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
          if (stats.aiSummary != null && stats.aiSummary!.isNotEmpty) ...[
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
