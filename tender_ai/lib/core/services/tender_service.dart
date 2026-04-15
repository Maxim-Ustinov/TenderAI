import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';

class TenderService
{
  final ApiClient apiClient = ApiClient();
  Future <List<Tender>> getTenders({String? profileId}) async
  {
    final path = profileId == null 
    ? '/api/tenders/TendersFeed' 
    : '/api/tenders/TendersFeed?profileId=$profileId';
    final tenders = await apiClient.get(path);
    final list = tenders.data as List;
    return list.map((json) => Tender.fromJson(json)).toList();
  }
}