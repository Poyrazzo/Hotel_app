using ClosedXML.Excel;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class ExcelImportServiceTests : IDisposable
{
    private readonly ExcelImportService _service = new();
    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"NezihotelTests_{Guid.NewGuid():N}");

    public ExcelImportServiceTests()
    {
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task ImportAsync_ReadsValidXlsxRowsAndNormalizesValues()
    {
        var filePath = Path.Combine(_tempDirectory, "valid.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Akcam");
            sheet.Cell(1, 1).Value = "Milliyet";
            sheet.Cell(1, 2).Value = "Giris Tarihi";
            sheet.Cell(1, 3).Value = "Cikis Tarihi";
            sheet.Cell(1, 4).Value = "Oda No";
            sheet.Cell(1, 5).Value = "Pax";
            sheet.Cell(1, 6).Value = "Durum";
            sheet.Cell(1, 7).Value = "Rez No";

            sheet.Cell(2, 1).Value = " Turkiye ";
            sheet.Cell(2, 2).Value = new DateTime(2026, 5, 1);
            sheet.Cell(2, 3).Value = new DateTime(2026, 5, 3);
            sheet.Cell(2, 4).Value = "101";
            sheet.Cell(2, 5).Value = 2;
            sheet.Cell(2, 6).Value = "Checked Out";
            sheet.Cell(2, 7).Value = "R-1";

            sheet.Cell(3, 1).Value = "Germany";
            sheet.Cell(3, 2).Value = new DateTime(2026, 5, 4);
            sheet.Cell(3, 3).Value = new DateTime(2026, 5, 5);
            sheet.Cell(3, 4).Value = "102";
            sheet.Cell(3, 5).Value = 1;
            sheet.Cell(3, 6).Value = "Checked In";
            sheet.Cell(3, 7).Value = "R-2";

            workbook.SaveAs(filePath);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.False(result.HasErrors);
        Assert.Equal(2, result.TotalRows);
        Assert.Equal(2, result.AcceptedRows);
        Assert.Equal(0, result.SkippedRows);
        Assert.Equal(ImportRowGranularity.RoomOrReservationLevel, result.RowGranularity);
        Assert.Equal(5, result.ColumnMap.GuestCountColumn);

        var firstStay = result.Stays[0];
        Assert.Equal("Turkiye", firstStay.Nationality);
        Assert.Equal(new DateOnly(2026, 5, 1), firstStay.CheckInDate);
        Assert.Equal(new DateOnly(2026, 5, 3), firstStay.CheckOutDate);
        Assert.Equal("101", firstStay.RoomNumber);
        Assert.Equal(2, firstStay.GuestCount);
        Assert.Equal(ReservationStatus.Reportable, firstStay.Status);
        Assert.Equal("R-1", firstStay.ReservationId);
    }

    [Fact]
    public async Task ImportAsync_DefaultsGuestCountToOneWhenColumnIsMissing()
    {
        var filePath = Path.Combine(_tempDirectory, "guest-level.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Akcam");
            sheet.Cell(1, 1).Value = "Nationality";
            sheet.Cell(1, 2).Value = "Check-in";
            sheet.Cell(1, 3).Value = "Check-out";
            sheet.Cell(1, 4).Value = "Room";
            sheet.Cell(2, 1).Value = "Germany";
            sheet.Cell(2, 2).Value = new DateTime(2026, 5, 1);
            sheet.Cell(2, 3).Value = new DateTime(2026, 5, 2);
            sheet.Cell(2, 4).Value = "301";
            workbook.SaveAs(filePath);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        var stay = Assert.Single(result.Stays);
        Assert.Equal(1, stay.GuestCount);
        Assert.Equal(ImportRowGranularity.GuestLevel, result.RowGranularity);
    }

    [Fact]
    public async Task ImportAsync_SkipsCancelledNoShowFutureAndOutsideMonthRows()
    {
        var filePath = Path.Combine(_tempDirectory, "skips.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Akcam");
            sheet.Cell(1, 1).Value = "Nationality";
            sheet.Cell(1, 2).Value = "Check-in";
            sheet.Cell(1, 3).Value = "Check-out";
            sheet.Cell(1, 4).Value = "Room";
            sheet.Cell(1, 5).Value = "Status";

            AddRow(sheet, 2, "Turkiye", new DateTime(2026, 5, 1), new DateTime(2026, 5, 2), "101", "Cancelled");
            AddRow(sheet, 3, "Turkiye", new DateTime(2026, 5, 2), new DateTime(2026, 5, 3), "102", "No Show");
            AddRow(sheet, 4, "Turkiye", new DateTime(2026, 5, 3), new DateTime(2026, 5, 4), "103", "Reservation");
            AddRow(sheet, 5, "Turkiye", new DateTime(2026, 6, 1), new DateTime(2026, 6, 2), "104", "Checked Out");
            AddRow(sheet, 6, "Turkiye", new DateTime(2026, 5, 4), new DateTime(2026, 5, 5), "105", "Checked Out");

            workbook.SaveAs(filePath);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.Equal(5, result.TotalRows);
        Assert.Equal(1, result.AcceptedRows);
        Assert.Equal(4, result.SkippedRows);
        Assert.Contains(result.Messages, message => message.Code == "NonReportableStatus");
        Assert.Contains(result.Messages, message => message.Code == "OutsideReportingMonth");
    }

    [Fact]
    public async Task ImportAsync_ReturnsErrorsForMissingRequiredColumns()
    {
        var filePath = Path.Combine(_tempDirectory, "missing-columns.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Akcam");
            sheet.Cell(1, 1).Value = "Nationality";
            sheet.Cell(1, 2).Value = "Check-in";
            sheet.Cell(2, 1).Value = "Turkiye";
            sheet.Cell(2, 2).Value = new DateTime(2026, 5, 1);
            workbook.SaveAs(filePath);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.True(result.HasErrors);
        Assert.Empty(result.Stays);
        Assert.Contains(result.Messages, message => message.Code == "MissingCheckOutDateColumn");
        Assert.Contains(result.Messages, message => message.Code == "MissingRoomNumberColumn");
    }

    [Fact]
    public async Task ImportAsync_ReadsLegacyXlsFiles()
    {
        var filePath = Path.Combine(_tempDirectory, "legacy.xls");

        // Write a real legacy binary .xls workbook (HSSF) with NPOI.
        using (var workbook = new NPOI.HSSF.UserModel.HSSFWorkbook())
        {
            var sheet = workbook.CreateSheet("Akcam");
            var header = sheet.CreateRow(0);
            string[] headers = ["Uyr.", "G. Tarihi", "A. Tarihi", "Oda"];
            for (var c = 0; c < headers.Length; c++)
            {
                header.CreateCell(c).SetCellValue(headers[c]);
            }

            var dataRow = sheet.CreateRow(1);
            dataRow.CreateCell(0).SetCellValue("ROU");
            dataRow.CreateCell(1).SetCellValue("01/05/2026");
            dataRow.CreateCell(2).SetCellValue("03/05/2026");
            dataRow.CreateCell(3).SetCellValue("A-1");

            using var stream = File.Create(filePath);
            workbook.Write(stream);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.False(result.HasErrors);
        var stay = Assert.Single(result.Stays);
        Assert.Equal("ROU", stay.Nationality);
        Assert.Equal(new DateOnly(2026, 5, 1), stay.CheckInDate);
        Assert.Equal(new DateOnly(2026, 5, 3), stay.CheckOutDate);
        Assert.Equal("A-1", stay.RoomNumber);
    }

    [Fact]
    public async Task ImportAsync_RejectsNonExcelExtensions()
    {
        var filePath = Path.Combine(_tempDirectory, "notes.txt");
        await File.WriteAllTextAsync(filePath, "not an excel file");

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Messages, message => message.Code == "UnsupportedExcelFormat");
    }

    [Fact]
    public async Task ImportAsync_ReturnsErrorsForInvalidRowValues()
    {
        var filePath = Path.Combine(_tempDirectory, "invalid-row.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Akcam");
            sheet.Cell(1, 1).Value = "Nationality";
            sheet.Cell(1, 2).Value = "Check-in";
            sheet.Cell(1, 3).Value = "Check-out";
            sheet.Cell(1, 4).Value = "Room";
            sheet.Cell(1, 5).Value = "Pax";
            sheet.Cell(2, 1).Value = "";
            sheet.Cell(2, 2).Value = new DateTime(2026, 5, 5);
            sheet.Cell(2, 3).Value = new DateTime(2026, 5, 4); // checkout BEFORE checkin
            sheet.Cell(2, 4).Value = "";
            sheet.Cell(2, 5).Value = 0;
            workbook.SaveAs(filePath);
        }

        var result = await _service.ImportAsync(filePath, new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.True(result.HasErrors);
        Assert.Equal(0, result.AcceptedRows);
        Assert.Equal(1, result.SkippedRows);
        Assert.Contains(result.Messages, message => message.Code == "MissingNationality");
        Assert.Contains(result.Messages, message => message.Code == "MissingRoomNumber");
        Assert.Contains(result.Messages, message => message.Code == "InvalidStayDates");
        Assert.Contains(result.Messages, message => message.Code == "InvalidGuestCount");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private static void AddRow(
        IXLWorksheet sheet,
        int row,
        string nationality,
        DateTime checkIn,
        DateTime checkOut,
        string room,
        string status)
    {
        sheet.Cell(row, 1).Value = nationality;
        sheet.Cell(row, 2).Value = checkIn;
        sheet.Cell(row, 3).Value = checkOut;
        sheet.Cell(row, 4).Value = room;
        sheet.Cell(row, 5).Value = status;
    }
}
