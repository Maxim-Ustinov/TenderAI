import 'package:flutter/material.dart';
import 'package:tender_ai/core/constants/region_map.dart';
import 'package:tender_ai/core/theme/app_palette.dart';

/// Поисковый селектор регионов. Открывается из окна фильтров.
/// Возвращает новый набор кодов регионов (через кнопку «Применить»),
/// либо null если закрыли свайпом — тогда вызывающая сторона оставляет
/// прежний набор.
Future<Set<String>?> showRegionPicker(
  BuildContext context,
  Set<String> selected,
) {
  return showModalBottomSheet<Set<String>>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    barrierColor: Colors.black.withValues(alpha: 0.6),
    builder: (_) => _RegionPickerSheet(initial: selected),
  );
}

class _RegionPickerSheet extends StatefulWidget {
  final Set<String> initial;
  const _RegionPickerSheet({required this.initial});

  @override
  State<_RegionPickerSheet> createState() => _RegionPickerSheetState();
}

class _RegionPickerSheetState extends State<_RegionPickerSheet> {
  // Копия — редактируем локально, наружу отдаём только по «Применить».
  late final Set<String> _selected = {...widget.initial};
  final _searchController = TextEditingController();
  String _query = '';

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  List<MapEntry<String, String>> _visibleRegions() {
    final all = RegionMap.allSorted();
    final q = _query.trim().toLowerCase();
    if (q.isEmpty) return all;
    return all.where((e) => e.value.toLowerCase().contains(q)).toList();
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final media = MediaQuery.of(context);
    final keyboard = media.viewInsets.bottom;

    // Высота адаптивная: 82% экрана, но не больше свободного места над
    // клавиатурой — чтобы кнопка «Применить» не пряталась под клавиатуру.
    final maxHeight = media.size.height - keyboard - media.padding.top - 24;
    final wanted = media.size.height * 0.82;
    final height = wanted < maxHeight ? wanted : maxHeight;

    final regions = _visibleRegions();

    return Padding(
      padding: EdgeInsets.only(bottom: keyboard),
      child: Container(
        height: height,
        decoration: BoxDecoration(
          color: p.bg,
          borderRadius: const BorderRadius.vertical(top: Radius.circular(24)),
        ),
        child: Column(
          children: [
            const SizedBox(height: 10),
            Container(
              width: 38,
              height: 4,
              decoration: BoxDecoration(
                color: p.border,
                borderRadius: BorderRadius.circular(3),
              ),
            ),
            const SizedBox(height: 14),
            // ── Заголовок
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 18),
              child: Row(
                children: [
                  Text(
                    'Регионы',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 18,
                      fontWeight: FontWeight.w800,
                      letterSpacing: -0.3,
                      color: p.ink,
                    ),
                  ),
                  const Spacer(),
                  if (_selected.isNotEmpty)
                    GestureDetector(
                      onTap: () => setState(_selected.clear),
                      child: Text(
                        'Сбросить',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 13,
                          fontWeight: FontWeight.w700,
                          color: p.accent2,
                        ),
                      ),
                    ),
                ],
              ),
            ),
            const SizedBox(height: 12),
            // ── Поиск
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 18),
              child: Container(
                decoration: BoxDecoration(
                  color: p.surface2,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: p.border),
                ),
                child: TextField(
                  controller: _searchController,
                  onChanged: (v) => setState(() => _query = v),
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 14,
                    fontWeight: FontWeight.w500,
                    color: p.ink,
                  ),
                  cursorColor: p.accent,
                  decoration: InputDecoration(
                    isCollapsed: true,
                    contentPadding:
                        const EdgeInsets.symmetric(horizontal: 12, vertical: 13),
                    border: InputBorder.none,
                    prefixIcon: Icon(Icons.search, size: 18, color: p.inkMute),
                    prefixIconConstraints: const BoxConstraints(minWidth: 38),
                    hintText: 'Поиск региона...',
                    hintStyle: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 14,
                      fontWeight: FontWeight.w500,
                      color: p.inkMute,
                    ),
                    suffixIcon: _query.isEmpty
                        ? null
                        : GestureDetector(
                            onTap: () {
                              _searchController.clear();
                              setState(() => _query = '');
                            },
                            child: Icon(Icons.close,
                                size: 16, color: p.inkMute),
                          ),
                  ),
                ),
              ),
            ),
            const SizedBox(height: 6),
            // ── Список
            Expanded(
              child: regions.isEmpty
                  ? Center(
                      child: Text(
                        'Регион не найден',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 13,
                          fontWeight: FontWeight.w500,
                          color: p.inkMute,
                        ),
                      ),
                    )
                  : ListView.builder(
                      padding: const EdgeInsets.symmetric(vertical: 4),
                      itemCount: regions.length,
                      itemBuilder: (_, i) {
                        final e = regions[i];
                        final on = _selected.contains(e.key);
                        return _RegionRow(
                          name: e.value,
                          selected: on,
                          onTap: () => setState(() {
                            if (on) {
                              _selected.remove(e.key);
                            } else {
                              _selected.add(e.key);
                            }
                          }),
                        );
                      },
                    ),
            ),
            // ── Применить
            Container(
              decoration: BoxDecoration(
                color: p.bg,
                border: Border(top: BorderSide(color: p.borderSoft)),
              ),
              child: SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(18, 10, 18, 10),
                  child: SizedBox(
                    width: double.infinity,
                    child: ElevatedButton(
                      onPressed: () => Navigator.pop(context, _selected),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: p.accent,
                        foregroundColor: Colors.white,
                        elevation: 0,
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(14),
                        ),
                      ),
                      child: Text(
                        _selected.isEmpty
                            ? 'Готово'
                            : 'Применить · ${_selected.length}',
                        style: const TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 14,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _RegionRow extends StatelessWidget {
  const _RegionRow({
    required this.name,
    required this.selected,
    required this.onTap,
  });

  final String name;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return InkWell(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 13),
        child: Row(
          children: [
            Expanded(
              child: Text(
                name,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: selected ? FontWeight.w700 : FontWeight.w500,
                  color: selected ? p.ink : p.inkDim,
                ),
              ),
            ),
            const SizedBox(width: 12),
            Container(
              width: 22,
              height: 22,
              decoration: BoxDecoration(
                color: selected ? p.accent : Colors.transparent,
                borderRadius: BorderRadius.circular(7),
                border: Border.all(
                  color: selected ? p.accent : p.border,
                  width: 1.5,
                ),
              ),
              child: selected
                  ? const Icon(Icons.check, size: 14, color: Colors.white)
                  : null,
            ),
          ],
        ),
      ),
    );
  }
}
