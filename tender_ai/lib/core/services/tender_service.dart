import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';

class TenderService
{
  final ApiClient apiClient = ApiClient();
  Future <List<Tender>> getTenders() async
  {
    final tenders = await apiClient.get('/api/tenders/TendersFeed');
    final list = tenders.data as List;
    return list.map((json) => Tender.fromJson(json)).toList();
  }
}