namespace Nezihotel.Core.Models;

public sealed record NationalityMetric(
    string Nationality,
    int EntrantsWeekday,
    int EntrantsWeekend,
    int PersonNightsWeekday,
    int PersonNightsWeekend,
    int RoomNightsWeekday,
    int RoomNightsWeekend,
    decimal AverageRoomPriceEur = 0)
{
    public int TotalEntrants => EntrantsWeekday + EntrantsWeekend;

    public int TotalPersonNights => PersonNightsWeekday + PersonNightsWeekend;

    public int TotalRoomNights => RoomNightsWeekday + RoomNightsWeekend;
}
