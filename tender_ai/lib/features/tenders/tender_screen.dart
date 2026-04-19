import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/tender_score.dart';
import 'package:url_launcher/url_launcher.dart';

class TenderScreen extends StatelessWidget
{
  final Tender tender;
  const TenderScreen({super.key, required this.tender});
  @override 
  Widget build(BuildContext context)
  {
    return Scaffold(
      appBar: AppBar(
        title: Text('Тендер'),
      ),
      body: SingleChildScrollView(
        padding: EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              tender.title ?? 'Без названия',
              style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
            ),
            SizedBox(height: 16),
            Row(
              children: [
                Expanded(child: _buildStatCard('Бюджет', '${tender.budget} ₽')),
                SizedBox(width: 8),
                Expanded(child: _buildStatCard('Размещено', '${tender.publishedAt}')),
              ],
            ),
            SizedBox(height: 16),
            if (tender.tenderScore != null) _buildAiScore(tender.tenderScore!),
            SizedBox(height: 16),
            _buildDetailRow('Заказчик', tender.customerName),
            _buildDetailRow('Этап', tender.stage),
            _buildDetailRow('Закон', tender.lawType),
            _buildDetailRow('Регион', tender.regionCode),
            SizedBox(height: 24),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                icon: Icon(Icons.open_in_new),
                label: Text('Открыть на сайте'),
                onPressed: () async {
                  if (tender.url != null)
                  {
                    final result = await launchUrl(Uri.parse(tender.url!), mode: LaunchMode.externalApplication,);
                    print ('Launch result: $result');
                  }
                  else 
                  {
                    print ('URL is null!');
                  }
                }
              ),
            ),
          ],
        ),
      ),
    );
  }
}

Widget _buildStatCard(String label, String value)
{
  return Card(
    child: Padding(
      padding: EdgeInsets.all(12),
      child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label,
        style: TextStyle(fontSize: 12, color: Colors.grey)),
        SizedBox(height: 8),
        Text(value,
        style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
      ],
    ),
    ),
  );
}

Widget _buildAiScore(TenderScore score)
{
  return Card(
    child: Padding(
      padding: EdgeInsets.all(12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            'AI-оценка', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
          ),
          SizedBox(height: 12),
          _scoreRow('Выгодность', score.profitability ?? 'Без оценки'),
          SizedBox(height: 4),
          _scoreRow('Шанс победы', score.winChance ?? 'Без оценки'),
          SizedBox(height: 4),
          _scoreRow('Конкуренция', score.competition ?? 'Без оценки'),
          SizedBox(height: 10),
          Text(score.reasoning ?? 'Без оценки',
          style: TextStyle(fontSize:14, fontWeight: FontWeight.normal)),
        ],
      ),
    ),
  );
}

Widget _scoreRow(String label, String value)
{
  return Row(
      children: [
        Text(label,
        style: TextStyle(fontSize: 12, color: Colors.grey)),
        SizedBox(width: 4),
        Text(value,
        style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
        ),
      ],
    );
}

Widget _buildDetailRow(String label, String? value)
{
  return Card(
    child: Padding(padding: 
    EdgeInsets.all(12),
    child: Row(
      children: [
        Text(label,
        style: TextStyle(fontSize: 12, color: Colors.grey)),
        SizedBox(width: 8),
        Expanded(child:
        Text(value ?? 'Отсутствует', 
        style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
        ),
      ],
    ),
    ),
  );
}

// Title | Budget | Deadline | CustomerName | Stage | LawType | RegionCode | URL | TenderType | PublishedAt | UpdatedAt | TenderScore 