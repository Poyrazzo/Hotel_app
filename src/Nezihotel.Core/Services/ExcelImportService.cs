using System.Globalization;
using System.Text;
using ExcelDataReader;
using Nezihotel.Core.Models;
using Nezihotel.Core.Rules;

namespace Nezihotel.Core.Services;

public sealed class ExcelImportService : IExcelImportService
{
    private static readonly ImportColumnMap EmptyColumnMap = new(null, null, null, null, null, null, null);

    private static readonly IReadOnlyDictionary<string, ImportField> HeaderAliases = BuildHeaderAliases();

    private static readonly string[] DayFirstDateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "dd.MM.yyyy", "d.M.yyyy", "dd-MM-yyyy", "d-M-yyyy", "yyyy-MM-dd"
    ];

    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".xlsx", ".xls", ".xlsm", ".xlsb" };

    static ExcelImportService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public Task<ImportResult> ImportAsync(string filePath, ReportingMonth reportingMonth, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(filePath))
        {
            return Task.FromResult(CreateErrorResult(
                filePath,
                "InputFileNotFound",
                "Excel file could not be found."));
        }

        var extension = Path.GetExtension(filePath);
        if (!SupportedExtensions.Contains(extension))
        {
            return Task.FromResult(CreateErrorResult(
                filePath,
                "UnsupportedExcelFormat",
                "Only Excel files (.xlsx, .xls, .xlsm, .xlsb) are supported for import."));
        }

        return Task.FromResult(ImportWorkbook(filePath, reportingMonth, cancellationToken));
    }

    private static ImportResult ImportWorkbook(string filePath, ReportingMonth reportingMonth, CancellationToken cancellationToken)
    {
        var messages = new List<ValidationMessage>();

        try
        {
            var grid = ReadFirstSheet(filePath, cancellationToken);

            if (grid.Count == 0 || grid.All(IsEmptyRow))
            {
                return new ImportResult(filePath, 0, 0, 0, [], EmptyColumnMap, ImportRowGranularity.Unknown, [
                    Error("EmptyWorkbook", "The workbook does not contain any usable rows.")
                ]);
            }

            var headerRowIndex = FindHeaderRowIndex(grid);
            if (headerRowIndex < 0)
            {
                return new ImportResult(filePath, 0, 0, 0, [], EmptyColumnMap, ImportRowGranularity.Unknown, [
                    Error("MissingHeaderRow", "Could not find a header row in the first worksheet.")
                ]);
            }

            var columnMap = DetectColumns(grid[headerRowIndex]);
            messages.AddRange(ValidateColumnMap(columnMap));

            if (messages.Any(message => message.Severity == ValidationSeverity.Error))
            {
                return new ImportResult(filePath, CountDataRows(grid, headerRowIndex), 0, 0, [], columnMap, ImportRowGranularity.Unknown, messages);
            }

            // Reservation status column is fully optional; all rows default to Reportable when absent.

            var importedStays = new List<GuestStay>();
            var totalRows = 0;
            var skippedRows = 0;

            for (var rowIndex = headerRowIndex + 1; rowIndex < grid.Count; rowIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var row = grid[rowIndex];
                if (IsEmptyRow(row))
                {
                    continue;
                }

                totalRows++;
                var parseResult = TryParseStay(row, rowIndex + 1, columnMap, reportingMonth);
                messages.AddRange(parseResult.Messages);

                if (parseResult.Stay is null || parseResult.SkipRow)
                {
                    skippedRows++;
                    continue;
                }

                importedStays.Add(parseResult.Stay);
            }

            var granularity = DetectGranularity(columnMap, importedStays);

            return new ImportResult(
                filePath,
                totalRows,
                importedStays.Count,
                skippedRows,
                importedStays,
                columnMap,
                granularity,
                messages);
        }
        catch (IOException ex)
        {
            return CreateErrorResult(
                filePath,
                "FileInUse",
                $"The Excel file could not be opened. It may be open in another program. {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return CreateErrorResult(
                filePath,
                "FileAccessDenied",
                $"Access to the Excel file was denied. {ex.Message}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return CreateErrorResult(
                filePath,
                "WorkbookReadFailed",
                $"Excel workbook could not be read. It may be corrupt or not a valid Excel file. {ex.Message}");
        }
    }

    private static List<object?[]> ReadFirstSheet(string filePath, CancellationToken cancellationToken)
    {
        using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);

        var rows = new List<object?[]>();

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fieldCount = reader.FieldCount;
            var row = new object?[fieldCount];
            for (var i = 0; i < fieldCount; i++)
            {
                row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return rows;
    }

    private static int FindHeaderRowIndex(IReadOnlyList<object?[]> grid)
    {
        for (var rowIndex = 0; rowIndex < grid.Count; rowIndex++)
        {
            if (grid[rowIndex].Any(cell => HeaderAliases.ContainsKey(CreateHeaderKey(CellToString(cell)))))
            {
                return rowIndex;
            }
        }

        return -1;
    }

    private static ImportColumnMap DetectColumns(object?[] headerRow)
    {
        int? nationality = null;
        int? checkIn = null;
        int? checkOut = null;
        int? room = null;
        int? guestCount = null;
        int? status = null;
        int? reservationId = null;

        for (var columnIndex = 0; columnIndex < headerRow.Length; columnIndex++)
        {
            var headerKey = CreateHeaderKey(CellToString(headerRow[columnIndex]));
            if (!HeaderAliases.TryGetValue(headerKey, out var field))
            {
                continue;
            }

            var columnNumber = columnIndex + 1;

            switch (field)
            {
                case ImportField.Nationality when nationality is null:
                    nationality = columnNumber;
                    break;
                case ImportField.CheckInDate when checkIn is null:
                    checkIn = columnNumber;
                    break;
                case ImportField.CheckOutDate when checkOut is null:
                    checkOut = columnNumber;
                    break;
                case ImportField.RoomNumber when room is null:
                    room = columnNumber;
                    break;
                case ImportField.GuestCount when guestCount is null:
                    guestCount = columnNumber;
                    break;
                case ImportField.ReservationStatus when status is null:
                    status = columnNumber;
                    break;
                case ImportField.ReservationId when reservationId is null:
                    reservationId = columnNumber;
                    break;
            }
        }

        return new ImportColumnMap(nationality, checkIn, checkOut, room, guestCount, status, reservationId);
    }

    private static IReadOnlyList<ValidationMessage> ValidateColumnMap(ImportColumnMap columnMap)
    {
        var messages = new List<ValidationMessage>();

        if (columnMap.NationalityColumn is null)
        {
            messages.Add(Error("MissingNationalityColumn", "Required nationality column was not detected."));
        }

        if (columnMap.CheckInDateColumn is null)
        {
            messages.Add(Error("MissingCheckInDateColumn", "Required check-in date column was not detected."));
        }

        if (columnMap.CheckOutDateColumn is null)
        {
            messages.Add(Error("MissingCheckOutDateColumn", "Required check-out date column was not detected."));
        }

        if (columnMap.RoomNumberColumn is null)
        {
            messages.Add(Error("MissingRoomNumberColumn", "Required room number column was not detected."));
        }

        return messages;
    }

    private static ParsedStayResult TryParseStay(object?[] row, int rowNumber, ImportColumnMap columnMap, ReportingMonth reportingMonth)
    {
        var messages = new List<ValidationMessage>();

        var nationality = GetString(row, columnMap.NationalityColumn);
        var roomNumber = GetString(row, columnMap.RoomNumberColumn);
        var status = ParseStatus(GetString(row, columnMap.ReservationStatusColumn));
        var reservationId = GetString(row, columnMap.ReservationIdColumn);

        if (!TryGetDate(GetCell(row, columnMap.CheckInDateColumn), out var checkInDate))
        {
            messages.Add(Error("InvalidCheckInDate", "Check-in date is missing or invalid.", rowNumber));
        }

        var hasCheckOut = TryGetDate(GetCell(row, columnMap.CheckOutDateColumn), out var checkOutDate);
        if (!hasCheckOut)
        {
            // No check-out date in the file: assume a 1-night stay starting on the check-in date.
            checkOutDate = checkInDate.AddDays(1);
        }

        var guestCount = ParseGuestCount(row, columnMap.GuestCountColumn, messages, rowNumber);

        if (status is ReservationStatus.Cancelled or ReservationStatus.NoShow or ReservationStatus.Future)
        {
            messages.Add(Warning("NonReportableStatus", $"Row has status '{status}' and was skipped.", rowNumber));
            return new ParsedStayResult(null, true, messages);
        }

        if (messages.Any(message => message.Severity == ValidationSeverity.Error))
        {
            return new ParsedStayResult(null, true, messages);
        }

        var stay = new GuestStay(
            nationality,
            checkInDate,
            checkOutDate,
            roomNumber,
            guestCount,
            status: status,
            reservationId: string.IsNullOrWhiteSpace(reservationId) ? null : reservationId,
            sourceRowNumber: rowNumber);

        var rowValidationMessages = ValidateImportedStay(stay, reportingMonth);
        messages.AddRange(rowValidationMessages);

        if (rowValidationMessages.Any(message => message.Severity == ValidationSeverity.Error))
        {
            return new ParsedStayResult(null, true, messages);
        }

        if (!StayDateExpander.Overlaps(reportingMonth, stay))
        {
            return new ParsedStayResult(null, true, messages);
        }

        return new ParsedStayResult(stay, false, messages);
    }

    private static IReadOnlyList<ValidationMessage> ValidateImportedStay(GuestStay stay, ReportingMonth reportingMonth)
    {
        var messages = new List<ValidationMessage>();

        if (string.IsNullOrWhiteSpace(stay.Nationality))
        {
            messages.Add(Error("MissingNationality", "Nationality is required.", stay.SourceRowNumber));
        }

        if (string.IsNullOrWhiteSpace(stay.RoomNumber))
        {
            messages.Add(Error("MissingRoomNumber", "Room number is required.", stay.SourceRowNumber));
        }

        if (stay.CheckOutDate < stay.CheckInDate)
        {
            messages.Add(Error("InvalidStayDates", "Check-out date cannot be before check-in date.", stay.SourceRowNumber));
        }

        if (stay.GuestCount <= 0)
        {
            messages.Add(Error("InvalidGuestCount", "Guest count must be greater than zero.", stay.SourceRowNumber));
        }

        if (stay.CheckOutDate > stay.CheckInDate && !StayDateExpander.Overlaps(reportingMonth, stay))
        {
            messages.Add(Warning("OutsideReportingMonth", "Row does not overlap the selected reporting month and was skipped.", stay.SourceRowNumber));
        }

        return messages;
    }

    private static int ParseGuestCount(object?[] row, int? guestCountColumn, List<ValidationMessage> messages, int rowNumber)
    {
        if (guestCountColumn is null)
        {
            return 1;
        }

        var cell = GetCell(row, guestCountColumn);

        switch (cell)
        {
            case double doubleValue:
                return (int)doubleValue;
            case int intValue:
                return intValue;
        }

        if (int.TryParse(CellToString(cell), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedValue) ||
            int.TryParse(CellToString(cell), NumberStyles.Integer, CultureInfo.CurrentCulture, out parsedValue))
        {
            return parsedValue;
        }

        messages.Add(Error("InvalidGuestCount", "Guest count is invalid.", rowNumber));
        return 0;
    }

    private static ReservationStatus ParseStatus(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ReservationStatus.Reportable;
        }

        var key = CreateHeaderKey(value);

        if (key.Contains("cancel", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("iptal", StringComparison.OrdinalIgnoreCase))
        {
            return ReservationStatus.Cancelled;
        }

        if (key.Contains("noshow", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("gelmedi", StringComparison.OrdinalIgnoreCase))
        {
            return ReservationStatus.NoShow;
        }

        if (key.Contains("reservation", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("reserved", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("rezervasyon", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("future", StringComparison.OrdinalIgnoreCase))
        {
            return ReservationStatus.Future;
        }

        if (key.Contains("checkin", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("checkedin", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("checkout", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("checkedout", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("konakliyor", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ayrildi", StringComparison.OrdinalIgnoreCase))
        {
            return ReservationStatus.Reportable;
        }

        return ReservationStatus.Unknown;
    }

    private static bool TryGetDate(object? cell, out DateOnly date)
    {
        if (cell is DateTime dateTime)
        {
            date = DateOnly.FromDateTime(dateTime);
            return true;
        }

        if (cell is double serialDate)
        {
            try
            {
                date = DateOnly.FromDateTime(DateTime.FromOADate(serialDate));
                return true;
            }
            catch (ArgumentException)
            {
                date = default;
                return false;
            }
        }

        var text = CellToString(cell);

        if (DateTime.TryParseExact(text, DayFirstDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exactDate))
        {
            date = DateOnly.FromDateTime(exactDate);
            return true;
        }

        if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsedDate) ||
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate))
        {
            date = DateOnly.FromDateTime(parsedDate);
            return true;
        }

        date = default;
        return false;
    }

    private static object? GetCell(object?[] row, int? columnNumber)
    {
        if (columnNumber is null)
        {
            return null;
        }

        var index = columnNumber.Value - 1;
        return index >= 0 && index < row.Length ? row[index] : null;
    }

    private static string GetString(object?[] row, int? columnNumber)
    {
        return CellToString(GetCell(row, columnNumber));
    }

    private static string CellToString(object? value)
    {
        return value switch
        {
            null => string.Empty,
            string text => text.Trim(),
            DateTime dateTime => dateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            double number => number.ToString(CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture).Trim(),
            _ => value.ToString()?.Trim() ?? string.Empty
        };
    }

    private static bool IsEmptyRow(object?[] row)
    {
        return row.All(cell => string.IsNullOrWhiteSpace(CellToString(cell)));
    }

    private static int CountDataRows(IReadOnlyList<object?[]> grid, int headerRowIndex)
    {
        var count = 0;
        for (var rowIndex = headerRowIndex + 1; rowIndex < grid.Count; rowIndex++)
        {
            if (!IsEmptyRow(grid[rowIndex]))
            {
                count++;
            }
        }

        return count;
    }

    private static ImportRowGranularity DetectGranularity(ImportColumnMap columnMap, IReadOnlyCollection<GuestStay> stays)
    {
        if (columnMap.GuestCountColumn is null)
        {
            return ImportRowGranularity.GuestLevel;
        }

        return stays.Any(stay => stay.GuestCount > 1)
            ? ImportRowGranularity.RoomOrReservationLevel
            : ImportRowGranularity.Unknown;
    }

    private static ImportResult CreateErrorResult(string filePath, string code, string message)
    {
        return new ImportResult(filePath, 0, 0, 0, [], EmptyColumnMap, ImportRowGranularity.Unknown, [
            Error(code, message)
        ]);
    }

    private static ValidationMessage Error(string code, string message, int? sourceRowNumber = null)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Error, sourceRowNumber);
    }

    private static ValidationMessage Warning(string code, string message, int? sourceRowNumber = null)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Warning, sourceRowNumber);
    }

    private static string CreateHeaderKey(string value)
    {
        var normalized = value
            .Trim()
            .ToLowerInvariant()
            .Replace('ı', 'i')
            .Replace('İ', 'i')
            .Replace('ğ', 'g')
            .Replace('Ğ', 'g')
            .Replace('ü', 'u')
            .Replace('Ü', 'u')
            .Replace('ş', 's')
            .Replace('Ş', 's')
            .Replace('ö', 'o')
            .Replace('Ö', 'o')
            .Replace('ç', 'c')
            .Replace('Ç', 'c');

        return new string(normalized.Where(char.IsLetterOrDigit).ToArray());
    }

    private static IReadOnlyDictionary<string, ImportField> BuildHeaderAliases()
    {
        var aliases = new Dictionary<string, ImportField>(StringComparer.OrdinalIgnoreCase);

        Add(aliases, ImportField.Nationality, "nationality", "uyruk", "uyr", "uyrugu", "milliyet", "konukulkesi", "ulke", "country", "guestcountry");
        Add(aliases, ImportField.CheckInDate, "checkin", "checkindate", "giristarihi", "gtarihi", "gtarih", "gelis", "gelistarihi", "arrival", "cindate", "cin");
        Add(aliases, ImportField.CheckOutDate, "checkout", "checkoutdate", "cikistarihi", "atarihi", "atarih", "ayrilis", "ayrilistarihi", "departure", "coutdate", "cout");
        Add(aliases, ImportField.RoomNumber, "room", "roomnumber", "roomno", "oda", "odano", "odanumarasi");
        Add(aliases, ImportField.GuestCount, "guestcount", "pax", "kisi", "kisisayisi", "misafirsayisi", "adultchild", "adultschildren");
        Add(aliases, ImportField.ReservationStatus, "status", "durum", "reservationstatus", "rezervasyondurumu");
        Add(aliases, ImportField.ReservationId, "reservationid", "reservationno", "rezno", "rezervasyonno", "folio", "voucher");

        return aliases;
    }

    private static void Add(Dictionary<string, ImportField> aliases, ImportField field, params string[] values)
    {
        foreach (var value in values)
        {
            aliases[CreateHeaderKey(value)] = field;
        }
    }

    private sealed record ParsedStayResult(GuestStay? Stay, bool SkipRow, IReadOnlyList<ValidationMessage> Messages);

    private enum ImportField
    {
        Nationality,
        CheckInDate,
        CheckOutDate,
        RoomNumber,
        GuestCount,
        ReservationStatus,
        ReservationId
    }
}
