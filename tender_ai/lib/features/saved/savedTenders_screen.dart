import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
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
    if (!mounted) return;
    setState(() {
      tenders = result;
      isLoading = false;
    });
  }

  Future<void> _remove(Tender tender) async {
    await savedService.delete(tender.id);
    if (!mounted) return;
    setState(() {
      tenders.removeWhere((t) => t.id == tender.id);
    });
  }

  String _plural(int n, String one, String few, String many) {
    final mod10 = n % 10;
    final mod100 = n % 100;
    if (mod10 == 1 && mod100 != 11) return one;
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return few;
    return many;
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Scaffold(
      backgroundColor: p.bg,
      appBar: AppBar(
        backgroundColor: p.bg,
        elevation: 0,
        scrolledUnderElevation: 0,
        leading: IconButton(
          icon: Icon(Icons.arrow_back_rounded, color: p.ink),
          onPressed: () => Navigator.pop(context),
        ),
        title: Text(
          'Сохранённые',
          style: TextStyle(
            fontFamily: 'Manrope',
            color: p.ink,
            fontSize: 18,
            fontWeight: FontWeight.w800,
            letterSpacing: -0.2,
          ),
        ),
      ),
      body: Column(
        children: [
          if (!isLoading && tenders.isNotEmpty)
            Padding(
              padding: const EdgeInsets.fromLTRB(18, 0, 18, 12),
              child: Row(
                children: [
                  Container(
                    width: 28,
                    height: 28,
                    decoration: BoxDecoration(
                      color: p.gold.withValues(alpha: 0.12),
                      borderRadius: BorderRadius.circular(8),
                      border: Border.all(color: p.gold.withValues(alpha: 0.25)),
                    ),
                    child: Icon(
                      Icons.bookmark_rounded,
                      size: 14,
                      color: p.gold,
                    ),
                  ),
                  const SizedBox(width: 10),
                  Text(
                    '${tenders.length} ${_plural(tenders.length, "тендер", "тендера", "тендеров")} в избранном',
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
          Expanded(
            child: isLoading
                ? Center(
                    child: CircularProgressIndicator(color: p.accent),
                  )
                : tenders.isEmpty
                    ? _EmptySaved(onBack: () => Navigator.pop(context))
                    : RefreshIndicator(
                        color: p.accent,
                        backgroundColor: p.surface,
                        onRefresh: _load,
                        child: ListView.separated(
                          physics: const AlwaysScrollableScrollPhysics(),
                          padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                          itemCount: tenders.length,
                          separatorBuilder: (_, _) =>
                              const SizedBox(height: 10),
                          itemBuilder: (context, index) {
                            final tender = tenders[index];
                            return Dismissible(
                              key: ValueKey(tender.id),
                              direction: DismissDirection.endToStart,
                              background: Container(
                                margin: const EdgeInsets.symmetric(vertical: 1),
                                decoration: BoxDecoration(
                                  color: p.red.withValues(alpha: 0.16),
                                  borderRadius: BorderRadius.circular(18),
                                  border: Border.all(
                                    color: p.red.withValues(alpha: 0.32),
                                  ),
                                ),
                                alignment: Alignment.centerRight,
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 22,
                                ),
                                child: Row(
                                  mainAxisAlignment: MainAxisAlignment.end,
                                  children: [
                                    Text(
                                      'Удалить',
                                      style: TextStyle(
                                        fontFamily: 'Manrope',
                                        color: p.red,
                                        fontSize: 13,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    Icon(
                                      Icons.bookmark_remove_rounded,
                                      color: p.red,
                                      size: 22,
                                    ),
                                  ],
                                ),
                              ),
                              onDismissed: (_) {
                                _remove(tender);
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(
                                    behavior: SnackBarBehavior.floating,
                                    backgroundColor: p.surface2,
                                    margin: const EdgeInsets.all(16),
                                    shape: RoundedRectangleBorder(
                                      borderRadius: BorderRadius.circular(12),
                                    ),
                                    content: Row(
                                      children: [
                                        Icon(
                                          Icons.bookmark_remove_rounded,
                                          color: p.red,
                                          size: 20,
                                        ),
                                        const SizedBox(width: 10),
                                        Text(
                                          'Удалено из избранного',
                                          style: TextStyle(
                                            color: p.ink,
                                            fontFamily: 'Manrope',
                                          ),
                                        ),
                                      ],
                                    ),
                                    duration: const Duration(seconds: 2),
                                  ),
                                );
                              },
                              child: TenderCard(
                                tender: tender,
                                onTap: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        TenderScreen(tender: tender),
                                  ),
                                ),
                              ),
                            );
                          },
                        ),
                      ),
          ),
        ],
      ),
    );
  }
}

class _EmptySaved extends StatelessWidget {
  const _EmptySaved({required this.onBack});
  final VoidCallback onBack;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.symmetric(horizontal: 30, vertical: 60),
      children: [
        Center(
          child: Container(
            width: 120,
            height: 120,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              gradient: RadialGradient(
                colors: [
                  p.gold.withValues(alpha: 0.16),
                  p.gold.withValues(alpha: 0.0),
                ],
              ),
            ),
            child: Icon(
              Icons.bookmark_outline_rounded,
              size: 56,
              color: p.gold,
            ),
          ),
        ),
        const SizedBox(height: 20),
        Center(
          child: Text(
            'Нет сохранённых тендеров',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 18,
              fontWeight: FontWeight.w800,
              color: p.ink,
            ),
          ),
        ),
        const SizedBox(height: 8),
        Center(
          child: Text(
            'Свайпните карточку тендера вправо в ленте, чтобы добавить её сюда. Все важные закупки будут под рукой.',
            textAlign: TextAlign.center,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 13,
              fontWeight: FontWeight.w500,
              color: p.inkDim,
              height: 1.5,
            ),
          ),
        ),
        const SizedBox(height: 22),
        Center(
          child: ElevatedButton.icon(
            onPressed: onBack,
            icon: const Icon(Icons.arrow_back_rounded, size: 16),
            label: const Text('К ленте тендеров'),
            style: ElevatedButton.styleFrom(
              backgroundColor: p.accent,
              foregroundColor: Colors.white,
              padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(12),
              ),
              textStyle: const TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),
        ),
      ],
    );
  }
}
