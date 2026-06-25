import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/models/parsedSearchParams.dart';
import 'package:tender_ai/core/models/tender_feed_sort.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/features/saved/savedTenders_screen.dart';
import 'package:tender_ai/features/chat/chat_screen.dart';
import 'package:tender_ai/core/storage/chat_cache.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/core/constants/region_map.dart';
import 'package:tender_ai/features/tenders/region_picker.dart';
import 'dart:convert';

import 'package:tender_ai/main.dart';

class TendersScreen extends StatefulWidget {
  const TendersScreen({super.key});
  @override
  State<TendersScreen> createState() => _TendersScreenState();
}

class _TendersScreenState extends State<TendersScreen> {
  int currentPage = 1;
  int totalCount = 0;
  bool isLoadingMore = false;
  bool isInitialLoading = true;
  String? lastError;
  DateTime? lastUpdated;
  int _loadSeq = 0;
  int _profileMutationSeq = 0;

  // Stale-while-revalidate: показываем последние данные мгновенно, бэк догоняет
  // фоном (тонкая полоска _isRevalidating вместо fullscreen-спиннера). Кеш — на
  // сессию, в памяти; ключ profileId|sort|parsedParams.
  final Map<String, _FeedSnapshot> _feedCache = {};
  bool _isRevalidating = false;

  String _cacheKey(String profileId, TenderFeedSort sort, String? params) =>
      '$profileId|${sort.name}|${params ?? ''}';

  // Мгновенно поднимает на экран кеш текущих профиля+сортировки, если он есть.
  bool _hydrateFromCache() {
    final id = selectedProfile?.id;
    if (id == null) return false;
    final cached =
        _feedCache[_cacheKey(id, _sort, selectedProfile?.parsedParams)];
    if (cached == null) return false;
    tenders = List.of(cached.items);
    totalCount = cached.total;
    currentPage = cached.page;
    isInitialLoading = false;
    lastError = null;
    return true;
  }

  // Фильтры профиля изменились — все его закешированные выборки устарели.
  void _invalidateProfileCache(String profileId) {
    _feedCache.removeWhere((key, _) => key.startsWith('$profileId|'));
  }

  final ScrollController _scrollController = ScrollController();
  List<SearchProfile> profiles = [];
  SearchProfile? selectedProfile;
  final TenderService tenderService = TenderService();
  final SavedService savedService = SavedService();
  final SearchService searchService = SearchService();
  List<Tender> tenders = [];
  final keywordsController = TextEditingController();
  final priceFromController = TextEditingController();
  final priceToController = TextEditingController();
  Set<String> _selectedLawTypes = {};
  Set<String> _selectedStages = {};
  Set<String> _selectedRegions = {};
  Set<String> _selectedScoreReadiness = {};
  int? _minProfitability;
  int? _maxCompetition;
  TenderFeedSort _sort = TenderFeedSort.newest;
  bool _showScrollTop = false;

  static const _stageOptions = ['ПодачаЗаявок', 'РаботаКомиссии', 'Завершён'];
  static const _scoreReadinessLabels = {
    'none': 'Без оценки',
    'preliminary': 'Предварительная',
    'complete': 'Полная',
  };
  static const _sortOptions = [
    _SortOption(TenderFeedSort.newest, 'Новые', Icons.schedule_rounded),
    _SortOption(TenderFeedSort.priceAsc, 'По цене ↑', Icons.payments_outlined),
    _SortOption(TenderFeedSort.priceDesc, 'По цене ↓', Icons.payments_rounded),
    _SortOption(TenderFeedSort.deadlineAsc, 'Дедлайн ↑', Icons.timer_outlined),
    _SortOption(TenderFeedSort.deadlineDesc, 'Дедлайн ↓', Icons.timer_rounded),
    _SortOption(
      TenderFeedSort.profitabilityDesc,
      'Профит',
      Icons.trending_up_rounded,
    ),
    _SortOption(
      TenderFeedSort.competitionAsc,
      'Конкуренция',
      Icons.people_alt_outlined,
    ),
  ];

  @override
  void initState() {
    super.initState();
    _loadProfiles();
    selectedProfileIdNotifier.addListener(_onProfileChanged);
    _scrollController.addListener(_onScroll);
    feedReloadNotifier.addListener(_loadProfiles);
    profileFiltersNotifier.addListener(_onProfileFiltersUpdated);
    personalScoresNotifier.addListener(_onScoresChanged);
  }

  @override
  void dispose() {
    selectedProfileIdNotifier.removeListener(_onProfileChanged);
    feedReloadNotifier.removeListener(_loadProfiles);
    profileFiltersNotifier.removeListener(_onProfileFiltersUpdated);
    personalScoresNotifier.removeListener(_onScoresChanged);
    _scrollController.removeListener(_onScroll);
    _scrollController.dispose();
    keywordsController.dispose();
    priceFromController.dispose();
    priceToController.dispose();
    super.dispose();
  }

  void _onScoresChanged() {
    if (mounted) setState(() {});
  }

  void _onProfileFiltersUpdated() {
    final update = profileFiltersNotifier.value;
    if (update == null) return;

    final idx = profiles.indexWhere((p) => p.id == update.profileId);
    if (idx == -1) {
      _loadProfiles();
      return;
    }

    profiles[idx].parsedParams = update.parsedParams;
    selectedProfile = profiles[idx];
    final nextSort = _sortFromParsedParams(update.parsedParams);
    // Фильтры профиля сменились извне (чат) — кеш его выборок невалиден;
    // текущий список остаётся видимым до прихода свежих данных.
    _invalidateProfileCache(update.profileId);
    if (mounted) {
      setState(() {
        if (nextSort != null) _sort = nextSort;
      });
    }
    _loadTenders();
  }

  void _onScroll() {
    if (!_scrollController.hasClients) return;
    final shouldShowScrollTop = _scrollController.position.pixels > 700;
    if (shouldShowScrollTop != _showScrollTop && mounted) {
      setState(() => _showScrollTop = shouldShowScrollTop);
    }

    if (_scrollController.position.pixels >=
        _scrollController.position.maxScrollExtent - 200) {
      _loadMore();
    }
  }

  void _onProfileChanged() async {
    final id = selectedProfileIdNotifier.value;
    if (id == null) return;
    personalScoresNotifier.value = {};
    final hasId = profiles.any((p) => p.id == id);
    if (!hasId) {
      await _loadProfiles();
      return;
    }
    final profile = profiles.firstWhere((p) => p.id == id);
    setState(() {
      selectedProfile = profile;
      // Недавно открывали этот профиль — мгновенно показываем его кеш; иначе
      // лоадер в области списка (но не залипший список чужого профиля).
      if (!_hydrateFromCache()) {
        tenders = [];
        totalCount = 0;
        isInitialLoading = true;
      }
      _showScrollTop = false;
    });
    if (_scrollController.hasClients) _scrollController.jumpTo(0);
    _loadTenders();
  }

  Future<void> _loadTenders() async {
    if (selectedProfile == null) return;
    final seq = ++_loadSeq;
    // Ключ фиксируем на момент старта запроса: поздний ответ после смены
    // профиля/сортировки должен лечь в СВОЙ кеш, а не в чужой.
    final cacheKey = _cacheKey(
      selectedProfile!.id!,
      _sort,
      selectedProfile!.parsedParams,
    );
    setState(() => _isRevalidating = true);
    try {
      final result = await tenderService.getTenders(
        profileId: selectedProfile!.id!,
        page: 1,
        pageSize: 20,
        sort: _sort,
      );
      if (!mounted) return;
      _feedCache[cacheKey] = _FeedSnapshot(
        items: List.of(result.items),
        total: result.total,
        page: 1,
      );
      // Юзер уже переключился: кеш пополнили, экран не трогаем.
      if (seq != _loadSeq) return;
      setState(() {
        tenders = result.items;
        currentPage = 1;
        totalCount = result.total;
        isInitialLoading = false;
        _isRevalidating = false;
        lastUpdated = DateTime.now();
        lastError = null;
      });
    } catch (e, st) {
      // ignore: avoid_print
      print('[tenders_screen] _loadTenders failed: $e\n$st');
      if (!mounted || seq != _loadSeq) return;
      setState(() {
        isInitialLoading = false;
        _isRevalidating = false;
        // Список на экране — не сносим его DEBUG-экраном, сообщаем снэком.
        if (tenders.isEmpty) lastError = 'TENDERS: $e';
      });
      if (tenders.isNotEmpty) {
        ScaffoldMessenger.of(context).showAppSnackBar(
          const SnackBar(
            content: Text('Не удалось обновить ленту'),
            duration: Duration(seconds: 2),
          ),
        );
      }
    }
  }

  Future<void> _saveTender(Tender tender) async {
    // Optimistic: POST уходит сразу, снэк — не дожидаясь ответа; при отказе
    // заменяем снэк ошибкой. «Отмена» дожидается save, чтобы delete не обогнал.
    // showAppSnackBar чистит очередь, чтобы быстрые сохранения не копили снэки.
    final saveFuture = savedService.save(tender.id);
    ScaffoldMessenger.of(context).showAppSnackBar(
      SnackBar(
        behavior: SnackBarBehavior.floating,
        backgroundColor: context.pal.surface2,
        margin: const EdgeInsets.all(16),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        content: Row(
          children: [
            Icon(
              Icons.bookmark_added_rounded,
              color: context.pal.gold,
              size: 20,
            ),
            const SizedBox(width: 10),
            Flexible(
              child: Text(
                'Сохранено в избранное',
                overflow: TextOverflow.ellipsis,
                style: TextStyle(color: context.pal.ink, fontFamily: 'Manrope'),
              ),
            ),
          ],
        ),
        duration: const Duration(seconds: 2),
        action: SnackBarAction(
          label: 'Отмена',
          textColor: context.pal.accent2,
          onPressed: () async {
            if (await saveFuture) savedService.delete(tender.id);
          },
        ),
      ),
    );

    final ok = await saveFuture;
    if (!mounted || ok) return;
    ScaffoldMessenger.of(context).showAppSnackBar(
      const SnackBar(
        content: Text('Не удалось сохранить тендер'),
        duration: Duration(seconds: 2),
      ),
    );
  }

  Future<void> _loadMore() async {
    if (isLoadingMore) return;
    if (tenders.length >= totalCount) return;
    if (selectedProfile == null) return;

    // Снимок seq: любой _loadTenders (смена профиля/сортировки/refresh) его
    // инкрементит — поздняя страница чужой выборки не доклеится к новой ленте.
    final seq = _loadSeq;
    final cacheKey = _cacheKey(
      selectedProfile!.id!,
      _sort,
      selectedProfile!.parsedParams,
    );
    setState(() => isLoadingMore = true);

    final nextPage = currentPage + 1;
    try {
      final result = await tenderService.getTenders(
        profileId: selectedProfile!.id!,
        page: nextPage,
        pageSize: 20,
        sort: _sort,
      );
      if (!mounted) return;
      if (seq != _loadSeq) {
        setState(() => isLoadingMore = false);
        return;
      }
      // Пустая страница, хотя totalCount обещает ещё: тянуть нечего — фиксируем
      // конец (length == total), иначе скролл в самый низ будет бесконечно дёргать
      // _loadMore. totalCount перезапишется при следующем _loadTenders.
      if (result.items.isEmpty) {
        setState(() {
          totalCount = tenders.length;
          isLoadingMore = false;
        });
        return;
      }
      setState(() {
        tenders.addAll(result.items);
        currentPage = nextPage;
        totalCount = result.total;
        isLoadingMore = false;
      });
      _feedCache[cacheKey] = _FeedSnapshot(
        items: List.of(tenders),
        total: totalCount,
        page: currentPage,
      );
    } catch (e) {
      // ignore: avoid_print
      print('[tenders_screen] _loadMore failed: $e');
      if (!mounted) return;
      setState(() => isLoadingMore = false);
      ScaffoldMessenger.of(context).showAppSnackBar(
        const SnackBar(
          content: Text('Не удалось загрузить ещё тендеры'),
          duration: Duration(seconds: 2),
        ),
      );
    }
  }

  Future<void> _loadProfiles() async {
    try {
      final result = await searchService.getProfiles();
      if (!mounted) return;
      setState(() {
        profiles = result;
        if (profiles.isEmpty) {
          selectedProfile = null;
        } else {
          final preferredId =
              selectedProfileIdNotifier.value ?? selectedProfile?.id;
          if (preferredId != null) {
            selectedProfile = profiles.firstWhere(
              (p) => p.id == preferredId,
              orElse: () => profiles.first,
            );
          } else {
            selectedProfile = profiles.first;
          }
        }
      });
      final chatProfileId = selectedProfile?.id;
      if (chatProfileId != null) ChatCache.instance.prewarm(chatProfileId);
      _loadTenders();
    } catch (e, st) {
      // ignore: avoid_print
      print('[tenders_screen] _loadProfiles failed: $e\n$st');
      if (!mounted) return;
      setState(() {
        isInitialLoading = false;
        lastError = 'PROFILES: $e';
      });
    }
  }

  TenderFeedSort? _sortFromParsedParams(String? raw) {
    if (raw == null || raw.isEmpty) return null;
    try {
      final params = ParsedSearchParams.fromJson(jsonDecode(raw));
      return _sortFromApiValue(params.sort);
    } catch (_) {
      return null;
    }
  }

  TenderFeedSort? _sortFromApiValue(String? value) {
    if (value == null || value.trim().isEmpty) return null;
    final normalized = value.trim().toLowerCase();
    for (final sort in TenderFeedSort.values) {
      if (sort.apiValue.toLowerCase() == normalized ||
          sort.name.toLowerCase() == normalized) {
        return sort;
      }
    }
    return null;
  }

  // ─── Active filter chips parsed from selected profile ──────────────────
  List<_ActiveFilter> _activeFilters() {
    final p = selectedProfile;
    if (p?.parsedParams == null) return [];
    try {
      final params = ParsedSearchParams.fromJson(jsonDecode(p!.parsedParams!));
      final out = <_ActiveFilter>[];
      if (params.keywords != null) {
        for (final k in params.keywords!) {
          out.add(_ActiveFilter('kw', k, displayValue: k));
        }
      }
      if (params.priceFrom != null) {
        out.add(
          _ActiveFilter(
            'pf',
            '',
            displayValue: 'от ${_compactPrice(params.priceFrom!)}',
          ),
        );
      }
      if (params.priceTo != null) {
        out.add(
          _ActiveFilter(
            'pt',
            '',
            displayValue: 'до ${_compactPrice(params.priceTo!)}',
          ),
        );
      }
      if (params.lawType != null) {
        for (final l in params.lawType!) {
          out.add(_ActiveFilter('law', l, displayValue: l));
        }
      }
      if (params.regionCodes != null) {
        for (final r in params.regionCodes!) {
          final name = RegionMap.nameOf(r) ?? r;
          out.add(_ActiveFilter('region', r, displayValue: name));
        }
      }
      if (params.stage != null) {
        for (final s in params.stage!) {
          out.add(_ActiveFilter('stage', s, displayValue: s));
        }
      }
      if (params.scoreReadiness != null) {
        for (final s in params.scoreReadiness!) {
          out.add(
            _ActiveFilter(
              'scoreReady',
              s,
              displayValue: _scoreReadinessLabels[s] ?? s,
            ),
          );
        }
      }
      if (params.minProfitability != null) {
        out.add(
          _ActiveFilter(
            'minProf',
            '',
            displayValue: 'профит ≥ ${params.minProfitability}',
          ),
        );
      }
      if (params.maxCompetition != null) {
        out.add(
          _ActiveFilter(
            'maxComp',
            '',
            displayValue: 'конкуренция ≤ ${params.maxCompetition}',
          ),
        );
      }
      return out;
    } catch (_) {
      return [];
    }
  }

  String _compactPrice(double v) {
    if (v >= 1e6) {
      return '${(v / 1e6).toStringAsFixed(v % 1e6 == 0 ? 0 : 1)}М ₽';
    }
    if (v >= 1e3) return '${(v / 1e3).toStringAsFixed(0)}К ₽';
    return '${v.toStringAsFixed(0)} ₽';
  }

  String _ago(DateTime? t) {
    if (t == null) return 'обновлено только что';
    final m = DateTime.now().difference(t).inMinutes;
    if (m < 1) return 'обновлено только что';
    if (m < 60) return 'обновлено $m мин назад';
    return 'обновлено ${(m / 60).floor()} ч назад';
  }

  // ─── Profile picker bottom sheet ───────────────────────────────────────
  void _openProfilePicker() {
    final pal = context.pal;
    showModalBottomSheet(
      context: context,
      backgroundColor: pal.surface,
      barrierColor: Colors.black.withValues(alpha: 0.6),
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => Padding(
        padding: const EdgeInsets.fromLTRB(18, 12, 18, 30),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              width: 38,
              height: 4,
              decoration: BoxDecoration(
                color: ctx.pal.border,
                borderRadius: BorderRadius.circular(3),
              ),
            ),
            const SizedBox(height: 16),
            Align(
              alignment: Alignment.centerLeft,
              child: Text(
                'Выберите профиль',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 16,
                  fontWeight: FontWeight.w800,
                  color: ctx.pal.ink,
                ),
              ),
            ),
            const SizedBox(height: 14),
            Flexible(
              child: ListView.separated(
                shrinkWrap: true,
                itemCount: profiles.length,
                separatorBuilder: (_, _) => const SizedBox(height: 4),
                itemBuilder: (_, i) {
                  final p = profiles[i];
                  final selected = p.id == selectedProfile?.id;
                  return _ProfileItem(
                    name: p.name ?? 'Без названия',
                    selected: selected,
                    onTap: () {
                      Navigator.pop(ctx);
                      selectedProfileIdNotifier.value = p.id;
                    },
                  );
                },
              ),
            ),
          ],
        ),
      ),
    );
  }

  // ─── Filters bottom sheet ──────────────────────────────────────────────
  void _openFilters() {
    _selectedLawTypes = {};
    _selectedStages = {};
    _selectedRegions = {};
    _selectedScoreReadiness = {};
    _minProfitability = null;
    _maxCompetition = null;
    if (selectedProfile?.parsedParams != null) {
      try {
        final params = ParsedSearchParams.fromJson(
          jsonDecode(selectedProfile!.parsedParams!),
        );
        keywordsController.text = params.keywords?.join(', ') ?? '';
        priceFromController.text = params.priceFrom?.toString() ?? '';
        priceToController.text = params.priceTo?.toString() ?? '';
        _selectedLawTypes = (params.lawType ?? []).toSet();
        _selectedStages = (params.stage ?? []).toSet();
        _selectedRegions = (params.regionCodes ?? []).toSet();
        _selectedScoreReadiness = (params.scoreReadiness ?? []).toSet();
        _minProfitability = params.minProfitability;
        _maxCompetition = params.maxCompetition;
      } catch (_) {
        keywordsController.clear();
        priceFromController.clear();
        priceToController.clear();
      }
    } else {
      keywordsController.clear();
      priceFromController.clear();
      priceToController.clear();
    }

    final pal = context.pal;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: pal.surface,
      barrierColor: Colors.black.withValues(alpha: 0.6),
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => Padding(
        padding: EdgeInsets.only(
          left: 18,
          right: 18,
          top: 12,
          bottom: MediaQuery.of(ctx).viewInsets.bottom + 24,
        ),
        child: StatefulBuilder(
          builder: (ctx, setModalState) => SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Center(
                  child: Container(
                    width: 38,
                    height: 4,
                    decoration: BoxDecoration(
                      color: ctx.pal.border,
                      borderRadius: BorderRadius.circular(3),
                    ),
                  ),
                ),
                const SizedBox(height: 16),
                Row(
                  children: [
                    Text(
                      'Фильтры',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 16,
                        fontWeight: FontWeight.w800,
                        color: ctx.pal.ink,
                      ),
                    ),
                    const Spacer(),
                    TextButton(
                      onPressed: () {
                        setModalState(() {
                          keywordsController.clear();
                          priceFromController.clear();
                          priceToController.clear();
                          _selectedLawTypes = {};
                          _selectedStages = {};
                          _selectedRegions = {};
                          _selectedScoreReadiness = {};
                          _minProfitability = null;
                          _maxCompetition = null;
                        });
                      },
                      style: TextButton.styleFrom(
                        padding: const EdgeInsets.symmetric(horizontal: 8),
                        minimumSize: const Size(0, 0),
                      ),
                      child: Text(
                        'Сбросить',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 13,
                          fontWeight: FontWeight.w600,
                          color: ctx.pal.inkDim,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 16),
                const _FieldLabel('Ключевые слова'),
                _DarkField(
                  controller: keywordsController,
                  hint: 'сервер, хранение, оборудование',
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Закон'),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: ['44-ФЗ', '223-ФЗ']
                      .map(
                        (law) => _ToggleChip(
                          label: law,
                          selected: _selectedLawTypes.contains(law),
                          onTap: () => setModalState(() {
                            if (_selectedLawTypes.contains(law)) {
                              _selectedLawTypes.remove(law);
                            } else {
                              _selectedLawTypes.add(law);
                            }
                          }),
                        ),
                      )
                      .toList(),
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Этап'),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: _stageOptions
                      .map(
                        (s) => _ToggleChip(
                          label: s,
                          selected: _selectedStages.contains(s),
                          onTap: () => setModalState(() {
                            if (_selectedStages.contains(s)) {
                              _selectedStages.remove(s);
                            } else {
                              _selectedStages.add(s);
                            }
                          }),
                        ),
                      )
                      .toList(),
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Оценка'),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: _scoreReadinessLabels.entries
                      .map(
                        (entry) => _ToggleChip(
                          label: entry.value,
                          selected: _selectedScoreReadiness.contains(entry.key),
                          onTap: () => setModalState(() {
                            if (_selectedScoreReadiness.contains(entry.key)) {
                              _selectedScoreReadiness.remove(entry.key);
                            } else {
                              _selectedScoreReadiness.add(entry.key);
                            }
                          }),
                        ),
                      )
                      .toList(),
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Популярные регионы'),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: RegionMap.popularCodes
                      .map(
                        (code) => _ToggleChip(
                          label: RegionMap.nameOf(code) ?? code,
                          selected: _selectedRegions.contains(code),
                          onTap: () => setModalState(() {
                            if (_selectedRegions.contains(code)) {
                              _selectedRegions.remove(code);
                            } else {
                              _selectedRegions.add(code);
                            }
                          }),
                        ),
                      )
                      .toList(),
                ),
                const SizedBox(height: 10),
                InkWell(
                  borderRadius: BorderRadius.circular(12),
                  onTap: () async {
                    final result = await showRegionPicker(
                      ctx,
                      _selectedRegions,
                    );
                    if (result != null) {
                      setModalState(() => _selectedRegions = result);
                    }
                  },
                  child: Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 12,
                      vertical: 11,
                    ),
                    decoration: BoxDecoration(
                      color: ctx.pal.surface2,
                      borderRadius: BorderRadius.circular(12),
                      border: Border.all(color: ctx.pal.border),
                    ),
                    child: Row(
                      children: [
                        Icon(Icons.public, size: 16, color: ctx.pal.accent2),
                        const SizedBox(width: 8),
                        Text(
                          'Все регионы · поиск',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontSize: 13,
                            fontWeight: FontWeight.w600,
                            color: ctx.pal.ink,
                          ),
                        ),
                        const Spacer(),
                        Icon(
                          Icons.chevron_right,
                          size: 18,
                          color: ctx.pal.inkMute,
                        ),
                      ],
                    ),
                  ),
                ),
                if (_selectedRegions.any(
                  (c) => !RegionMap.popularCodes.contains(c),
                )) ...[
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 6,
                    runSpacing: 6,
                    children: _selectedRegions
                        .where((c) => !RegionMap.popularCodes.contains(c))
                        .map(
                          (code) => InputChip(
                            label: Text(
                              RegionMap.nameOf(code) ?? code,
                              style: TextStyle(
                                fontFamily: 'Manrope',
                                fontSize: 11,
                                fontWeight: FontWeight.w600,
                                color: ctx.pal.accent2,
                              ),
                            ),
                            backgroundColor: ctx.pal.accent.withValues(
                              alpha: 0.10,
                            ),
                            side: BorderSide(
                              color: ctx.pal.accent.withValues(alpha: 0.25),
                            ),
                            deleteIcon: Icon(
                              Icons.close,
                              size: 14,
                              color: ctx.pal.accent2,
                            ),
                            onDeleted: () => setModalState(
                              () => _selectedRegions.remove(code),
                            ),
                          ),
                        )
                        .toList(),
                  ),
                ],
                const SizedBox(height: 14),
                const _FieldLabel('Цена контракта, ₽'),
                Row(
                  children: [
                    Expanded(
                      child: _DarkField(
                        controller: priceFromController,
                        hint: 'От',
                        keyboardType: TextInputType.number,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _DarkField(
                        controller: priceToController,
                        hint: 'До',
                        keyboardType: TextInputType.number,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 14),
                _FieldLabel(
                  _minProfitability == null
                      ? 'Минимальный профит (выкл)'
                      : 'Минимальный профит ≥ $_minProfitability',
                ),
                _ScoreSlider(
                  value: _minProfitability,
                  accent: ctx.pal.green,
                  onChanged: (v) => setModalState(() => _minProfitability = v),
                ),
                const SizedBox(height: 14),
                _FieldLabel(
                  _maxCompetition == null
                      ? 'Макс. конкуренция (выкл)'
                      : 'Макс. конкуренция ≤ $_maxCompetition',
                ),
                _ScoreSlider(
                  value: _maxCompetition,
                  accent: ctx.pal.accent2,
                  onChanged: (v) => setModalState(() => _maxCompetition = v),
                ),
                const SizedBox(height: 22),
                Row(
                  children: [
                    Expanded(
                      child: TextButton(
                        onPressed: () => Navigator.pop(ctx),
                        style: TextButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 16),
                          backgroundColor: ctx.pal.surface2,
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(14),
                            side: BorderSide(color: ctx.pal.border),
                          ),
                        ),
                        child: Text(
                          'Отмена',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            color: ctx.pal.ink,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      flex: 2,
                      child: ElevatedButton(
                        onPressed: () {
                          // Шит закрывается сразу: _saveFilters оптимистичен,
                          // ждать PUT+GET с открытым шитом не нужно.
                          Navigator.pop(ctx);
                          _saveFilters();
                        },
                        style: ElevatedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 16),
                          backgroundColor: ctx.pal.accent,
                          foregroundColor: Colors.white,
                          elevation: 0,
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(14),
                          ),
                        ),
                        child: const Text(
                          'Применить',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Future<void> _saveFilters() async {
    if (selectedProfile == null) return;
    final keywords = keywordsController.text.trim().isEmpty
        ? <String>[]
        : keywordsController.text
              .split(',')
              .map((s) => s.trim())
              .where((s) => s.isNotEmpty)
              .toList();
    final params = ParsedSearchParams(
      keywords: keywords,
      regionCodes: _selectedRegions.toList(),
      stage: _selectedStages.toList(),
      lawType: _selectedLawTypes.toList(),
      scoreReadiness: _selectedScoreReadiness.toList(),
      minProfitability: _minProfitability,
      maxCompetition: _maxCompetition,
      priceFrom: double.tryParse(priceFromController.text),
      priceTo: double.tryParse(priceToController.text),
      sort: _sort.apiValue,
    );
    await _persistParams(params);
  }

  void _removeFilter(_ActiveFilter f) {
    if (selectedProfile?.parsedParams == null) return;
    try {
      final params = ParsedSearchParams.fromJson(
        jsonDecode(selectedProfile!.parsedParams!),
      );
      switch (f.type) {
        case 'kw':
          params.keywords?.remove(f.value);
          break;
        case 'pf':
          params.priceFrom = null;
          break;
        case 'pt':
          params.priceTo = null;
          break;
        case 'law':
          params.lawType?.remove(f.value);
          break;
        case 'region':
          params.regionCodes?.remove(f.value);
          break;
        case 'stage':
          params.stage?.remove(f.value);
          break;
        case 'scoreReady':
          params.scoreReadiness?.remove(f.value);
          break;
        case 'minProf':
          params.minProfitability = null;
          break;
        case 'maxComp':
          params.maxCompetition = null;
          break;
      }
      _persistParams(params);
    } catch (_) {}
  }

  Future<void> _resetAllFilters() async {
    if (selectedProfile == null) return;
    final empty = ParsedSearchParams(
      keywords: [],
      regionCodes: [],
      stage: [],
      lawType: [],
      scoreReadiness: [],
      sort: _sort.apiValue,
    );
    await _persistParams(empty);
  }

  Future<void> _persistParams(ParsedSearchParams params) async {
    if (selectedProfile == null) return;
    final profile = selectedProfile!;
    final profileId = profile.id!;
    final prevParams = profile.parsedParams;
    final prevItems = List.of(tenders);
    final prevTotal = totalCount;
    final prevPage = currentPage;
    final mutationSeq = ++_profileMutationSeq;

    // Optimistic: фильтр применяется мгновенно (чипы + локальное превью по уже
    // загруженному), PUT уходит фоном, ревалидация мягко заменит превью правдой.
    final encoded = jsonEncode(params.toJson());
    profile.parsedParams = encoded;
    _invalidateProfileCache(profile.id!);
    // Старый запрос ленты мог стартовать до изменения фильтров. Инвалидируем его,
    // иначе поздний ответ перезатрёт локальное превью новой выборки.
    _loadSeq++;
    setState(() {
      tenders = _localFilterPreview(prevItems, params);
      totalCount = tenders.length;
      currentPage = 1;
      // Пустое превью покажет лоадер, а не ложные «0 результатов».
      _isRevalidating = true;
    });

    final body = {
      'name': profile.name,
      'parsedParams': encoded,
      'notificationsEnabled': profile.notificationsEnabled,
    };
    final result = await searchService.updateProfile(profileId, body);
    if (!mounted) return;
    final isLatestMutation = mutationSeq == _profileMutationSeq;
    final stillSelected = selectedProfile?.id == profileId;
    final updated = result.profile;
    if (updated == null) {
      if (!isLatestMutation) return;
      // Бэк отверг (лимит регионов Free и т.п.) — откатываем ровно то
      // состояние, которое он не принял.
      profile.parsedParams = prevParams;
      if (!stillSelected) return;
      setState(() {
        tenders = prevItems;
        totalCount = prevTotal;
        currentPage = prevPage;
        _isRevalidating = false;
      });
      ScaffoldMessenger.of(context).showAppSnackBar(
        SnackBar(
          content: Text(
            result.error ?? 'Не удалось сохранить фильтры. Попробуйте снова',
          ),
          duration: const Duration(seconds: 2),
        ),
      );
      return;
    }
    if (!isLatestMutation) return;
    final idx = profiles.indexWhere((p) => p.id == profileId);
    if (idx != -1) {
      profiles[idx] = updated;
    }
    if (!stillSelected) return;
    if (idx != -1) selectedProfile = profiles[idx];
    setState(() {});
    await _loadTenders();
  }

  _SortOption get _currentSortOption {
    return _sortOptions.firstWhere(
      (option) => option.sort == _sort,
      orElse: () => _sortOptions.first,
    );
  }

  void _openSortPicker() {
    final pal = context.pal;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: pal.surface,
      barrierColor: Colors.black.withValues(alpha: 0.6),
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => SafeArea(
        top: false,
        child: SizedBox(
          height: MediaQuery.of(ctx).size.height * 0.66,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(18, 12, 18, 18),
            child: Column(
              children: [
                Container(
                  width: 38,
                  height: 4,
                  decoration: BoxDecoration(
                    color: ctx.pal.border,
                    borderRadius: BorderRadius.circular(3),
                  ),
                ),
                const SizedBox(height: 16),
                Align(
                  alignment: Alignment.centerLeft,
                  child: Text(
                    'Сортировка',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 16,
                      fontWeight: FontWeight.w800,
                      color: ctx.pal.ink,
                    ),
                  ),
                ),
                const SizedBox(height: 14),
                Expanded(
                  child: ListView.separated(
                    itemCount: _sortOptions.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 6),
                    itemBuilder: (_, i) {
                      final option = _sortOptions[i];
                      return _SortItem(
                        option: option,
                        selected: option.sort == _sort,
                        onTap: () {
                          Navigator.pop(ctx);
                          _changeSort(option.sort);
                        },
                      );
                    },
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Future<void> _changeSort(TenderFeedSort sort) async {
    if (_sort == sort || selectedProfile == null) return;
    setState(() {
      _sort = sort;
      isLoadingMore = false;
      lastError = null;
      _showScrollTop = false;
      // Мгновенная реакция: кеш этой сортировки, либо локально пересортированная
      // текущая выборка. Серверная правда мягко заменит превью при ревалидации.
      if (!_hydrateFromCache()) {
        if (tenders.isEmpty) {
          isInitialLoading = true;
        } else {
          tenders = _localSortPreview(tenders, sort);
          currentPage = 1;
        }
      }
    });
    if (_scrollController.hasClients) {
      _scrollController.jumpTo(0);
    }
    await _loadTenders();
  }

  // Локальный предпросмотр сортировки уже загруженных карточек (<100ms-реакция).
  // Приближение серверного ApplySort: nulls — вниз, у Профит/Конкуренция реальный
  // score (preliminary/done) выше остальных. Точный порядок придёт с ревалидацией.
  List<Tender> _localSortPreview(List<Tender> items, TenderFeedSort sort) {
    final list = List.of(items);
    int nullsLast(Comparable? a, Comparable? b, {bool desc = false}) {
      if (a == null && b == null) return 0;
      if (a == null) return 1;
      if (b == null) return -1;
      final c = a.compareTo(b);
      return desc ? -c : c;
    }

    switch (sort) {
      case TenderFeedSort.newest:
        list.sort(
          (x, y) => nullsLast(x.publishedAt, y.publishedAt, desc: true),
        );
      case TenderFeedSort.priceAsc:
        list.sort(
          (x, y) => nullsLast(
            x.contractPrice?.startPrice,
            y.contractPrice?.startPrice,
          ),
        );
      case TenderFeedSort.priceDesc:
        list.sort(
          (x, y) => nullsLast(
            x.contractPrice?.startPrice,
            y.contractPrice?.startPrice,
            desc: true,
          ),
        );
      case TenderFeedSort.deadlineAsc:
        list.sort(
          (x, y) => nullsLast(
            x.tenderProcedure?.applicationDeadline,
            y.tenderProcedure?.applicationDeadline,
          ),
        );
      case TenderFeedSort.deadlineDesc:
        list.sort(
          (x, y) => nullsLast(
            x.tenderProcedure?.applicationDeadline,
            y.tenderProcedure?.applicationDeadline,
            desc: true,
          ),
        );
      case TenderFeedSort.profitabilityDesc:
        list.sort((x, y) {
          final xReal = x.tenderScore?.hasAnalysis == true;
          final yReal = y.tenderScore?.hasAnalysis == true;
          if (xReal != yReal) return xReal ? -1 : 1;
          if (!xReal) return 0;
          return nullsLast(
            x.tenderScore!.profitability,
            y.tenderScore!.profitability,
            desc: true,
          );
        });
      case TenderFeedSort.competitionAsc:
        list.sort((x, y) {
          final xReal = x.tenderScore?.hasAnalysis == true;
          final yReal = y.tenderScore?.hasAnalysis == true;
          if (xReal != yReal) return xReal ? -1 : 1;
          if (!xReal) return 0;
          return nullsLast(
            x.tenderScore!.competition,
            y.tenderScore!.competition,
          );
        });
    }
    return list;
  }

  // Локальное превью фильтров по уже загруженным карточкам. Принцип мягкости:
  // null в поле карточку НЕ выбрасывает — лучше ложное совпадение на секунду,
  // чем ложная пустота; серверный ответ всё выправит.
  List<Tender> _localFilterPreview(List<Tender> items, ParsedSearchParams f) {
    bool matches(Tender t) {
      final kws = f.keywords ?? const <String>[];
      if (kws.isNotEmpty) {
        final hay = _keywordHaystack(t).toLowerCase();
        if (!kws.any((k) => hay.contains(k.toLowerCase()))) return false;
      }
      final laws = f.lawType ?? const <String>[];
      if (laws.isNotEmpty && t.lawType != null && !laws.contains(t.lawType)) {
        return false;
      }
      final stages = f.stage ?? const <String>[];
      if (stages.isNotEmpty && t.stage != null && !stages.contains(t.stage)) {
        return false;
      }
      final readiness = f.scoreReadiness ?? const <String>[];
      if (readiness.isNotEmpty && !readiness.contains(_scoreReadinessOf(t))) {
        return false;
      }
      final regions = f.regionCodes ?? const <String>[];
      if (regions.isNotEmpty &&
          t.regionCode != null &&
          !regions.contains(t.regionCode)) {
        return false;
      }
      final price = t.contractPrice?.startPrice;
      if (f.priceFrom != null && price != null && price < f.priceFrom!) {
        return false;
      }
      if (f.priceTo != null && price != null && price > f.priceTo!) {
        return false;
      }
      final score = t.tenderScore;
      if (f.minProfitability != null &&
          score?.profitability != null &&
          score!.profitability! < f.minProfitability!) {
        return false;
      }
      if (f.maxCompetition != null &&
          score?.competition != null &&
          score!.competition! > f.maxCompetition!) {
        return false;
      }
      return true;
    }

    return items.where(matches).toList();
  }

  String _keywordHaystack(Tender t) {
    final b = StringBuffer();
    void add(Object? value) {
      if (value == null) return;
      final text = value.toString();
      if (text.isNotEmpty) b.write(' $text');
    }

    add(t.id);
    add(t.externalId);
    add(t.title);
    add(t.tenderType);
    add(t.regionCode);
    add(t.url);
    add(t.sourcePlatform);
    add(t.lawType);
    add(t.stage);
    add(t.planGraphPosition);
    add(t.nationalRegime);
    add(t.bankingSupport);

    final c = t.customer;
    add(c?.organization);
    add(c?.inn);
    add(c?.kpp);
    add(c?.ogrn);
    add(c?.region);
    add(c?.location);
    add(c?.postalAddress);
    add(c?.responsiblePerson);
    add(c?.email);
    add(c?.phoneNumber);
    add(c?.fax);
    add(c?.additionalInformation);

    add(t.contractPrice?.startPrice);
    add(t.contractPrice?.currency);
    add(t.contractPrice?.ikz);
    add(t.tenderProcedure?.resultsLocation);
    add(t.electronicPlatform?.name);
    add(t.electronicPlatform?.url);
    add(t.contractExecution?.description);
    add(t.contractExecution?.startDescription);
    add(t.contractConditions?.deliveryPlace);
    add(t.bidAssurance?.order);
    add(t.bidAssurance?.bankDetails);
    add(t.executionAssurance?.order);
    add(t.executionAssurance?.bankDetails);
    add(t.qualityWarranty?.period);
    add(t.qualityWarranty?.serviceInfo);
    add(t.qualityWarranty?.producerRequirements);
    add(t.participantRequirements?.additionalInfo);
    for (final value
        in t.participantRequirements?.privileges ?? const <String>[]) {
      add(value);
    }
    for (final value
        in t.participantRequirements?.requirements ?? const <String>[]) {
      add(value);
    }

    for (final lot in t.lots) {
      add(lot.lotExternalId);
      add(lot.title);
      add(lot.startPrice);
      add(lot.currency);
      add(lot.okpdCode);
      add(lot.okpdDescription);
      add(lot.okvedCode);
      add(lot.okvedDescription);
      add(lot.unit);
      add(lot.quantity);
      add(lot.pricePerUnit);
      add(lot.detailedDescription);
    }
    for (final document in t.documents) {
      add(document.fileName);
      add(document.originalUrl);
      add(document.contentType);
      add(document.section);
      add(document.description);
    }

    return b.toString();
  }

  String _scoreReadinessOf(Tender t) {
    final score = t.tenderScore;
    if (score?.hasOverallScore != true) return 'none';
    return score!.isOverallScoreFinal ? 'complete' : 'preliminary';
  }

  void _scrollToTop() {
    if (!_scrollController.hasClients) return;
    _scrollController.animateTo(
      0,
      duration: const Duration(milliseconds: 350),
      curve: Curves.easeOutCubic,
    );
  }

  // ─── BUILD ─────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final filters = _activeFilters();
    final hasFilters = filters.isNotEmpty;

    return Scaffold(
      backgroundColor: context.pal.bg,
      body: SafeArea(
        bottom: false,
        child: Column(
          children: [
            // ── Header
            Padding(
              padding: const EdgeInsets.fromLTRB(18, 14, 18, 0),
              child: Column(
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'Тендеры',
                              style: TextStyle(
                                fontFamily: 'Manrope',
                                fontSize: 24,
                                fontWeight: FontWeight.w800,
                                letterSpacing: -0.4,
                                color: context.pal.ink,
                                height: 1,
                              ),
                            ),
                            const SizedBox(height: 6),
                            Row(
                              children: [
                                Container(
                                  width: 6,
                                  height: 6,
                                  decoration: BoxDecoration(
                                    color: tenders.isEmpty
                                        ? context.pal.inkMute
                                        : context.pal.green,
                                    shape: BoxShape.circle,
                                    boxShadow: tenders.isEmpty
                                        ? null
                                        : [
                                            BoxShadow(
                                              color: context.pal.green
                                                  .withValues(alpha: 0.6),
                                              blurRadius: 6,
                                            ),
                                          ],
                                  ),
                                ),
                                const SizedBox(width: 6),
                                Flexible(
                                  child: Text(
                                    tenders.isEmpty && !isInitialLoading
                                        ? '0 тендеров'
                                        : '${totalCount > 0 ? totalCount : tenders.length} новых · ${_ago(lastUpdated)}',
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(
                                      fontFamily: 'Manrope',
                                      fontSize: 11,
                                      fontWeight: FontWeight.w500,
                                      color: context.pal.inkDim,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(width: 8),
                      _ProfileChip(
                        name: selectedProfile?.name ?? 'Все',
                        onTap: profiles.isEmpty ? null : _openProfilePicker,
                      ),
                    ],
                  ),
                  const SizedBox(height: 14),
                  // Action row
                  Row(
                    children: [
                      _ActionBtn(
                        icon: Icons.auto_awesome,
                        gold: true,
                        tooltip: 'Умная фильтрация',
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) =>
                                ChatScreen(initialProfile: selectedProfile),
                          ),
                        ),
                      ),
                      const SizedBox(width: 8),
                      _ActionBtn(
                        icon: Icons.bookmark_outline_rounded,
                        tooltip: 'Сохранённые',
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const SavedTendersScreen(),
                          ),
                        ),
                      ),
                      const SizedBox(width: 8),
                      _ActionBtn(
                        icon: Icons.tune_rounded,
                        tooltip: 'Фильтры',
                        showDot: hasFilters,
                        onTap: _openFilters,
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Align(
                          alignment: Alignment.centerLeft,
                          child: _SortPill(
                            option: _currentSortOption,
                            onTap: _openSortPicker,
                          ),
                        ),
                      ),
                      if (hasFilters) const SizedBox(width: 8),
                      if (hasFilters)
                        _ActionBtn(
                          icon: Icons.clear_all_rounded,
                          tooltip: 'Сбросить все фильтры',
                          onTap: _resetAllFilters,
                        ),
                    ],
                  ),
                  if (hasFilters) ...[
                    const SizedBox(height: 8),
                    SizedBox(
                      height: 32,
                      width: double.infinity,
                      child: ListView.separated(
                        scrollDirection: Axis.horizontal,
                        itemCount: filters.length,
                        separatorBuilder: (_, _) => const SizedBox(width: 6),
                        itemBuilder: (_, i) => _FilterChip(
                          label: filters[i].displayValue,
                          onClose: () => _removeFilter(filters[i]),
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
            const SizedBox(height: 12),
            // ── Body
            Expanded(
              child: Stack(
                children: [
                  RefreshIndicator(
                    color: context.pal.accent,
                    backgroundColor: context.pal.surface,
                    onRefresh: _loadTenders,
                    child: isInitialLoading
                        ? Center(
                            child: CircularProgressIndicator(
                              color: context.pal.accent,
                            ),
                          )
                        : lastError != null
                        ? Padding(
                            padding: const EdgeInsets.all(16),
                            child: SingleChildScrollView(
                              child: SelectableText(
                                'DEBUG ERROR:\n$lastError',
                                style: TextStyle(
                                  color: context.pal.red,
                                  fontSize: 12,
                                  fontFamily: 'JetBrains Mono',
                                ),
                              ),
                            ),
                          )
                        : tenders.isEmpty
                        // Пока бэк не подтвердил пустоту — лоадер: локальное
                        // превью фильтра могло отсеять всё по неполным данным.
                        ? (_isRevalidating
                              ? Center(
                                  child: CircularProgressIndicator(
                                    color: context.pal.accent,
                                  ),
                                )
                              : _EmptyState(
                                  onAi: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => ChatScreen(
                                        initialProfile: selectedProfile,
                                      ),
                                    ),
                                  ),
                                ))
                        : ListView.separated(
                            controller: _scrollController,
                            physics: const AlwaysScrollableScrollPhysics(),
                            padding: const EdgeInsets.fromLTRB(14, 0, 14, 86),
                            itemCount: tenders.length + (isLoadingMore ? 1 : 0),
                            separatorBuilder: (_, _) =>
                                const SizedBox(height: 10),
                            itemBuilder: (context, index) {
                              if (index >= tenders.length) {
                                return const _LoaderRow();
                              }
                              final tender = tenders[index];
                              return Dismissible(
                                key: ValueKey(tender.id),
                                direction: DismissDirection.startToEnd,
                                background: Container(
                                  margin: const EdgeInsets.symmetric(
                                    vertical: 1,
                                  ),
                                  decoration: BoxDecoration(
                                    color: context.pal.gold.withValues(
                                      alpha: 0.16,
                                    ),
                                    borderRadius: BorderRadius.circular(18),
                                    border: Border.all(
                                      color: context.pal.gold.withValues(
                                        alpha: 0.32,
                                      ),
                                    ),
                                  ),
                                  alignment: Alignment.centerLeft,
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 22,
                                  ),
                                  child: Row(
                                    children: [
                                      Icon(
                                        Icons.bookmark_added_rounded,
                                        color: context.pal.gold,
                                        size: 22,
                                      ),
                                      const SizedBox(width: 8),
                                      Text(
                                        'В избранное',
                                        style: TextStyle(
                                          fontFamily: 'Manrope',
                                          color: context.pal.gold,
                                          fontSize: 13,
                                          fontWeight: FontWeight.w700,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                                confirmDismiss: (_) async {
                                  await _saveTender(tender);
                                  return false;
                                },
                                child: TenderCard(
                                  tender: tender,
                                  personalScore:
                                      personalScoresNotifier.value[tender.id],
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => TenderScreen(
                                        tender: tender,
                                        personalScore: personalScoresNotifier
                                            .value[tender.id],
                                      ),
                                    ),
                                  ),
                                ),
                              );
                            },
                          ),
                  ),
                  // Фоновая ревалидация: тонкая полоска вместо fullscreen-спиннера,
                  // список остаётся видимым и интерактивным.
                  if (_isRevalidating && !isInitialLoading)
                    Positioned(
                      top: 0,
                      left: 0,
                      right: 0,
                      child: LinearProgressIndicator(
                        minHeight: 2,
                        color: context.pal.accent,
                        backgroundColor: Colors.transparent,
                      ),
                    ),
                  Positioned(
                    right: 18,
                    bottom: 22,
                    child: IgnorePointer(
                      ignoring: !_showScrollTop || tenders.isEmpty,
                      child: AnimatedOpacity(
                        opacity: _showScrollTop && tenders.isNotEmpty ? 1 : 0,
                        duration: const Duration(milliseconds: 160),
                        child: AnimatedScale(
                          scale: _showScrollTop ? 1 : 0.92,
                          duration: const Duration(milliseconds: 160),
                          child: _ScrollTopButton(onTap: _scrollToTop),
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

// ───────────────────────────────────────────────────────────────────────────
// Sub-widgets
// ───────────────────────────────────────────────────────────────────────────

class _ActiveFilter {
  final String type;
  final String value;
  final String displayValue;
  _ActiveFilter(this.type, this.value, {String? displayValue})
    : displayValue = displayValue ?? value;
}

class _SortOption {
  const _SortOption(this.sort, this.label, this.icon);

  final TenderFeedSort sort;
  final String label;
  final IconData icon;
}

// Снимок успешно загруженной ленты для stale-while-revalidate (ключ profileId|sort).
class _FeedSnapshot {
  _FeedSnapshot({required this.items, required this.total, required this.page});

  final List<Tender> items;
  final int total;
  final int page;
}

class _SortPill extends StatelessWidget {
  const _SortPill({required this.option, required this.onTap});

  final _SortOption option;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: 'Сортировка',
      child: Material(
        color: context.pal.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(12),
          side: BorderSide(color: context.pal.border),
        ),
        child: InkWell(
          borderRadius: BorderRadius.circular(12),
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 118, minHeight: 40),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 10),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(
                    Icons.sort_rounded,
                    size: 16,
                    color: context.pal.accent2,
                  ),
                  const SizedBox(width: 6),
                  Flexible(
                    child: Text(
                      option.label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12,
                        fontWeight: FontWeight.w800,
                        color: context.pal.ink,
                      ),
                    ),
                  ),
                  const SizedBox(width: 2),
                  Icon(
                    Icons.keyboard_arrow_down_rounded,
                    size: 16,
                    color: context.pal.inkMute,
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _SortItem extends StatelessWidget {
  const _SortItem({
    required this.option,
    required this.selected,
    required this.onTap,
  });

  final _SortOption option;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: selected
              ? context.pal.accent.withValues(alpha: 0.10)
              : Colors.transparent,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
            color: selected
                ? context.pal.accent.withValues(alpha: 0.25)
                : Colors.transparent,
          ),
        ),
        child: Row(
          children: [
            Icon(
              option.icon,
              size: 18,
              color: selected ? context.pal.accent2 : context.pal.inkDim,
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                option.label,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: FontWeight.w800,
                  color: context.pal.ink,
                ),
              ),
            ),
            if (selected)
              Container(
                width: 22,
                height: 22,
                decoration: BoxDecoration(
                  color: context.pal.accent,
                  shape: BoxShape.circle,
                ),
                child: const Icon(Icons.check, size: 13, color: Colors.white),
              ),
          ],
        ),
      ),
    );
  }
}

class _ScrollTopButton extends StatelessWidget {
  const _ScrollTopButton({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: 'Наверх',
      child: Material(
        color: context.pal.accent,
        shape: const CircleBorder(),
        elevation: 8,
        shadowColor: Colors.black.withValues(alpha: 0.35),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onTap,
          child: const SizedBox(
            width: 48,
            height: 48,
            child: Icon(
              Icons.keyboard_arrow_up_rounded,
              color: Colors.white,
              size: 28,
            ),
          ),
        ),
      ),
    );
  }
}

class _ProfileChip extends StatelessWidget {
  const _ProfileChip({required this.name, required this.onTap});
  final String name;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: context.pal.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(color: context.pal.border),
      ),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(12),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 170),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(8, 7, 10, 7),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Container(
                  width: 18,
                  height: 18,
                  decoration: BoxDecoration(
                    color: context.pal.accent.withValues(alpha: 0.16),
                    borderRadius: BorderRadius.circular(6),
                  ),
                  child: Icon(
                    Icons.gps_fixed_rounded,
                    size: 11,
                    color: context.pal.accent2,
                  ),
                ),
                const SizedBox(width: 6),
                Flexible(
                  child: Text(
                    name,
                    overflow: TextOverflow.ellipsis,
                    maxLines: 1,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: context.pal.ink,
                    ),
                  ),
                ),
                const SizedBox(width: 4),
                Icon(
                  Icons.keyboard_arrow_down_rounded,
                  size: 16,
                  color: context.pal.inkMute,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _ActionBtn extends StatelessWidget {
  const _ActionBtn({
    required this.icon,
    required this.onTap,
    this.tooltip,
    this.gold = false,
    this.showDot = false,
  });
  final IconData icon;
  final String? tooltip;
  final bool gold;
  final bool showDot;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final btn = Material(
      color: gold
          ? context.pal.gold.withValues(alpha: 0.10)
          : context.pal.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(
          color: gold
              ? context.pal.gold.withValues(alpha: 0.25)
              : context.pal.border,
        ),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: SizedBox(
          width: 40,
          height: 40,
          child: Stack(
            alignment: Alignment.center,
            children: [
              Icon(
                icon,
                size: 18,
                color: gold ? context.pal.gold : context.pal.ink,
              ),
              if (showDot)
                Positioned(
                  top: 7,
                  right: 7,
                  child: Container(
                    width: 7,
                    height: 7,
                    decoration: BoxDecoration(
                      color: context.pal.gold,
                      shape: BoxShape.circle,
                      border: Border.all(color: context.pal.bg, width: 2),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
    return tooltip != null ? Tooltip(message: tooltip!, child: btn) : btn;
  }
}

class _FilterChip extends StatelessWidget {
  const _FilterChip({required this.label, required this.onClose});
  final String label;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.fromLTRB(10, 0, 6, 0),
      decoration: BoxDecoration(
        color: context.pal.accent.withValues(alpha: 0.10),
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: context.pal.accent.withValues(alpha: 0.25)),
      ),
      child: Row(
        children: [
          Text(
            label,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 11,
              fontWeight: FontWeight.w700,
              color: context.pal.accent2,
            ),
          ),
          const SizedBox(width: 4),
          InkWell(
            borderRadius: BorderRadius.circular(7),
            onTap: onClose,
            child: Container(
              width: 14,
              height: 14,
              margin: const EdgeInsets.symmetric(vertical: 9),
              decoration: BoxDecoration(
                color: context.pal.accent2.withValues(alpha: 0.18),
                shape: BoxShape.circle,
              ),
              child: Icon(Icons.close, size: 9, color: context.pal.accent2),
            ),
          ),
        ],
      ),
    );
  }
}

class _LoaderRow extends StatelessWidget {
  const _LoaderRow();
  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 16),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          SizedBox(
            width: 14,
            height: 14,
            child: CircularProgressIndicator(
              strokeWidth: 2,
              color: context.pal.accent,
            ),
          ),
          const SizedBox(width: 8),
          Text(
            'Загружаем ещё…',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 12,
              fontWeight: FontWeight.w600,
              color: context.pal.inkDim,
            ),
          ),
        ],
      ),
    );
  }
}

class _EmptyState extends StatelessWidget {
  const _EmptyState({required this.onAi});
  final VoidCallback onAi;

  @override
  Widget build(BuildContext context) {
    return ListView(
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
                  context.pal.accent.withValues(alpha: 0.14),
                  context.pal.accent.withValues(alpha: 0.0),
                ],
              ),
            ),
            child: Icon(
              Icons.search_off_rounded,
              size: 56,
              color: context.pal.accent2,
            ),
          ),
        ),
        const SizedBox(height: 20),
        Center(
          child: Text(
            'Тендеров пока нет',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 18,
              fontWeight: FontWeight.w800,
              color: context.pal.ink,
            ),
          ),
        ),
        const SizedBox(height: 8),
        Center(
          child: Text(
            'Настройте фильтры профиля или попробуйте умную фильтрацию через ИИ — опишите, что вы ищете обычным языком.',
            textAlign: TextAlign.center,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 13,
              fontWeight: FontWeight.w500,
              color: context.pal.inkDim,
              height: 1.5,
            ),
          ),
        ),
        const SizedBox(height: 18),
        Center(
          child: ElevatedButton.icon(
            onPressed: onAi,
            icon: const Icon(Icons.auto_awesome, size: 16),
            label: const Text('Умная фильтрация'),
            style: ElevatedButton.styleFrom(
              backgroundColor: context.pal.accent,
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

class _ProfileItem extends StatelessWidget {
  const _ProfileItem({
    required this.name,
    required this.selected,
    required this.onTap,
  });
  final String name;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: selected
              ? context.pal.accent.withValues(alpha: 0.10)
              : Colors.transparent,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
            color: selected
                ? context.pal.accent.withValues(alpha: 0.25)
                : Colors.transparent,
          ),
        ),
        child: Row(
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: selected
                    ? context.pal.accent.withValues(alpha: 0.16)
                    : context.pal.surface2,
                borderRadius: BorderRadius.circular(10),
                border: Border.all(
                  color: selected
                      ? context.pal.accent.withValues(alpha: 0.30)
                      : context.pal.border,
                ),
              ),
              child: Icon(
                Icons.gps_fixed_rounded,
                size: 16,
                color: selected ? context.pal.accent2 : context.pal.inkDim,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Text(
                name,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 14,
                  fontWeight: FontWeight.w700,
                  color: context.pal.ink,
                ),
              ),
            ),
            if (selected)
              Container(
                width: 22,
                height: 22,
                decoration: BoxDecoration(
                  color: context.pal.accent,
                  shape: BoxShape.circle,
                ),
                child: const Icon(Icons.check, size: 13, color: Colors.white),
              ),
          ],
        ),
      ),
    );
  }
}

class _FieldLabel extends StatelessWidget {
  const _FieldLabel(this.text);
  final String text;
  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 6, left: 2),
      child: Text(
        text.toUpperCase(),
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 10,
          fontWeight: FontWeight.w800,
          letterSpacing: 1.0,
          color: context.pal.inkDim,
        ),
      ),
    );
  }
}

class _DarkField extends StatelessWidget {
  const _DarkField({
    required this.controller,
    required this.hint,
    this.keyboardType,
  });
  final TextEditingController controller;
  final String hint;
  final TextInputType? keyboardType;

  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: controller,
      keyboardType: keyboardType,
      style: TextStyle(
        fontFamily: 'Manrope',
        fontSize: 14,
        color: context.pal.ink,
        fontWeight: FontWeight.w500,
      ),
      cursorColor: context.pal.accent,
      decoration: InputDecoration(
        hintText: hint,
        hintStyle: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 14,
          color: context.pal.inkMute,
          fontWeight: FontWeight.w500,
        ),
        filled: true,
        fillColor: context.pal.surface2,
        contentPadding: const EdgeInsets.symmetric(
          vertical: 14,
          horizontal: 14,
        ),
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: context.pal.border, width: 1.5),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: context.pal.border, width: 1.5),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: context.pal.accent, width: 1.5),
        ),
      ),
    );
  }
}

class _ToggleChip extends StatelessWidget {
  const _ToggleChip({
    required this.label,
    required this.selected,
    required this.onTap,
  });
  final String label;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(10),
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 150),
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
        decoration: BoxDecoration(
          color: selected
              ? context.pal.accent2.withValues(alpha: 0.14)
              : context.pal.surface2,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(
            color: selected
                ? context.pal.accent2.withValues(alpha: 0.35)
                : context.pal.border,
            width: 1.5,
          ),
        ),
        child: Text(
          label,
          style: TextStyle(
            fontFamily: 'Manrope',
            fontSize: 13,
            fontWeight: FontWeight.w700,
            color: selected ? context.pal.accent2 : context.pal.ink,
          ),
        ),
      ),
    );
  }
}

class _ScoreSlider extends StatelessWidget {
  const _ScoreSlider({
    required this.value,
    required this.accent,
    required this.onChanged,
  });
  final int? value;
  final Color accent;
  final ValueChanged<int?> onChanged;

  @override
  Widget build(BuildContext context) {
    final v = (value ?? 0).toDouble();
    return Row(
      children: [
        Expanded(
          child: SliderTheme(
            data: SliderTheme.of(context).copyWith(
              activeTrackColor: accent,
              inactiveTrackColor: context.pal.border,
              thumbColor: accent,
              overlayColor: accent.withValues(alpha: 0.15),
              trackHeight: 4,
              thumbShape: const RoundSliderThumbShape(enabledThumbRadius: 8),
            ),
            child: Slider(
              value: v,
              min: 0,
              max: 100,
              divisions: 20,
              onChanged: (newV) => onChanged(newV.round()),
            ),
          ),
        ),
        if (value != null)
          IconButton(
            icon: Icon(Icons.close, size: 16, color: context.pal.inkMute),
            onPressed: () => onChanged(null),
            tooltip: 'Снять',
          ),
      ],
    );
  }
}
