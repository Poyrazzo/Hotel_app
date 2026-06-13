namespace Nezihotel.Core.Models;

public sealed record FinancialInputs(
    int FacilityOpenDays,
    decimal TotalNetRoomRevenueTry,
    CurrencyRate CurrencyRate);
