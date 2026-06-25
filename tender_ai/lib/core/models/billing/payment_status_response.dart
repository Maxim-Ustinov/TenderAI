class PaymentStatusResponse {
  final String paymentId;
  final String status;
  final bool isPro;
  final DateTime? proExpiresAt;
  final DateTime? paidAt;

  const PaymentStatusResponse({
    required this.paymentId,
    required this.status,
    required this.isPro,
    required this.proExpiresAt,
    required this.paidAt,
  });

  factory PaymentStatusResponse.fromJson(Map<String, dynamic> json) {
    DateTime? parseDate(dynamic value) {
      if (value == null) return null;
      return DateTime.tryParse(value.toString());
    }

    return PaymentStatusResponse(
      paymentId: json['paymentId'] as String,
      status: json['status'] as String? ?? '',
      isPro: json['isPro'] == true,
      proExpiresAt: parseDate(json['proExpiresAt']),
      paidAt: parseDate(json['paidAt']),
    );
  }
}
