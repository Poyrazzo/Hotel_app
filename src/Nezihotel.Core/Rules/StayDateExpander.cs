using Nezihotel.Core.Models;

namespace Nezihotel.Core.Rules;

public static class StayDateExpander
{
    public static bool Overlaps(ReportingMonth reportingMonth, GuestStay stay)
    {
        var effectiveCheckOut = stay.CheckOutDate <= stay.CheckInDate
            ? stay.CheckInDate.AddDays(1)
            : stay.CheckOutDate;

        return stay.CheckInDate < reportingMonth.EndDateExclusive
            && effectiveCheckOut > reportingMonth.StartDate;
    }

    public static IReadOnlyList<DateOnly> GetStayedNightDates(ReportingMonth reportingMonth, GuestStay stay)
    {
        if (!Overlaps(reportingMonth, stay))
        {
            return [];
        }

        // A same-day stay (CheckIn == CheckOut) is treated as exactly 1 night.
        var effectiveCheckOut = stay.CheckOutDate <= stay.CheckInDate
            ? stay.CheckInDate.AddDays(1)
            : stay.CheckOutDate;

        var start = Max(stay.CheckInDate, reportingMonth.StartDate);
        var endExclusive = Min(effectiveCheckOut, reportingMonth.EndDateExclusive);
        var dates = new List<DateOnly>();

        for (var date = start; date < endExclusive; date = date.AddDays(1))
        {
            dates.Add(date);
        }

        return dates;
    }

    public static IReadOnlyList<RoomStay> ExpandRoomStays(ReportingMonth reportingMonth, GuestStay stay)
    {
        return GetStayedNightDates(reportingMonth, stay)
            .Select(nightDate => new RoomStay(
                NationalityNormalizer.Normalize(stay.Nationality),
                nightDate,
                stay.RoomNumber.Trim(),
                stay.GuestCount,
                stay.RoomUnitCount,
                DayTypeClassifier.Classify(nightDate),
                stay.SourceRowNumber))
            .ToList();
    }

    private static DateOnly Max(DateOnly left, DateOnly right) => left > right ? left : right;

    private static DateOnly Min(DateOnly left, DateOnly right) => left < right ? left : right;
}
