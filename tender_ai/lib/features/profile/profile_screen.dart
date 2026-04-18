import 'package:flutter/material.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/features/profile/profile_card.dart';
import 'package:tender_ai/main.dart';

class ProfileScreen extends StatefulWidget
{
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() =>
  _ProfileScreenState();
}
  class _ProfileScreenState extends State<ProfileScreen>
  {
    final rawQueryController = TextEditingController();
    final SearchService searchService = SearchService();
    List<SearchProfile> profiles = [];
    @override
    void initState()
    {
      super.initState();
      _loadProfiles();
    }

    Future<void> _loadProfiles() async
    {
      final result = await searchService.getProfiles();
      setState((){
      profiles = result;
    });
    }
  @override
  Widget build(BuildContext context)
  {
    return Scaffold(
      appBar: AppBar(
        title: Text('Настройка профилей'),
        actions: [
          IconButton(
            icon: Icon(Icons.add),
            onPressed: () {showModalBottomSheet(
              context: context,
              builder: (context) => Padding(
                padding: EdgeInsets.all(16),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    TextField(controller: rawQueryController),
                    ElevatedButton(
                      onPressed: () async 
                       {
                          final add = await searchService.createProfile(rawQueryController.text);
                          if(add == true)
                         {
                            Navigator.pop(context);
                            _loadProfiles();
                         }
                       },
                       child: Text('Создать'),
                    ),
                  ],
                ),
              ),
            );
            }
          ),
        ],
      ),
      body: ListView.builder(
        itemCount: profiles.length,
        itemBuilder:(context, index) 
        {
          return ProfileCard(
              searchProfile: profiles[index],
              searchService: searchService,
              onTap: () {
                selectedProfileIdNotifier.value = profiles[index].id;
                tabIndexNotifier.value = 0;
              },
            );
        }
      ),
          );
        }
  }