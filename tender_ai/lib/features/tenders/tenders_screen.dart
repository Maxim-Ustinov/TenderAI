import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';

class TendersScreen extends StatefulWidget {
  const TendersScreen({super.key});
  @override
  State<TendersScreen> createState() =>
  _TendersListScreen();
}

class _TendersListScreen extends State<TendersScreen>
{
  final TenderService tenderService = TenderService();
  List<Tender> tenders = [];
  @override
  void initState() 
  {
    super.initState();
    _loadTenders();
  }

  Future<void> _loadTenders() async 
  {
    final result = await tenderService.getTenders();
    setState(() {
      tenders = result;
    });
  }
  @override
  Widget build(BuildContext context)
  {
    return Scaffold(
      body: ListView.builder(
        itemCount: tenders.length,
        itemBuilder: (context, index) {
          return TenderCard(tender: tenders[index]);
        })
    );
  }
}
