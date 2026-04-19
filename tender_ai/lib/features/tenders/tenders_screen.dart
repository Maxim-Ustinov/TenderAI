import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/models/parsedSearchParams.dart';
import 'package:tender_ai/features/tenders/tender_screen.dart';
import 'dart:convert';

import 'package:tender_ai/main.dart';

class TendersScreen extends StatefulWidget {
  const TendersScreen({super.key});
  @override
  State<TendersScreen> createState() =>
  _TendersScreenState();
}

class _TendersScreenState extends State<TendersScreen>
{
  List<SearchProfile> profiles = [];
  SearchProfile? selectedProfile;
  final TenderService tenderService = TenderService();
  final SearchService searchService = SearchService();
  List<Tender> tenders = [];
  final keywordsController = TextEditingController();
  final priceFromController = TextEditingController();
  final priceToController = TextEditingController();
  String? selectedLawType;
  @override
  void initState() 
  {
    super.initState();
    _loadProfiles();
    selectedProfileIdNotifier.addListener(_onProfileChanged);
  }

  @override
  void dispose()
  {
    selectedProfileIdNotifier.removeListener(_onProfileChanged);
    super.dispose();
  }

  void _onProfileChanged()
  {
    final id = selectedProfileIdNotifier.value;
    if (id == null || profiles.isEmpty) return;
    final profile = profiles.firstWhere(
      (p) => p.id == id,
      orElse: () => profiles.first,
    );
    setState((){
      selectedProfile = profile;
    });
    _loadTenders();
  }

  Future<void> _loadTenders() async 
  {
    final result = await tenderService.getTenders(profileId: selectedProfile?.id);
    setState(() {
      tenders = result;
    });
  }

  Future<void> _loadProfiles() async
  {
    final result = await searchService.getProfiles();
    setState(()
    {
      profiles = result;
      final forceId = selectedProfileIdNotifier.value;
      if(forceId != null) 
      {
        selectedProfile = profiles.firstWhere(
          (p) => p.id == forceId,
          orElse: () => profiles.first,
        );
      }
      else if (profiles.isNotEmpty) 
      {
        selectedProfile = profiles.first;
      }
    });
    _loadTenders();
  }

  void _openFilters()
  {
      if (selectedProfile?.parsedParams != null)
    {
      final params = ParsedSearchParams.fromJson(
        jsonDecode(selectedProfile!.parsedParams!),
      );
      keywordsController.text = params.keywords?.join(', ') ?? '';
      priceFromController.text = params.priceFrom?.toString() ?? '';
      priceToController.text = params.priceTo?.toString() ?? '';
      selectedLawType = params.lawType?.isNotEmpty == true 
      ? params.lawType!.first 
      : null;
    } 
    else 
    {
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
            TextField(controller: keywordsController, decoration: InputDecoration(hintText: 'Ключевые слова')),
            SizedBox(height: 8),
            Text('Цена', style: TextStyle(fontWeight: FontWeight.bold)),
            Row(
            children: [
              Expanded(child:
              TextField(controller: priceFromController, 
              keyboardType: TextInputType.number,
              decoration: InputDecoration(labelText: 'От'),),
              ),
              SizedBox(width: 8),
              Expanded(child:
              TextField(controller: priceToController,
              keyboardType: TextInputType.number,
              decoration: InputDecoration(labelText: 'До'),),
              ),
            ]),
            Row(
              children: [
                ChoiceChip(
                  label: Text('223-ФЗ'),
                  selected: selectedLawType == '223-ФЗ',
                  onSelected: (_) {
                    setModalState((){
                      selectedLawType = '223-ФЗ';
                    });
                  },
                ),
                ChoiceChip(
                  label: Text('44-ФЗ'),
                  selected: selectedLawType == '44-ФЗ',
                  onSelected: (_) {
                    setModalState((){
                      selectedLawType = '44-ФЗ';
                    });
                  },
                ),
            ]),
          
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
  Future<void> _saveFilters() async
  {
    final params = ParsedSearchParams(
      keywords: keywordsController.text.isEmpty ? [] : 
      keywordsController.text.split(',').map((s) => s.trim()).toList(),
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
    final result = await searchService.updateProfile(selectedProfile!.id!, body);
    print('Result: $result');
    await _loadTenders();
  }

  @override
  Widget build(BuildContext context)
  {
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
          icon: Icon(Icons.filter_list),
          onPressed: () {
            _openFilters();
          },
          ),
          ],
      ),
      body: ListView.builder(
        itemCount: tenders.length,
        itemBuilder: (context, index) {
          return TenderCard(tender: tenders[index],
          onTap: () => Navigator.push(
            context,
            MaterialPageRoute(
              builder: (_) => TenderScreen(tender: tenders[index]),
            ),
          ));
        }),
    );
  }
}
