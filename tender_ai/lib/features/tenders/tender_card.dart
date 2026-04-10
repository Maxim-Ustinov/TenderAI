import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';

class TenderCard extends StatelessWidget {
  final Tender tender;
  const TenderCard({super.key, required this.tender});

  Color _getColor(String? profitability)
  {
    switch (profitability)
    {
      case 'high' : return Colors.green;
      case 'medium' : return Colors.orange;
      default: return Colors.red
;    }
  }
  
  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(padding: EdgeInsets.all(16),
      child: Column(
        children: [
          Row(
          children: [
            Container(
              padding: EdgeInsets.symmetric(horizontal: 8, vertical: 4),
              decoration: BoxDecoration(
                color: _getColor(tender.tenderscore?.profitability),
                borderRadius: BorderRadius.circular(12),
              ),
              child: Text(
                "${tender.tenderscore?.profitability}",
                style: TextStyle(color: Colors.white, fontSize: 12),
              ),
            ),
            ],
            ),
            Text(
              "${tender.title}",
              style: TextStyle(color: Colors.white, fontSize:10),
            ),
            Text(
              "${tender.budget}",
              style: TextStyle(color: Colors.white, fontSize: 10),
            ),
            Row(
              children: [
                Text(
                  "${tender.regionCode ?? '—'} • ${tender.lawType ?? '—'} • ${tender.stage ?? '—'}",
                  style: TextStyle(fontSize: 12, color: Colors.grey),
                ),
              ],
            ),
            Text(
              "${tender.customerName}",
              style: TextStyle(fontSize:12, color: Colors.white),
            ),
            Text(
              "${tender.deadLine}",
              style: TextStyle(fontSize:12, color: Colors.white),
            ),
          ],
        ),
      ),
    );
  }
}
