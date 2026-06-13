namespace Nezihotel.Core.Models;

public sealed record MonthlyReport(
    ReportingMonth ReportingMonth,
    int FacilityOpenDays,
    decimal TotalNetRoomRevenueTry,
    CurrencyRate CurrencyRate,
    FinancialSummary FinancialSummary,
    IReadOnlyList<NationalityMetric> NationalityMetrics,
    IReadOnlyList<ValidationMessage> Messages)
{
    public bool HasErrors => Messages.Any(message => message.Severity == ValidationSeverity.Error);
}
