import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/personal_score.dart';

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

  Color _profitabilityColor(int? value) {
    if (value == null) return Colors.grey;
    if (value >= 60) return Colors.green;
    if (value >= 30) return Colors.orange;
    return Colors.red;
  }

  String _formatPrice(double? price, String? currency) {
    if (price == null) return '—';
    final str = price.toStringAsFixed(0);
    final withSeparators = str.replaceAllMapped(
      RegExp(r'(\d)(?=(\d{3})+(?!\d))'),
      (m) => '${m[1]} ',
    );
    return '$withSeparators ${currency ?? '₽'}';
  }

  String _formatDate(DateTime? date) {
    if (date == null) return '—';
    return '${date.day.toString().padLeft(2, '0')}.'
        '${date.month.toString().padLeft(2, '0')}.'
        '${date.year}';
  }

  @override
  Widget build(BuildContext context) {
    final score = tender.tenderScore;
    final price = tender.contractPrice;
    final deadline = tender.tenderProcedure?.applicationDeadline;
    final customer = tender.customer?.organization;

    return Card(
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                    decoration: BoxDecoration(
                      color: _profitabilityColor(score?.profitability),
                      borderRadius: BorderRadius.circular(12),
                    ),
                    child: Text(
                      score?.profitability?.toString() ?? '—',
                      style: const TextStyle(fontSize: 12, color: Colors.white),
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      tender.title ?? 'Без названия',
                      style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              Text(
                _formatPrice(price?.startPrice, price?.currency),
                style: const TextStyle(fontSize: 14, fontWeight: FontWeight.bold),
              ),
              const SizedBox(height: 4),
              Text(
                '${tender.regionCode ?? '—'} • ${tender.lawType ?? '—'} • ${tender.stage ?? '—'}',
                style: const TextStyle(fontSize: 12, color: Colors.grey),
              ),
              if (customer != null) ...[
                const SizedBox(height: 4),
                Text(
                  customer,
                  style: const TextStyle(fontSize: 12),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ],
              if (deadline != null) ...[
                const SizedBox(height: 4),
                Text(
                  'До ${_formatDate(deadline)}',
                  style: const TextStyle(fontSize: 12),
                ),
              ],
              if (personalScore != null) ...[
                const SizedBox(height: 8),
                Container(
                  padding: const EdgeInsets.all(8),
                  decoration: BoxDecoration(
                    color: Colors.blue.shade50,
                    borderRadius: BorderRadius.circular(8),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Ваш шанс: ${personalScore!.winChance}%',
                        style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        personalScore!.reasoning,
                        style: const TextStyle(fontSize: 11, color: Colors.black54),
                      ),
                    ],
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
