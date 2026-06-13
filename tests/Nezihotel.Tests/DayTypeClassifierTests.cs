using Nezihotel.Core.Models;
using Nezihotel.Core.Rules;

namespace Nezihotel.Tests;

public sealed class DayTypeClassifierTests
{
    [Theory]
    [InlineData(2026, 5, 1, DayType.Weekday)]
    [InlineData(2026, 5, 2, DayType.Weekend)]
    [InlineData(2026, 5, 3, DayType.Weekend)]
    [InlineData(2026, 5, 4, DayType.Weekday)]
    public void Classify_UsesMondayToFridayAsWeekdayAndSaturdaySundayAsWeekend(
        int year,
        int month,
        int day,
        DayType expectedDayType)
    {
        Assert.Equal(expectedDayType, DayTypeClassifier.Classify(new DateOnly(year, month, day)));
    }
}
