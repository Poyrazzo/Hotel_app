using Nezihotel.Core.Models;

namespace Nezihotel.Core.Rules;

public static class DayTypeClassifier
{
    public static DayType Classify(DateOnly date)
    {
        return date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? DayType.Weekend
            : DayType.Weekday;
    }
}
