namespace Nezihotel.Core.Models;

public sealed record RoomStay(
    string Nationality,
    DateOnly NightDate,
    string RoomNumber,
    int GuestCount,
    int RoomUnitCount,
    DayType DayType,
    int? SourceRowNumber);
