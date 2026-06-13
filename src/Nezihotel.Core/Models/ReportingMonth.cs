namespace Nezihotel.Core.Models;

public readonly record struct ReportingMonth
{
    public ReportingMonth(int year, int month)
    {
        if (year is < 2000 or > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Reporting year must be between 2000 and 2100.");
        }

        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), "Reporting month must be between 1 and 12.");
        }

        Year = year;
        Month = month;
    }

    public int Year { get; }

    public int Month { get; }

    public DateOnly StartDate => new(Year, Month, 1);

    public DateOnly EndDateExclusive => StartDate.AddMonths(1);

    public int DaysInMonth => DateTime.DaysInMonth(Year, Month);

    public override string ToString() => $"{Year:D4}-{Month:D2}";
}
