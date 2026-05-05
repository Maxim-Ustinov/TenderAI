import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:url_launcher/url_launcher.dart';

class TenderScreen extends StatelessWidget {
  final Tender tender;
  final PersonalScore? personalScore;

  const TenderScreen({
    super.key,
    required this.tender,
    this.personalScore,
  });

  String _formatPrice(double? price, String? currency) {
    if (price == null) return '—';
    final str = price.toStringAsFixed(0).replaceAllMapped(
      RegExp(r'(\d)(?=(\d{3})+(?!\d))'),
      (m) => '${m[1]} ',
    );
    return '$str ${currency ?? '₽'}';
  }

  String _formatDate(DateTime? date) {
    if (date == null) return '—';
    return '${date.day.toString().padLeft(2, '0')}.'
        '${date.month.toString().padLeft(2, '0')}.'
        '${date.year}';
  }

  @override
  Widget build(BuildContext context) {
    final price = tender.contractPrice;
    final procedure = tender.tenderProcedure;
    final customer = tender.customer;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Тендер'),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              tender.title ?? 'Без названия',
              style: const TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: _buildStatCard(
                    'Бюджет',
                    _formatPrice(price?.startPrice, price?.currency),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: _buildStatCard(
                    'Размещено',
                    _formatDate(tender.publishedAt),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),
            if (tender.tenderScore != null) _buildAiScore(tender.tenderScore!),
            if (personalScore != null) ...[
              const SizedBox(height: 16),
              _buildPersonalScore(personalScore!),
            ],
            const SizedBox(height: 16),
            _buildDetailRow('Заказчик', customer?.organization),
            _buildDetailRow('ИНН', customer?.inn),
            _buildDetailRow('Этап', tender.stage),
            _buildDetailRow('Закон', tender.lawType),
            _buildDetailRow('Регион', tender.regionCode),
            _buildDetailRow('Подача заявок до', _formatDate(procedure?.applicationDeadline)),
            _buildDetailRow('Рассмотрение', _formatDate(procedure?.proposalDate)),
            const SizedBox(height: 24),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                icon: const Icon(Icons.open_in_new),
                label: const Text('Открыть на сайте'),
                onPressed: () async {
                  if (tender.url != null) {
                    await launchUrl(
                      Uri.parse(tender.url!),
                      mode: LaunchMode.externalApplication,
                    );
                  }
                },
              ),
            ),
          ],
        ),
      ),
    );
  }
}

Widget _buildStatCard(String label, String value) {
  return Card(
    child: Padding(
      padding: const EdgeInsets.all(12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(label, style: const TextStyle(fontSize: 12, color: Colors.grey)),
          const SizedBox(height: 8),
          Text(value, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
        ],
      ),
    ),
  );
}

Widget _buildAiScore(TenderScore score) {
  return Card(
    child: Padding(
      padding: const EdgeInsets.all(12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            'AI-оценка',
            style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
          ),
          const SizedBox(height: 12),
          _scoreRow('Выгодность', score.profitability),
          const SizedBox(height: 4),
          _scoreRow('Конкуренция', score.competition),
          if (score.description != null && score.description!.isNotEmpty) ...[
            const SizedBox(height: 10),
            Text(
              score.description!,
              style: const TextStyle(fontSize: 14),
            ),
          ],
        ],
      ),
    ),
  );
}

Widget _buildPersonalScore(PersonalScore score) {
  return Card(
    color: Colors.blue.shade50,
    child: Padding(
      padding: const EdgeInsets.all(12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            'Ваша оценка',
            style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
          ),
          const SizedBox(height: 12),
          _scoreRow('Шанс победы', score.winChance),
          if (score.reasoning.isNotEmpty) ...[
            const SizedBox(height: 10),
            Text(
              score.reasoning,
              style: const TextStyle(fontSize: 14),
            ),
          ],
        ],
      ),
    ),
  );
}

Widget _scoreRow(String label, int? value) {
  return Row(
    children: [
      Text(label, style: const TextStyle(fontSize: 12, color: Colors.grey)),
      const SizedBox(width: 8),
      Text(
        value != null ? '$value / 100' : 'Без оценки',
        style: const TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
      ),
    ],
  );
}

Widget _buildDetailRow(String label, String? value) {
  if (value == null || value == '—') return const SizedBox.shrink();
  return Card(
    child: Padding(
      padding: const EdgeInsets.all(12),
      child: Row(
        children: [
          Text(label, style: const TextStyle(fontSize: 12, color: Colors.grey)),
          const SizedBox(width: 8),
          Expanded(
            child: Text(
              value,
              style: const TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
            ),
          ),
        ],
      ),
    ),
  );
}
