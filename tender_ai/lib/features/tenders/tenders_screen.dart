import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/services/tender_service.dart';
import 'package:tender_ai/features/tenders/tender_card.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';

class TendersScreen extends StatefulWidget {
  const TendersScreen({super.key});
  @override
  State<TendersScreen> createState() =>
  _TendersListScreen();
}

class _TendersListScreen extends State<TendersScreen>
{
  List<SearchProfile> profiles = [];
  SearchProfile? selectedProfile;
  final TenderService tenderService = TenderService();
  final SearchService searchService = SearchService();
  List<Tender> tenders = [];
  @override
  void initState() 
  {
    super.initState();
    _loadProfiles();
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
      if (profiles.isNotEmpty) 
      {
        selectedProfile = profiles.first;
      }
    });
    _loadTenders();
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
      ),
      body: ListView.builder(
        itemCount: tenders.length,
        itemBuilder: (context, index) {
          return TenderCard(tender: tenders[index]);
        })
    );
  }
}
