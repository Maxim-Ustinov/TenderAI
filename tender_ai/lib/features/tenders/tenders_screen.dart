import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/models/parsedSearchParams.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';
import 'package:tender_ai/core/services/saved_service.dart';
import 'package:tender_ai/features/saved/savedTenders_screen.dart';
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
  String? selectedLawType;
  @override
  void initState() {
    super.initState();
    _loadProfiles();
    selectedProfileIdNotifier.addListener(_onProfileChanged);
    _scrollController.addListener(_onScroll);
    feedReloadNotifier.addListener(_loadTenders);  
  }

  @override
  void dispose() {
    selectedProfileIdNotifier.removeListener(_onProfileChanged);
    feedReloadNotifier.removeListener(_loadTenders);
    _scrollController.removeListener(_onScroll);
    _scrollController.dispose();
    super.dispose();
  }

  void _onScroll() {
    if (_scrollController.position.pixels >=
        _scrollController.position.maxScrollExtent - 200) {
      _loadMore();
    }
  }

  void _onProfileChanged() {
    final id = selectedProfileIdNotifier.value;
    if (id == null || profiles.isEmpty) return;
    final profile = profiles.firstWhere(
      (p) => p.id == id,
      orElse: () => profiles.first,
    );
    setState(() {
      selectedProfile = profile;
    });
    _loadTenders();
  }

  Future<void> _loadTenders() async {
  print('[_loadTenders] selectedProfile=${selectedProfile?.id} ${selectedProfile?.name}');
  if (selectedProfile == null) {
    print('[_loadTenders] no profile, abort');
    return;
  }
  try {
    final result = await tenderService.getTenders(
      profileId: selectedProfile!.id!,
      page: 1,
      pageSize: 20,
    );
    print('[_loadTenders] received items=${result.items.length} total=${result.total}');
    setState(() {
      tenders = result.items;
      currentPage = 1;
      totalCount = result.total;
    });
    print('[_loadTenders] state updated, tenders.length=${tenders.length}');
  } catch (e, st) {
    print('[_loadTenders] ERROR: $e');
    print(st);
  }
}


  Future<void> _saveTender(Tender tender) async {
    await savedService.save(tender.id);
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: const Text('Сохранено'),
        duration: const Duration(seconds: 2),
        action: SnackBarAction(
          label: 'Отмена',
          onPressed: () async {
            await savedService.delete(tender.id);
          },
        ),
      ),
    );
  }

  Future<void> _loadMore() async {
    if (isLoadingMore) return;
    if (tenders.length >= totalCount) return;
    if (selectedProfile == null) return;

    setState(() {
      isLoadingMore = true;
    });

    final nextPage = currentPage + 1;
    final result = await tenderService.getTenders(
      profileId: selectedProfile!.id!,
      page: nextPage,
      pageSize: 20,
    );

    setState(() {
      tenders.addAll(result.items);
      currentPage = nextPage;
      totalCount = result.total;
      isLoadingMore = false;
    });
  }

  Future<void> _loadProfiles() async {
    try {
    final result = await searchService.getProfiles();
    setState(() {
      profiles = result;
      final forceId = selectedProfileIdNotifier.value;
      if (forceId != null) {
        selectedProfile = profiles.firstWhere(
          (p) => p.id == forceId,
          orElse: () => profiles.first,
        );
      } else if (profiles.isNotEmpty) {
        selectedProfile = profiles.first;
      }
    });
    _loadTenders();
    }
    catch (e)
    {
      if(!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
         SnackBar(content: Text('Не удалось загрузить профили: $e')),
      );
    }
  }

  void _openFilters() {
    if (selectedProfile?.parsedParams != null) {
      final params = ParsedSearchParams.fromJson(
        jsonDecode(selectedProfile!.parsedParams!),
      );
      keywordsController.text = params.keywords?.join(', ') ?? '';
      priceFromController.text = params.priceFrom?.toString() ?? '';
      priceToController.text = params.priceTo?.toString() ?? '';
      selectedLawType = params.lawType?.isNotEmpty == true
          ? params.lawType!.first
          : null;
    } else {
      keywordsController.clear();
      priceFromController.clear();
      priceToController.clear();
      selectedLawType = null;
    }
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      builder: (context) => StatefulBuilder(
        builder: (context, setModalState) => Padding(
          padding: EdgeInsets.all(16),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: keywordsController,
                decoration: InputDecoration(hintText: 'Ключевые слова'),
              ),
              SizedBox(height: 8),
              Text('Цена', style: TextStyle(fontWeight: FontWeight.bold)),
              Row(
                children: [
                  Expanded(
                    child: TextField(
                      controller: priceFromController,
                      keyboardType: TextInputType.number,
                      decoration: InputDecoration(labelText: 'От'),
                    ),
                  ),
                  SizedBox(width: 8),
                  Expanded(
                    child: TextField(
                      controller: priceToController,
                      keyboardType: TextInputType.number,
                      decoration: InputDecoration(labelText: 'До'),
                    ),
                  ),
                ],
              ),
              Row(
                children: [
                  ChoiceChip(
                    label: Text('223-ФЗ'),
                    selected: selectedLawType == '223-ФЗ',
                    onSelected: (_) {
                      setModalState(() {
                        selectedLawType = '223-ФЗ';
                      });
                    },
                  ),
                  ChoiceChip(
                    label: Text('44-ФЗ'),
                    selected: selectedLawType == '44-ФЗ',
                    onSelected: (_) {
                      setModalState(() {
                        selectedLawType = '44-ФЗ';
                      });
                    },
                  ),
                ],
              ),

              SizedBox(height: 16),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                children: [
                  TextButton(
                    onPressed: () => Navigator.pop(context),
                    child: Text('Отмена'),
                  ),
                  ElevatedButton(
                    onPressed: () async {
                      await _saveFilters();
                      if (!context.mounted) return;
                      Navigator.pop(context);
                    },
                    child: Text('Сохранить'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _saveFilters() async {
    final params = ParsedSearchParams(
      keywords: keywordsController.text.isEmpty
          ? []
          : keywordsController.text.split(',').map((s) => s.trim()).toList(),
      regionCodes: [],
      stage: [],
      lawType: selectedLawType != null ? [selectedLawType!] : [],
      minProfitability: null,
      priceFrom: double.tryParse(priceFromController.text),
      priceTo: double.tryParse(priceToController.text),
    );

    final body = {
      "name": selectedProfile!.name,
      "parsedParams": jsonEncode(params.toJson()),
      "notificationsEnabled": false,
    };
    print('Sending body: $body');
    final result = await searchService.updateProfile(
      selectedProfile!.id!,
      body,
    );
    print('Result: $result');
    await _loadTenders();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: GestureDetector(
          onTap: () {
            showModalBottomSheet(
              context: context,
              builder: (context) => Padding(
                padding: EdgeInsets.all(16),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    ListView.builder(
                      shrinkWrap: true,
                      itemCount: profiles.length,
                      itemBuilder: (context, index) {
                        return ListTile(
                          title: Text(profiles[index].name ?? 'Все тендеры'),
                          onTap: () {
                            setState(() {
                              selectedProfile = profiles[index];
                            });
                            Navigator.pop(context);
                            _loadTenders();
                          },
                        );
                      },
                    ),
                  ],
                ),
              ),
            );
          },
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text('${selectedProfile?.name}'),
              Icon(Icons.arrow_drop_down),
            ],
          ),
        ),
        actions: [
          IconButton(
            icon: const Icon(Icons.bookmark_outline),
            onPressed: () => Navigator.push(
              context,
              MaterialPageRoute(builder: (_) => const SavedTendersScreen()),
            ),
          ),
          IconButton(
            icon: Icon(Icons.filter_list),
            onPressed: () {
              _openFilters();
            },
          ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () => _loadTenders(),
        child: ListView.builder(
        controller: _scrollController,
        physics: const AlwaysScrollableScrollPhysics(),
        itemCount: tenders.length + (isLoadingMore ? 1 : 0),
        itemBuilder: (context, index) {
          if (index >= tenders.length) {
            return const Padding(
              padding: EdgeInsets.all(16),
              child: Center(child: CircularProgressIndicator()),
            );
          }
          final tender = tenders[index];
          return Dismissible(
            key: ValueKey(tender.id),
            direction: DismissDirection.startToEnd,
            background: Container(
              color: Colors.green,
              alignment: Alignment.centerLeft,
              padding: const EdgeInsets.symmetric(horizontal: 24),
              child: const Icon(Icons.bookmark_add, color: Colors.white),
            ),
            confirmDismiss: (_) async {
              await _saveTender(tender);
              return false;
            },
            child: TenderCard(
              tender: tender,
              onTap: () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => TenderScreen(tender: tender)),
              ),
            ),
          );
        },
      ),
      ),
    );
  }
}
