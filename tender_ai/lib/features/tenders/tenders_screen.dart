import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';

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
  Widget build(BuildContext context)
  {
    return Scaffold(

    );
  }
}
