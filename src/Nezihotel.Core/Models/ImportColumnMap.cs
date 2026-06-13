namespace Nezihotel.Core.Models;

public sealed record ImportColumnMap(
    int? NationalityColumn,
    int? CheckInDateColumn,
    int? CheckOutDateColumn,
    int? RoomNumberColumn,
    int? GuestCountColumn,
    int? ReservationStatusColumn,
    int? ReservationIdColumn);
