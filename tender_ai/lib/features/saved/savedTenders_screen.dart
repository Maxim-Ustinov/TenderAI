import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';

class SavedTendersScreen extends StatefulWidget {
  const SavedTendersScreen({super.key});

  @override
  State<SavedTendersScreen> createState() => _SavedTendersScreenState();
}

class _SavedTendersScreenState extends State<SavedTendersScreen> {
  final SavedService savedService = SavedService();
  List<Tender> tenders = [];
  bool isLoading = true;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final result = await savedService.getSaved();
    setState(() {
      tenders = result;
      isLoading = false;
    });
  }

  Future<void> _remove(Tender tender) async {
    await savedService.delete(tender.id);
    setState(() {
      tenders.removeWhere((t) => t.id == tender.id);
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Сохранённые')),
      body: isLoading
          ? const Center(child: CircularProgressIndicator())
          : tenders.isEmpty
              ? const Center(
                  child: Text(
                    'Нет сохранённых тендеров',
                    style: TextStyle(color: Colors.grey),
                  ),
                )
              : ListView.builder(
                  itemCount: tenders.length,
                  itemBuilder: (context, index) {
                    final tender = tenders[index];
                    return Dismissible(
                      key: ValueKey(tender.id),
                      direction: DismissDirection.endToStart,
                      background: Container(
                        color: Colors.red,
                        alignment: Alignment.centerRight,
                        padding: const EdgeInsets.symmetric(horizontal: 24),
                        child: const Icon(Icons.delete, color: Colors.white),
                      ),
                      onDismissed: (_) => _remove(tender),
                      child: TenderCard(
                        tender: tender,
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => TenderScreen(tender: tender),
                          ),
                        ),
                      ),
                    );
                  },
                ),
    );
  }
}
