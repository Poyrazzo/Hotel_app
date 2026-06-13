using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public sealed class TgaFinancialCalculator : IFinancialCalculationService
{
    private const int AverageRoomPriceDecimalPlaces = 2;

    public MonthlyReport CreateMonthlyReport(CalculationResult calculationResult, FinancialInputs financialInputs)
    {
        ArgumentNullException.ThrowIfNull(calculationResult);
        ArgumentNullException.ThrowIfNull(financialInputs);

        var messages = calculationResult.Messages.ToList();
        AddFinancialValidationMessages(calculationResult, financialInputs, messages);

        var financialSummary = CalculateSummary(calculationResult.TotalRoomNights, financialInputs);
        var metricsWithPrice = calculationResult.NationalityMetrics
            .Select(metric => metric with { AverageRoomPriceEur = financialSummary.AverageRoomPriceEur })
            .ToList();

        return new MonthlyReport(
            calculationResult.ReportingMonth,
            financialInputs.FacilityOpenDays,
            financialInputs.TotalNetRoomRevenueTry,
            financialInputs.CurrencyRate,
            financialSummary,
            metricsWithPrice,
            messages);
    }

    private static void AddFinancialValidationMessages(
        CalculationResult calculationResult,
        FinancialInputs financialInputs,
        List<ValidationMessage> messages)
    {
        if (financialInputs.FacilityOpenDays < 0 ||
            financialInputs.FacilityOpenDays > calculationResult.ReportingMonth.DaysInMonth)
        {
            messages.Add(new ValidationMessage(
                "InvalidFacilityOpenDays",
                $"Facility open days must be between 0 and {calculationResult.ReportingMonth.DaysInMonth}.",
                ValidationSeverity.Error));
        }

        if (financialInputs.TotalNetRoomRevenueTry < 0)
        {
            messages.Add(new ValidationMessage(
                "InvalidRoomRevenue",
                "Total net room revenue must not be negative.",
                ValidationSeverity.Error));
        }

        if (financialInputs.CurrencyRate.ForexSellingRate <= 0)
        {
            messages.Add(new ValidationMessage(
                "InvalidCurrencyRate",
                "EUR/TRY Forex Selling rate must be greater than zero.",
                ValidationSeverity.Error));
        }

        if (!string.Equals(financialInputs.CurrencyRate.CurrencyCode, "EUR", StringComparison.OrdinalIgnoreCase))
        {
            messages.Add(new ValidationMessage(
                "UnexpectedCurrencyCode",
                $"Expected EUR currency rate but received '{financialInputs.CurrencyRate.CurrencyCode}'.",
                ValidationSeverity.Warning));
        }

        if (calculationResult.TotalRoomNights == 0 && financialInputs.TotalNetRoomRevenueTry > 0)
        {
            messages.Add(new ValidationMessage(
                "NoRoomNightsForRevenue",
                "Average room price cannot be calculated because room revenue is greater than zero but total room-nights is zero.",
                ValidationSeverity.Error));
        }

        if (financialInputs.FacilityOpenDays == 0 &&
            (calculationResult.TotalEntrants > 0 ||
             calculationResult.TotalPersonNights > 0 ||
             calculationResult.TotalRoomNights > 0))
        {
            messages.Add(new ValidationMessage(
                "OpenDaysConflict",
                "Facility open days is zero but reportable stay metrics are greater than zero.",
                ValidationSeverity.Error));
        }
    }

    private static FinancialSummary CalculateSummary(int totalRoomNights, FinancialInputs financialInputs)
    {
        if (totalRoomNights <= 0 || financialInputs.TotalNetRoomRevenueTry <= 0 || financialInputs.CurrencyRate.ForexSellingRate <= 0)
        {
            return new FinancialSummary(0, 0, totalRoomNights);
        }

        var totalRoomRevenueEur = financialInputs.TotalNetRoomRevenueTry / financialInputs.CurrencyRate.ForexSellingRate;
        var averageRoomPriceEur = totalRoomRevenueEur / totalRoomNights;

        return new FinancialSummary(
            Math.Round(totalRoomRevenueEur, AverageRoomPriceDecimalPlaces, MidpointRounding.AwayFromZero),
            Math.Round(averageRoomPriceEur, AverageRoomPriceDecimalPlaces, MidpointRounding.AwayFromZero),
            totalRoomNights);
    }
}
