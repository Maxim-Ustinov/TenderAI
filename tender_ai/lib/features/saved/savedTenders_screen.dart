import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';

class SavedTendersScreen extends StatefulWidget {
  const SavedTendersScreen({super.key, this.savedService});

  final SavedService? savedService;

  @override
  State<SavedTendersScreen> createState() => _SavedTendersScreenState();
}

class _SavedTendersScreenState extends State<SavedTendersScreen> {
  late final SavedService savedService = widget.savedService ?? SavedService();
  final _removing = <String>{};
  List<Tender> tenders = [];
  bool isLoading = true;
  bool _refreshing = false;
  bool _loadFailed = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    if (_refreshing || _removing.isNotEmpty) return;
    _refreshing = true;
    try {
      final result = await savedService.getSaved();
      if (!mounted) return;
      setState(() {
        tenders = result;
        _loadFailed = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() => _loadFailed = true);
      if (tenders.isNotEmpty) _showMessage('Не удалось обновить список');
    } finally {
      _refreshing = false;
      if (mounted) setState(() => isLoading = false);
    }
  }

  Future<bool> _confirmRemove(Tender tender) async {
    if (_refreshing || !_removing.add(tender.id)) return false;
    final deleted = await savedService.delete(tender.id);
    if (!mounted) return false;
    _removing.remove(tender.id);
    if (deleted) {
      setState(() => tenders.removeWhere((item) => item.id == tender.id));
      _showMessage('Удалено из избранного');
    } else {
      _showMessage('Не удалось удалить закупку. Попробуйте снова.');
    }
    return deleted;
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(
      context,
    ).showAppSnackBar(SnackBar(content: Text(message)));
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
                ? Center(child: CircularProgressIndicator(color: p.accent))
                : _loadFailed && tenders.isEmpty
                ? Center(
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Text('Не удалось загрузить сохранённые закупки'),
                        TextButton(
                          onPressed: _load,
                          child: const Text('Повторить'),
                        ),
                      ],
                    ),
                  )
                : tenders.isEmpty
                ? RefreshIndicator(
                    onRefresh: _load,
                    child: _EmptySaved(onBack: () => Navigator.pop(context)),
                  )
                : RefreshIndicator(
                    color: p.accent,
                    backgroundColor: p.surface,
                    onRefresh: _load,
                    child: ListView.separated(
                      physics: const AlwaysScrollableScrollPhysics(),
                      padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                      itemCount: tenders.length,
                      separatorBuilder: (_, _) => const SizedBox(height: 10),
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
                            padding: const EdgeInsets.symmetric(horizontal: 22),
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
                          confirmDismiss: (_) => _confirmRemove(tender),
                          resizeDuration: null,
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
