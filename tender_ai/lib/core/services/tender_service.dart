import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/models/tender.dart';
import 'package:tender_ai/core/models/paged_result.dart';
import 'package:tender_ai/core/models/paged_result.dart';


class TenderService {
  final ApiClient apiClient = ApiClient();

  Future<PagedResult<Tender>> getTenders({
    required String profileId,
    int page = 1,
    int pageSize = 20,
  }) async {
    final path = '/api/tenders/TendersFeed'
        '?profileId=$profileId'
        '&page=$page'
        '&pageSize=$pageSize';

    final response = await apiClient.get(path);
    return PagedResult.fromJson(
      response.data,
      (json) => Tender.fromJson(json),
    );
  }
}
