import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';

class SavedService {
  final ApiClient apiClient;

  SavedService({ApiClient? apiClient}) : apiClient = apiClient ?? ApiClient();

  Future<bool> save(String tenderId) async {
    try {
      await apiClient.post('/api/storage/Save/$tenderId', null);
      return true;
    } catch (_) {
      return false;
    }
  }

  Future<bool> delete(String tenderId) async {
    try {
      await apiClient.delete('/api/storage/$tenderId');
      return true;
    } catch (_) {
      return false;
    }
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
