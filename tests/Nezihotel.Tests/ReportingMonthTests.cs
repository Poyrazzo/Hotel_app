using Nezihotel.Core.Models;

namespace Nezihotel.Tests;

public sealed class ReportingMonthTests
{
    [Fact]
    public void ReportingMonth_ExposesExpectedBoundaries()
    {
        var reportingMonth = new ReportingMonth(2026, 5);

        Assert.Equal(new DateOnly(2026, 5, 1), reportingMonth.StartDate);
        Assert.Equal(new DateOnly(2026, 6, 1), reportingMonth.EndDateExclusive);
        Assert.Equal(31, reportingMonth.DaysInMonth);
        Assert.Equal("2026-05", reportingMonth.ToString());
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(1999, 1)]
    [InlineData(2101, 1)]
    public void ReportingMonth_RejectsInvalidValues(int year, int month)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReportingMonth(year, month));
    }
}
