namespace Nezihotel.Core.Models;

public sealed record GuestStay
{
    public GuestStay(
        string nationality,
        DateOnly checkInDate,
        DateOnly checkOutDate,
        string roomNumber,
        int guestCount,
        int roomUnitCount = 1,
        ReservationStatus status = ReservationStatus.Reportable,
        string? reservationId = null,
        int? sourceRowNumber = null)
    {
        Nationality = nationality;
        CheckInDate = checkInDate;
        CheckOutDate = checkOutDate;
        RoomNumber = roomNumber;
        GuestCount = guestCount;
        RoomUnitCount = roomUnitCount;
        Status = status;
        ReservationId = reservationId;
        SourceRowNumber = sourceRowNumber;
    }

    public string Nationality { get; }

    public DateOnly CheckInDate { get; }

    public DateOnly CheckOutDate { get; }

    public string RoomNumber { get; }

    public int GuestCount { get; }

    public int RoomUnitCount { get; }

    public ReservationStatus Status { get; }

    public string? ReservationId { get; }

    public int? SourceRowNumber { get; }
}
