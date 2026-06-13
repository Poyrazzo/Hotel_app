using Nezihotel.Core.Models;
using Nezihotel.Core.Rules;

namespace Nezihotel.Tests;

public sealed class StayDateExpanderTests
{
    [Fact]
    public void GetStayedNightDates_ReturnsOnlyNightsInsideReportingMonth()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "Turkiye",
            new DateOnly(2026, 4, 29),
            new DateOnly(2026, 5, 3),
            "101",
            guestCount: 2);

        var nights = StayDateExpander.GetStayedNightDates(reportingMonth, stay);

        Assert.Equal(
            [new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 2)],
            nights);
    }

    [Fact]
    public void GetStayedNightDates_ReturnsEmptyWhenStayDoesNotOverlapMonth()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            "Germany",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 3),
            "202",
            guestCount: 1);

        Assert.Empty(StayDateExpander.GetStayedNightDates(reportingMonth, stay));
    }

    [Fact]
    public void ExpandRoomStays_CreatesNightLevelRoomStayRecords()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var stay = new GuestStay(
            " Turkiye ",
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 3),
            " 101 ",
            guestCount: 2,
            sourceRowNumber: 9);

        var roomStays = StayDateExpander.ExpandRoomStays(reportingMonth, stay);

        Assert.Collection(
            roomStays,
            first =>
            {
                Assert.Equal("Turkiye", first.Nationality);
                Assert.Equal(new DateOnly(2026, 5, 1), first.NightDate);
                Assert.Equal("101", first.RoomNumber);
                Assert.Equal(DayType.Weekday, first.DayType);
                Assert.Equal(9, first.SourceRowNumber);
            },
            second =>
            {
                Assert.Equal("Turkiye", second.Nationality);
                Assert.Equal(new DateOnly(2026, 5, 2), second.NightDate);
                Assert.Equal(DayType.Weekend, second.DayType);
            });
    }
}
