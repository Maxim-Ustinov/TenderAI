import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/customer_analytics.dart';

class CustomerService {
  final ApiClient apiClient = ApiClient();

  Future<CustomerAnalytics> getByInn(String inn) async {
    final encoded = Uri.encodeComponent(inn);
    final response = await apiClient.get('/api/customers/$encoded');
    return CustomerAnalytics.fromJson(response.data as Map<String, dynamic>);
  }
}
