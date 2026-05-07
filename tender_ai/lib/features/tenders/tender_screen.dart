import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:url_launcher/url_launcher.dart';

class TenderScreen extends StatelessWidget {
  final Tender tender;
  final PersonalScore? personalScore;

  const TenderScreen({
    super.key,
    required this.tender,
    this.personalScore,
  });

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
    final days = d.difference(DateTime.now()).inDays;
    if (days <= 3) {
      return (
        fg: p.red,
        bg: p.red.withValues(alpha: 0.14),
        border: p.red.withValues(alpha: 0.25),
        badge: days <= 0 ? 'сегодня' : '$days дн',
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
                    ),
                  const SizedBox(height: 18),
                  _PriceCard(
                    price: _formatPrice(price?.startPrice),
                    currency: price?.currency ?? '₽',
                    deadline: deadline,
                    deadlineColors: deadlineColors,
                  ),
                  const SizedBox(height: 18),
                  if (tender.tenderScore != null) ...[
                    _SectionHead(
                      icon: Icons.auto_awesome,
                      iconColor: p.accent2,
                      title: 'AI-ОЦЕНКА ТЕНДЕРА',
                    ),
                    const SizedBox(height: 10),
                    _AiScoreCard(score: tender.tenderScore!),
                    const SizedBox(height: 18),
                  ],
                  if (personalScore != null) ...[
                    _SectionHead(
                      icon: Icons.gps_fixed_rounded,
                      iconColor: p.gold,
                      title: 'ПЕРСОНАЛЬНЫЙ ПРОГНОЗ',
                    ),
                    const SizedBox(height: 10),
                    _PersonalScoreCard(score: personalScore!),
                    const SizedBox(height: 18),
                  ],
                  _SectionHead(
                    icon: Icons.list_alt_rounded,
                    iconColor: p.inkDim,
                    title: 'ДЕТАЛИ ЗАКУПКИ',
                  ),
                  const SizedBox(height: 10),
                  _DetailsCard(
                    rows: [
                      ('Заказчик', customer?.organization),
                      ('ИНН', customer?.inn),
                      ('Этап', tender.stage),
                      ('Закон', tender.lawType),
                      ('Регион', customer?.region ?? tender.regionCode),
                      (
                        'Подача заявок до',
                        deadline != null ? _formatDate(deadline) : null
                      ),
                      (
                        'Рассмотрение',
                        procedure?.proposalDate != null
                            ? _formatDate(procedure!.proposalDate)
                            : null,
                      ),
                    ],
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
                            ScaffoldMessenger.of(context).showSnackBar(
                              const SnackBar(
                                content: Text('Не удалось открыть ссылку'),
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
  const _AppBarBtn({
    required this.icon,
    this.color,
    required this.onTap,
  });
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

class _CustomerBlock extends StatelessWidget {
  const _CustomerBlock({
    required this.name,
    required this.inn,
    required this.publishedAt,
  });
  final String name;
  final String? inn;
  final DateTime? publishedAt;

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
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: p.border),
      ),
      child: Row(
        children: [
          Container(
            width: 36,
            height: 36,
            decoration: BoxDecoration(
              color: p.accent.withValues(alpha: 0.12),
              borderRadius: BorderRadius.circular(10),
              border: Border.all(
                color: p.accent.withValues(alpha: 0.22),
              ),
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
        border: Border.all(
          color: p.accent.withValues(alpha: 0.25),
        ),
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
                border: Border(
                  top: BorderSide(color: p.borderSoft, width: 1),
                ),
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
                          '${deadline!.day.toString().padLeft(2, '0')}.'
                          '${deadline!.month.toString().padLeft(2, '0')}.'
                          '${deadline!.year}',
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
        Text(
          title,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 11,
            fontWeight: FontWeight.w800,
            letterSpacing: 1.2,
            color: p.inkDim,
          ),
        ),
      ],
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
          if (score.description != null && score.description!.isNotEmpty) ...[
            const SizedBox(height: 14),
            Container(
              padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
              decoration: BoxDecoration(
                color: p.accent.withValues(alpha: 0.08),
                borderRadius: const BorderRadius.only(
                  topRight: Radius.circular(10),
                  bottomRight: Radius.circular(10),
                ),
                border: Border(
                  left: BorderSide(color: p.accent, width: 2),
                ),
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
  const _Metric({required this.label, required this.value, required this.color});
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
                Container(
                  height: 4,
                  color: p.inkMute.withValues(alpha: 0.15),
                ),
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
        border: Border.all(
          color: p.gold.withValues(alpha: 0.28),
        ),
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
                  border: Border.all(
                    color: p.gold.withValues(alpha: 0.32),
                  ),
                ),
                child: Icon(
                  Icons.gps_fixed_rounded,
                  size: 20,
                  color: p.gold,
                ),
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
                Container(
                  height: 6,
                  color: p.inkMute.withValues(alpha: 0.15),
                ),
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
              padding: const EdgeInsets.symmetric(
                horizontal: 14,
                vertical: 13,
              ),
              decoration: BoxDecoration(
                border: Border(
                  bottom: i == visible.length - 1
                      ? BorderSide.none
                      : BorderSide(color: p.borderSoft),
                ),
              ),
              child: Row(
                children: [
                  Text(
                    visible[i].$1,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w500,
                      color: p.inkDim,
                    ),
                  ),
                  const Spacer(),
                  Flexible(
                    child: Text(
                      visible[i].$2!,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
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
      ),
    );
  }
}
