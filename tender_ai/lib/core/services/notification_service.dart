import 'package:tender_ai/core/api/api_client.dart';

class NotificationService {
  final ApiClient apiClient = ApiClient();

  Future<bool> toggle(bool enabled) async {
    try {
      await apiClient.post('/api/notifications/toggle', {'enabled': enabled});
      return true;
    } catch (_) {
      return false;
    }
  }
}
