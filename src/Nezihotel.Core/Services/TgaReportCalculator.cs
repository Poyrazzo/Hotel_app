using Nezihotel.Core.Models;
using Nezihotel.Core.Rules;

namespace Nezihotel.Core.Services;

public sealed class TgaReportCalculator : IReportCalculationService
{
    public CalculationResult Calculate(ReportingMonth reportingMonth, IEnumerable<GuestStay> stays)
    {
        ArgumentNullException.ThrowIfNull(stays);

        var sourceStays = stays.ToList();
        var messages = new List<ValidationMessage>();
        var acceptedStays = new List<GuestStay>();
        var skippedCount = 0;

        AddDuplicateWarnings(sourceStays, messages);

        foreach (var stay in sourceStays)
        {
            var stayMessages = ValidateStay(reportingMonth, stay);
            messages.AddRange(stayMessages);

            if (stayMessages.Any(message => message.Severity == ValidationSeverity.Error))
            {
                skippedCount++;
                continue;
            }

            if (stay.Status is ReservationStatus.Cancelled or ReservationStatus.NoShow or ReservationStatus.Future)
            {
                skippedCount++;
                continue;
            }

            if (!StayDateExpander.Overlaps(reportingMonth, stay))
            {
                skippedCount++;
                continue;
            }

            acceptedStays.Add(stay);
        }

        var metrics = BuildMetrics(reportingMonth, acceptedStays);

        return new CalculationResult(
            reportingMonth,
            metrics,
            messages,
            sourceStays.Count,
            acceptedStays.Count,
            skippedCount);
    }

    private static IReadOnlyList<ValidationMessage> ValidateStay(ReportingMonth reportingMonth, GuestStay stay)
    {
        var messages = new List<ValidationMessage>();

        if (string.IsNullOrWhiteSpace(stay.Nationality))
        {
            messages.Add(Error("MissingNationality", "Nationality is required for a reportable stay.", stay));
        }

        if (string.IsNullOrWhiteSpace(stay.RoomNumber))
        {
            messages.Add(Error("MissingRoomNumber", "Room number is required for room-night calculation.", stay));
        }

        if (stay.CheckOutDate < stay.CheckInDate)
        {
            messages.Add(Error("InvalidStayDates", "Check-out date cannot be before check-in date.", stay));
        }

        if (stay.GuestCount <= 0)
        {
            messages.Add(Error("InvalidGuestCount", "Guest count must be greater than zero.", stay));
        }

        if (stay.RoomUnitCount <= 0)
        {
            messages.Add(Error("InvalidRoomUnitCount", "Room unit count must be greater than zero.", stay));
        }

        if (stay.Status is ReservationStatus.Cancelled or ReservationStatus.NoShow or ReservationStatus.Future)
        {
            messages.Add(Warning("NonReportableStatus", $"Stay has non-reportable status '{stay.Status}' and will be skipped.", stay));
        }

        if (stay.Status == ReservationStatus.Unknown)
        {
            messages.Add(Warning("UnknownStatus", "Reservation status is unknown; the stay will be treated as reportable.", stay));
        }

        if (stay.CheckOutDate >= stay.CheckInDate && !StayDateExpander.Overlaps(reportingMonth, stay))
        {
            messages.Add(Warning("OutsideReportingMonth", "Stay does not overlap the selected reporting month and will be skipped.", stay));
        }

        return messages;
    }

    private static IReadOnlyList<NationalityMetric> BuildMetrics(ReportingMonth reportingMonth, IEnumerable<GuestStay> acceptedStays)
    {
        var builders = new Dictionary<string, NationalityMetricBuilder>(StringComparer.OrdinalIgnoreCase);

        foreach (var stay in acceptedStays)
        {
            var nationality = NationalityNormalizer.Normalize(stay.Nationality);
            var builder = GetOrAddBuilder(builders, nationality);

            if (stay.CheckInDate >= reportingMonth.StartDate && stay.CheckInDate < reportingMonth.EndDateExclusive)
            {
                builder.AddEntrants(DayTypeClassifier.Classify(stay.CheckInDate), stay.GuestCount);
            }

            foreach (var roomStay in StayDateExpander.ExpandRoomStays(reportingMonth, stay))
            {
                builder.AddPersonNights(roomStay.DayType, roomStay.GuestCount);
                builder.AddRoomNight(roomStay.RoomNumber, roomStay.NightDate);
            }
        }

        return builders
            .Values
            .Select(builder => builder.ToMetric())
            .OrderBy(metric => metric.Nationality, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static NationalityMetricBuilder GetOrAddBuilder(
        Dictionary<string, NationalityMetricBuilder> builders,
        string nationality)
    {
        if (!builders.TryGetValue(nationality, out var builder))
        {
            builder = new NationalityMetricBuilder(nationality);
            builders.Add(nationality, builder);
        }

        return builder;
    }

    private static void AddDuplicateWarnings(IEnumerable<GuestStay> sourceStays, List<ValidationMessage> messages)
    {
        var duplicateReservationRows = sourceStays
            .Where(stay => !string.IsNullOrWhiteSpace(stay.ReservationId))
            .GroupBy(stay => stay.ReservationId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

        foreach (var group in duplicateReservationRows)
        {
            foreach (var stay in group)
            {
                messages.Add(Warning(
                    "PossibleDuplicateReservation",
                    $"Reservation id '{group.Key}' appears more than once. Review before export.",
                    stay));
            }
        }
    }

    private static ValidationMessage Error(string code, string message, GuestStay stay)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Error, stay.SourceRowNumber);
    }

    private static ValidationMessage Warning(string code, string message, GuestStay stay)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Warning, stay.SourceRowNumber);
    }

    private sealed class NationalityMetricBuilder(string nationality)
    {
        private readonly HashSet<(string Room, DateOnly Night)> _occupiedRoomNights = new(RoomNightComparer.Instance);
        private int _entrantsWeekday;
        private int _entrantsWeekend;
        private int _personNightsWeekday;
        private int _personNightsWeekend;

        public void AddEntrants(DayType dayType, int count)
        {
            if (dayType == DayType.Weekend)
            {
                _entrantsWeekend += count;
                return;
            }

            _entrantsWeekday += count;
        }

        public void AddPersonNights(DayType dayType, int count)
        {
            if (dayType == DayType.Weekend)
            {
                _personNightsWeekend += count;
                return;
            }

            _personNightsWeekday += count;
        }

        public void AddRoomNight(string roomNumber, DateOnly nightDate)
        {
            _occupiedRoomNights.Add((roomNumber, nightDate));
        }

        public NationalityMetric ToMetric()
        {
            var roomNightsWeekday = 0;
            var roomNightsWeekend = 0;

            foreach (var (_, night) in _occupiedRoomNights)
            {
                if (DayTypeClassifier.Classify(night) == DayType.Weekend)
                {
                    roomNightsWeekend++;
                }
                else
                {
                    roomNightsWeekday++;
                }
            }

            return new NationalityMetric(
                nationality,
                _entrantsWeekday,
                _entrantsWeekend,
                _personNightsWeekday,
                _personNightsWeekend,
                roomNightsWeekday,
                roomNightsWeekend);
        }

        private sealed class RoomNightComparer : IEqualityComparer<(string Room, DateOnly Night)>
        {
            public static readonly RoomNightComparer Instance = new();

            public bool Equals((string Room, DateOnly Night) x, (string Room, DateOnly Night) y)
            {
                return x.Night == y.Night
                    && string.Equals(x.Room, y.Room, StringComparison.OrdinalIgnoreCase);
            }

            public int GetHashCode((string Room, DateOnly Night) obj)
            {
                return HashCode.Combine(
                    StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Room),
                    obj.Night);
            }
        }
    }
}
