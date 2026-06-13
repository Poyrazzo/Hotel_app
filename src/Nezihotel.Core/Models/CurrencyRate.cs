namespace Nezihotel.Core.Models;

public sealed record CurrencyRate(
    string CurrencyCode,
    decimal ForexSellingRate,
    DateOnly RateDate,
    string Source);
