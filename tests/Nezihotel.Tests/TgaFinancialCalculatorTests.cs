using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class TgaFinancialCalculatorTests
{
    private readonly TgaReportCalculator _reportCalculator = new();
    private readonly TgaFinancialCalculator _financialCalculator = new();

    [Fact]
    public void CreateMonthlyReport_CalculatesAverageRoomPriceInEurAndAppliesItToNationalityRows()
    {
        var calculation = _reportCalculator.Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 4), "101", 2),
                new GuestStay("Germany", new DateOnly(2026, 5, 2), new DateOnly(2026, 5, 4), "102", 1)
            ]);

        var inputs = new FinancialInputs(
            FacilityOpenDays: 31,
            TotalNetRoomRevenueTry: 10_000m,
            CurrencyRate: EurRate(40m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.False(report.HasErrors);
        Assert.Equal(5, report.FinancialSummary.TotalRoomNights);
        Assert.Equal(250m, report.FinancialSummary.TotalRoomRevenueEur);
        Assert.Equal(50m, report.FinancialSummary.AverageRoomPriceEur);
        Assert.All(report.NationalityMetrics, metric => Assert.Equal(50m, metric.AverageRoomPriceEur));
    }

    [Fact]
    public void CreateMonthlyReport_RoundsFinancialValuesAwayFromZeroToTwoDecimals()
    {
        var calculation = _reportCalculator.Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 4), "101", 1)
            ]);

        var inputs = new FinancialInputs(
            FacilityOpenDays: 31,
            TotalNetRoomRevenueTry: 1_000m,
            CurrencyRate: EurRate(33m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.Equal(30.30m, report.FinancialSummary.TotalRoomRevenueEur);
        Assert.Equal(10.10m, report.FinancialSummary.AverageRoomPriceEur);
    }

    [Fact]
    public void CreateMonthlyReport_ReturnsErrorWhenRevenueExistsButRoomNightsAreZero()
    {
        var calculation = _reportCalculator.Calculate(new ReportingMonth(2026, 5), []);
        var inputs = new FinancialInputs(
            FacilityOpenDays: 31,
            TotalNetRoomRevenueTry: 1_000m,
            CurrencyRate: EurRate(40m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.True(report.HasErrors);
        Assert.Equal(0, report.FinancialSummary.AverageRoomPriceEur);
        Assert.Contains(report.Messages, message => message.Code == "NoRoomNightsForRevenue");
    }

    [Fact]
    public void CreateMonthlyReport_AllowsZeroRevenueAndZeroRoomNights()
    {
        var calculation = _reportCalculator.Calculate(new ReportingMonth(2026, 5), []);
        var inputs = new FinancialInputs(
            FacilityOpenDays: 0,
            TotalNetRoomRevenueTry: 0,
            CurrencyRate: EurRate(40m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.False(report.HasErrors);
        Assert.Equal(0, report.FinancialSummary.TotalRoomRevenueEur);
        Assert.Equal(0, report.FinancialSummary.AverageRoomPriceEur);
        Assert.Equal(0, report.FinancialSummary.TotalRoomNights);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(32)]
    public void CreateMonthlyReport_ReturnsErrorForInvalidFacilityOpenDays(int facilityOpenDays)
    {
        var calculation = _reportCalculator.Calculate(new ReportingMonth(2026, 5), []);
        var inputs = new FinancialInputs(
            facilityOpenDays,
            TotalNetRoomRevenueTry: 0,
            CurrencyRate: EurRate(40m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.True(report.HasErrors);
        Assert.Contains(report.Messages, message => message.Code == "InvalidFacilityOpenDays");
    }

    [Fact]
    public void CreateMonthlyReport_ReturnsErrorForInvalidCurrencyRate()
    {
        var calculation = _reportCalculator.Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 2), "101", 1)
            ]);
        var inputs = new FinancialInputs(
            FacilityOpenDays: 31,
            TotalNetRoomRevenueTry: 1_000m,
            CurrencyRate: EurRate(0));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.True(report.HasErrors);
        Assert.Contains(report.Messages, message => message.Code == "InvalidCurrencyRate");
    }

    [Fact]
    public void CreateMonthlyReport_WarnsWhenCurrencyCodeIsNotEur()
    {
        var calculation = _reportCalculator.Calculate(new ReportingMonth(2026, 5), []);
        var inputs = new FinancialInputs(
            FacilityOpenDays: 0,
            TotalNetRoomRevenueTry: 0,
            CurrencyRate: new CurrencyRate("USD", 40m, new DateOnly(2026, 5, 29), "Manual"));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.False(report.HasErrors);
        Assert.Contains(report.Messages, message => message.Code == "UnexpectedCurrencyCode");
    }

    [Fact]
    public void CreateMonthlyReport_ReturnsErrorWhenOpenDaysAreZeroButMetricsExist()
    {
        var calculation = _reportCalculator.Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 2), "101", 1)
            ]);
        var inputs = new FinancialInputs(
            FacilityOpenDays: 0,
            TotalNetRoomRevenueTry: 0,
            CurrencyRate: EurRate(40m));

        var report = _financialCalculator.CreateMonthlyReport(calculation, inputs);

        Assert.True(report.HasErrors);
        Assert.Contains(report.Messages, message => message.Code == "OpenDaysConflict");
    }

    private static CurrencyRate EurRate(decimal rate)
    {
        return new CurrencyRate("EUR", rate, new DateOnly(2026, 5, 29), "TCMB");
    }
}
