class CreateYookassaPaymentResponse {
  final String paymentId;
  final String? yookassaPaymentId;
  final String confirmationUrl;
  final String status;
  final double amount;
  final String currency;

  const CreateYookassaPaymentResponse({
    required this.paymentId,
    required this.yookassaPaymentId,
    required this.confirmationUrl,
    required this.status,
    required this.amount,
    required this.currency,
  });

  factory CreateYookassaPaymentResponse.fromJson(Map<String, dynamic> json) {
    return CreateYookassaPaymentResponse(
      paymentId: json['paymentId'] as String,
      yookassaPaymentId: json['yookassaPaymentId'] as String?,
      confirmationUrl: json['confirmationUrl'] as String,
      status: json['status'] as String? ?? 'pending',
      amount: (json['amount'] as num).toDouble(),
      currency: json['currency'] as String? ?? 'RUB',
    );
  }
}
