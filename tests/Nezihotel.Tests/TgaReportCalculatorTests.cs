using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class TgaReportCalculatorTests
{
    private readonly TgaReportCalculator _calculator = new();

    [Fact]
    public void Calculate_GroupsEntrantsPersonNightsAndRoomNightsByNationalityAndDayType()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stays = new[]
        {
            new GuestStay(
                " Turkiye  ",
                new DateOnly(2026, 5, 1),
                new DateOnly(2026, 5, 3),
                "101",
                guestCount: 2),
            new GuestStay(
                "Germany",
                new DateOnly(2026, 5, 2),
                new DateOnly(2026, 5, 4),
                "102",
                guestCount: 1)
        };

        var result = _calculator.Calculate(reportingMonth, stays);

        Assert.False(result.HasErrors);
        Assert.Equal(2, result.AcceptedStayCount);
        Assert.Equal(3, result.TotalEntrants);
        Assert.Equal(6, result.TotalPersonNights);
        Assert.Equal(4, result.TotalRoomNights);

        var turkiye = Assert.Single(result.NationalityMetrics, metric => metric.Nationality == "Turkiye");
        Assert.Equal(2, turkiye.EntrantsWeekday);
        Assert.Equal(0, turkiye.EntrantsWeekend);
        Assert.Equal(2, turkiye.PersonNightsWeekday);
        Assert.Equal(2, turkiye.PersonNightsWeekend);
        Assert.Equal(1, turkiye.RoomNightsWeekday);
        Assert.Equal(1, turkiye.RoomNightsWeekend);

        var germany = Assert.Single(result.NationalityMetrics, metric => metric.Nationality == "Germany");
        Assert.Equal(0, germany.EntrantsWeekday);
        Assert.Equal(1, germany.EntrantsWeekend);
        Assert.Equal(0, germany.PersonNightsWeekday);
        Assert.Equal(2, germany.PersonNightsWeekend);
        Assert.Equal(0, germany.RoomNightsWeekday);
        Assert.Equal(2, germany.RoomNightsWeekend);
    }

    [Fact]
    public void Calculate_CountsEntrantsOnlyWhenCheckInIsInsideReportingMonth()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "United Kingdom",
            new DateOnly(2026, 4, 30),
            new DateOnly(2026, 5, 2),
            "201",
            guestCount: 2);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        var metric = Assert.Single(result.NationalityMetrics);
        Assert.Equal(0, metric.TotalEntrants);
        Assert.Equal(2, metric.PersonNightsWeekday);
        Assert.Equal(1, metric.RoomNightsWeekday);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.NoShow)]
    [InlineData(ReservationStatus.Future)]
    public void Calculate_SkipsNonReportableStatuses(ReservationStatus status)
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "Turkiye",
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 2),
            "301",
            guestCount: 1,
            status: status);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        Assert.Empty(result.NationalityMetrics);
        Assert.Equal(0, result.AcceptedStayCount);
        Assert.Equal(1, result.SkippedStayCount);
        Assert.Contains(result.Messages, message => message.Code == "NonReportableStatus");
    }

    [Fact]
    public void Calculate_ReturnsErrorsForMissingRequiredStayData()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        // CheckOut (May 3) is before CheckIn (May 4) to trigger InvalidStayDates.
        var stay = new GuestStay(
            "",
            new DateOnly(2026, 5, 4),
            new DateOnly(2026, 5, 3),
            "",
            guestCount: 0,
            sourceRowNumber: 42);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        Assert.True(result.HasErrors);
        Assert.Equal(0, result.AcceptedStayCount);
        Assert.Equal(1, result.SkippedStayCount);
        Assert.Contains(result.Messages, message => message.Code == "MissingNationality" && message.SourceRowNumber == 42);
        Assert.Contains(result.Messages, message => message.Code == "MissingRoomNumber" && message.SourceRowNumber == 42);
        Assert.Contains(result.Messages, message => message.Code == "InvalidStayDates" && message.SourceRowNumber == 42);
        Assert.Contains(result.Messages, message => message.Code == "InvalidGuestCount" && message.SourceRowNumber == 42);
    }

    [Fact]
    public void Calculate_AcceptsSameDayStayAsOneNight()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        // CheckIn == CheckOut: treated as a 1-night stay on the check-in date.
        var stay = new GuestStay(
            "Turkiye",
            new DateOnly(2026, 5, 5),   // Monday (weekday)
            new DateOnly(2026, 5, 5),
            "101",
            guestCount: 2);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        Assert.False(result.HasErrors);
        Assert.Equal(1, result.AcceptedStayCount);
        var metric = Assert.Single(result.NationalityMetrics);
        Assert.Equal(1, metric.TotalRoomNights);
        Assert.Equal(2, metric.TotalPersonNights);
        Assert.Equal(2, metric.TotalEntrants);
    }

    [Fact]
    public void Calculate_WarnsWhenReservationIdAppearsMoreThanOnce()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stays = new[]
        {
            new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 2), "101", 1, reservationId: "R-1"),
            new GuestStay("Turkiye", new DateOnly(2026, 5, 3), new DateOnly(2026, 5, 4), "102", 1, reservationId: "R-1")
        };

        var result = _calculator.Calculate(reportingMonth, stays);

        Assert.Equal(2, result.AcceptedStayCount);
        Assert.Equal(2, result.Messages.Count(message => message.Code == "PossibleDuplicateReservation"));
    }

    [Fact]
    public void Calculate_HandlesStayCrossingEndOfMonth()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "Turkiye",
            new DateOnly(2026, 5, 31),
            new DateOnly(2026, 6, 2),
            "401",
            guestCount: 3);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        var metric = Assert.Single(result.NationalityMetrics);
        Assert.Equal(3, metric.EntrantsWeekend);
        Assert.Equal(3, metric.PersonNightsWeekend);
        Assert.Equal(1, metric.RoomNightsWeekend);
        Assert.Equal(0, metric.PersonNightsWeekday);
        Assert.Equal(0, metric.RoomNightsWeekday);
    }

    [Fact]
    public void Calculate_CountsRoomNightsByDistinctRoomNotByGuestRows()
    {
        // Guest-level export: three rows, one per guest, all sharing room 101 for the same two nights.
        // TGA "Satilan Oda-Gece" counts rooms, so this must be 2 room-nights, not 6.
        var reportingMonth = new ReportingMonth(2026, 5);
        var stays = new[]
        {
            new GuestStay("Turkiye", new DateOnly(2026, 5, 4), new DateOnly(2026, 5, 6), "101", 1),
            new GuestStay("Turkiye", new DateOnly(2026, 5, 4), new DateOnly(2026, 5, 6), "101", 1),
            new GuestStay("Turkiye", new DateOnly(2026, 5, 4), new DateOnly(2026, 5, 6), " 101 ", 1)
        };

        var result = _calculator.Calculate(reportingMonth, stays);

        var metric = Assert.Single(result.NationalityMetrics);
        // 2026-05-04 Monday and 2026-05-05 Tuesday are both weekday nights.
        Assert.Equal(2, metric.TotalRoomNights);
        Assert.Equal(2, metric.RoomNightsWeekday);
        Assert.Equal(0, metric.RoomNightsWeekend);
        // Person-nights still count people: 3 guests x 2 nights = 6.
        Assert.Equal(6, metric.TotalPersonNights);
        // Each guest row is still a distinct entrant.
        Assert.Equal(3, metric.TotalEntrants);
    }

    [Fact]
    public void Calculate_TreatsUnknownStatusAsReportableWarning()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "Turkiye",
            new DateOnly(2026, 5, 4),
            new DateOnly(2026, 5, 5),
            "501",
            guestCount: 1,
            status: ReservationStatus.Unknown);

        var result = _calculator.Calculate(reportingMonth, [stay]);

        Assert.Equal(1, result.AcceptedStayCount);
        Assert.Single(result.NationalityMetrics);
        Assert.Contains(result.Messages, message => message.Code == "UnknownStatus");
    }
}
