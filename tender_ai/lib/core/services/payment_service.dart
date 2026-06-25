import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/billing/create_yookassa_payment_response.dart';
import 'package:tender_ai/core/models/billing/payment_status_response.dart';

class PaymentService {
  final ApiClient apiClient = ApiClient();

  Future<CreateYookassaPaymentResponse> createYookassaPayment() async {
    final response = await apiClient.post('/api/payments/yookassa/create', {});
    return CreateYookassaPaymentResponse.fromJson(
      response.data as Map<String, dynamic>,
    );
  }

  Future<PaymentStatusResponse> getStatus(String paymentId) async {
    final response = await apiClient.get('/api/payments/$paymentId/status');
    return PaymentStatusResponse.fromJson(response.data as Map<String, dynamic>);
  }
}
