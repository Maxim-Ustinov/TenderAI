import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:flutter/material.dart';

class ProfileCard extends StatelessWidget
{
  final SearchProfile searchProfile;
  final SearchService searchService;
  final VoidCallback? onTap;
  const ProfileCard ({super.key, required this.searchProfile, required this.searchService, this.onTap,});

  @override
  Widget build(BuildContext context)
  {
    return Card(
      child: Padding(padding: EdgeInsets.all(16),
      child: ListTile(
        title: Text(searchProfile.name ?? 'Профиль поиска'),
        subtitle: Text(searchProfile.createdAt.toString()),
        leading: Icon(Icons.search),
        trailing: IconButton(
          icon: Icon(Icons.delete),
          onPressed: () {showDialog(
            context: context,
            builder: (context) => AlertDialog(
              title: Text('Удаление профиля'),
              content: Text('Вы уверены, что хотите удалить профиль поиска?'),
              actions: [
                TextButton(onPressed: () => Navigator.pop(context), child: Text('Отмена')),
                TextButton(onPressed: () {searchService.deleteProfile(searchProfile.id!);}, child: Text('Удалить'),),
              ],
            ),
        );
        },
          ),
          onTap: onTap,
          ),
      ),
    );
  }
}