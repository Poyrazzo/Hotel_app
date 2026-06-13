namespace Nezihotel.Core.Models;

public sealed record FinancialSummary(
    decimal TotalRoomRevenueEur,
    decimal AverageRoomPriceEur,
    int TotalRoomNights);
