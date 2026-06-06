enum TenderFeedSort {
  newest('Newest'),
  priceAsc('PriceAsc'),
  priceDesc('PriceDesc'),
  deadlineAsc('DeadlineAsc'),
  deadlineDesc('DeadlineDesc'),
  profitabilityDesc('ProfitabilityDesc'),
  competitionAsc('CompetitionAsc');

  const TenderFeedSort(this.apiValue);

  final String apiValue;
}
