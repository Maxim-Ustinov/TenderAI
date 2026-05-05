import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';

class SavedService {
  final ApiClient apiClient = ApiClient();

  Future<void> save(String tenderId) async {
    await apiClient.post('/api/storage/Save/$tenderId', null);
  }

  Future<void> delete(String tenderId) async {
    await apiClient.delete('/api/storage/$tenderId');
  }

  Future<List<Tender>> getSaved() async {
    final response = await apiClient.get('/api/storage/GetSaved');
    final list = response.data as List;
    return list
        .where((s) => s['tender'] != null)
        .map<Tender>((s) => Tender.fromJson(s['tender']))
        .toList();
  }
}
