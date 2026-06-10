import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:tender_ai/core/theme/app_palette.dart';

class TenderCard extends StatelessWidget {
  final Tender tender;
  final PersonalScore? personalScore;
  final VoidCallback? onTap;

  const TenderCard({
    super.key,
    required this.tender,
    this.personalScore,
    this.onTap,
  });

  ({Color fg, Color bg, Color border}) _scoreColors(AppPalette p, int? value) {
    if (value == null) {
      return (fg: p.inkDim, bg: p.surface2, border: p.border);
    }
    if (value >= 60) {
      return (
        fg: p.green,
        bg: p.green.withValues(alpha: 0.14),
        border: p.green.withValues(alpha: 0.25),
      );
    }
    if (value >= 30) {
      return (
        fg: p.orange,
        bg: p.orange.withValues(alpha: 0.14),
        border: p.orange.withValues(alpha: 0.25),
      );
    }
    return (
      fg: p.red,
      bg: p.red.withValues(alpha: 0.14),
      border: p.red.withValues(alpha: 0.25),
    );
  }

  ({Color fg, Color bg, Color border}) _deadlineColors(
    AppPalette p,
    DateTime? d,
  ) {
    if (d == null) {
      return (fg: p.inkDim, bg: p.surface2, border: p.border);
    }
    final days = _calendarDaysUntil(d);
    if (days <= 3) {
      return (
        fg: p.red,
        bg: p.red.withValues(alpha: 0.14),
        border: p.red.withValues(alpha: 0.20),
      );
    }
    if (days <= 10) {
      return (
        fg: p.orange,
        bg: p.orange.withValues(alpha: 0.14),
        border: p.orange.withValues(alpha: 0.20),
      );
    }
    return (fg: p.inkDim, bg: p.surface2, border: p.border);
  }

  int _calendarDaysUntil(DateTime date) {
    // date приходит из API как UTC (DateTime.parse ISO с Z) — сравниваем в локальном
    // календаре пользователя, иначе восточные пояса/вечерний UTC дают off-by-one.
    final local = date.toLocal();
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final target = DateTime(local.year, local.month, local.day);
    return target.difference(today).inDays;
  }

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
    final d = date.toLocal();
    return '${d.day.toString().padLeft(2, '0')}.'
        '${d.month.toString().padLeft(2, '0')}';
  }

  String _deadlineLabel(DateTime? d) {
    if (d == null) return '—';
    final days = _calendarDaysUntil(d);
    final base = 'До ${_formatDate(d)}';
    if (days < 0) return '$base · истёк';
    if (days == 0) return '$base · сегодня';
    if (days <= 10) return '$base · $days дн';
    return base;
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final score = tender.tenderScore;
    final price = tender.contractPrice;
    final deadline = tender.tenderProcedure?.applicationDeadline;
    final customer = tender.customer?.organization;

    // Metacritic-квадрат: effective OverallScore (бэк уже подменил по тарифу:
    // Free — tender-only, Pro — customer-aware ?? tender-only). null → «—».
    // Предварительная оценка (без заказчика) помечается warning-иконкой.
    final displayedScore = score?.overallScore;
    final showScoreWarning = score != null && score.isOverallScorePreliminary;
    final scoreColors = _scoreColors(p, displayedScore);
    final deadlineColors = _deadlineColors(p, deadline);

    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: p.border, width: 1),
      ),
      child: Material(
        color: Colors.transparent,
        child: InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(18),
          child: Stack(
            children: [
              Positioned(
                left: 0,
                top: 0,
                bottom: 0,
                child: Container(
                  width: 4,
                  decoration: BoxDecoration(
                    color: scoreColors.fg,
                    borderRadius: const BorderRadius.only(
                      topLeft: Radius.circular(18),
                      bottomLeft: Radius.circular(18),
                    ),
                  ),
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(18, 14, 14, 14),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Stack(
                          children: [
                            Container(
                              width: 46,
                              height: 46,
                              decoration: BoxDecoration(
                                color: scoreColors.bg,
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(color: scoreColors.border),
                              ),
                              child: Column(
                                mainAxisAlignment: MainAxisAlignment.center,
                                children: [
                                  Text(
                                    displayedScore?.toString() ?? '—',
                                    style: TextStyle(
                                      fontFamily: 'Manrope',
                                      fontSize: 16,
                                      fontWeight: FontWeight.w800,
                                      color: scoreColors.fg,
                                      height: 1,
                                    ),
                                  ),
                                  const SizedBox(height: 2),
                                  Text(
                                    'БАЛЛ',
                                    style: TextStyle(
                                      fontFamily: 'Manrope',
                                      fontSize: 8,
                                      fontWeight: FontWeight.w700,
                                      letterSpacing: 0.5,
                                      color: scoreColors.fg.withValues(
                                        alpha: 0.85,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            if (showScoreWarning)
                              Positioned(
                                top: 3,
                                right: 3,
                                child: Icon(
                                  Icons.priority_high_rounded,
                                  size: 11,
                                  color: p.orange,
                                ),
                              ),
                          ],
                        ),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                tender.title ?? 'Без названия',
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  fontFamily: 'Manrope',
                                  fontSize: 14,
                                  fontWeight: FontWeight.w700,
                                  color: p.ink,
                                  height: 1.35,
                                ),
                              ),
                              if (customer != null) ...[
                                const SizedBox(height: 4),
                                Row(
                                  children: [
                                    Icon(
                                      Icons.account_balance_outlined,
                                      size: 11,
                                      color: p.inkDim,
                                    ),
                                    const SizedBox(width: 4),
                                    Expanded(
                                      child: Text(
                                        customer,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                        style: TextStyle(
                                          fontFamily: 'Manrope',
                                          fontSize: 11,
                                          fontWeight: FontWeight.w500,
                                          color: p.inkDim,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ],
                            ],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 12),
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Expanded(
                          child: RichText(
                            text: TextSpan(
                              style: const TextStyle(fontFamily: 'Manrope'),
                              children: [
                                TextSpan(
                                  text: _formatPrice(price?.startPrice),
                                  style: TextStyle(
                                    fontSize: 22,
                                    fontWeight: FontWeight.w800,
                                    letterSpacing: -0.4,
                                    color: p.ink,
                                  ),
                                ),
                                TextSpan(
                                  text: ' ${price?.currency ?? '₽'}',
                                  style: TextStyle(
                                    fontSize: 14,
                                    fontWeight: FontWeight.w600,
                                    color: p.inkDim,
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),
                        if (deadline != null)
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 9,
                              vertical: 5,
                            ),
                            decoration: BoxDecoration(
                              color: deadlineColors.bg,
                              borderRadius: BorderRadius.circular(8),
                              border: Border.all(color: deadlineColors.border),
                            ),
                            child: Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(
                                  Icons.schedule_rounded,
                                  size: 11,
                                  color: deadlineColors.fg,
                                ),
                                const SizedBox(width: 5),
                                Text(
                                  _deadlineLabel(deadline),
                                  style: TextStyle(
                                    fontFamily: 'Manrope',
                                    fontSize: 11,
                                    fontWeight: FontWeight.w600,
                                    color: deadlineColors.fg,
                                  ),
                                ),
                              ],
                            ),
                          ),
                      ],
                    ),
                    const SizedBox(height: 10),
                    Wrap(
                      spacing: 6,
                      runSpacing: 6,
                      children: [
                        if (tender.regionCode != null)
                          _Tag(text: tender.regionCode!),
                        if (tender.lawType != null)
                          _Tag(text: tender.lawType!, accent: true),
                        if (tender.stage != null) _Tag(text: tender.stage!),
                      ],
                    ),
                    if (personalScore != null) ...[
                      const SizedBox(height: 12),
                      _AiBlock(score: personalScore!),
                    ],
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Tag extends StatelessWidget {
  const _Tag({required this.text, this.accent = false});
  final String text;
  final bool accent;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final fg = accent ? p.accent2 : p.inkDim;
    final bg = accent ? p.accent2.withValues(alpha: 0.10) : p.surface2;
    final border = accent ? p.accent2.withValues(alpha: 0.20) : p.border;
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

class _AiBlock extends StatelessWidget {
  const _AiBlock({required this.score});
  final PersonalScore score;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final pct = (score.winChance.clamp(0, 100)) / 100.0;
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 12),
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [
            p.accent.withValues(alpha: 0.10),
            p.accent.withValues(alpha: 0.04),
          ],
        ),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: p.accent.withValues(alpha: 0.22)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.auto_awesome, size: 12, color: p.accent2),
              const SizedBox(width: 6),
              Text(
                'AI-ПРОГНОЗ',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 10,
                  fontWeight: FontWeight.w800,
                  letterSpacing: 0.8,
                  color: p.accent2,
                ),
              ),
              const Spacer(),
              Text(
                '${score.winChance}%',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
            ],
          ),
          const SizedBox(height: 6),
          ClipRRect(
            borderRadius: BorderRadius.circular(3),
            child: Stack(
              children: [
                Container(
                  height: 4,
                  color: Colors.white.withValues(alpha: 0.06),
                ),
                FractionallySizedBox(
                  widthFactor: pct,
                  child: Container(
                    height: 4,
                    decoration: BoxDecoration(
                      gradient: LinearGradient(
                        colors: [p.accent, p.accent2],
                      ),
                      boxShadow: [
                        BoxShadow(
                          color: p.accent.withValues(alpha: 0.5),
                          blurRadius: 8,
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 8),
          Text(
            score.reasoning,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w500,
              color: p.inkDim,
              height: 1.45,
            ),
          ),
        ],
      ),
    );
  }
}
