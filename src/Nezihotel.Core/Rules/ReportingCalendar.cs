namespace Nezihotel.Core.Rules;

/// <summary>Calendar helpers for the TGA reporting workflow.</summary>
public static class ReportingCalendar
{
    /// <summary>The one-time historical backfill start year from the TGA guide.</summary>
    public const int BackfillStartYear = 2025;

    /// <summary>Years available in the reporting-month selector.</summary>
    public static IReadOnlyList<int> GetSelectableYears(int currentYear)
    {
        var endYear = Math.Max(currentYear + 2, BackfillStartYear + 2);

        var years = new List<int>();
        for (var year = BackfillStartYear; year <= endYear; year++)
        {
            years.Add(year);
        }

        return years;
    }
}
