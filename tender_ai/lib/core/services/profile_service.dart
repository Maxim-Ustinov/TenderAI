import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/search_profile.dart';

class SearchService 
{
   final ApiClient apiClient = ApiClient();

    Future<List<SearchProfile>> getProfiles() async
    {
      final response = await apiClient.get('/api/search/GetProfiles');
      final list = response.data as List;
      return list.map((json) => SearchProfile.fromJson(json)).toList();
    }

    Future<SearchProfile?> createProfile(String name) async
    {
      try
      {
      final response = await apiClient.post('/api/search/Create',
      {
        "name": name,
      });
      return SearchProfile.fromJson(response.data);
      }
      catch(e)
      {
        return null;
      }
    }

    Future<bool> deleteProfile(String id) async
    {
      try
      {
      await apiClient.delete('/api/search/$id');
      return true;
      }
      catch(e)
      {
        return false;
      }
    }

    Future<SearchProfile?> updateProfile(String id, Map<String, dynamic> body) async
    {
      try
      {
        final response = await apiClient.put('/api/search/$id', body);
        return SearchProfile.fromJson(response.data);
      }
      catch(e)
      {
        return null;
      }
    }
}