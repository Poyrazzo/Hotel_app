using ClosedXML.Excel;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class ExcelExportServiceTests
{
    private readonly ExcelExportService _exportService = new();

    [Fact]
    public async Task ExportAsync_WritesSummaryFieldsFromReport()
    {
        var report = BuildReport(out _);
        await using var file = new TempFile();

        await _exportService.ExportAsync(report, file.Path, CancellationToken.None);

        using var workbook = new XLWorkbook(file.Path);
        var summary = workbook.Worksheet(ExcelExportService.SummarySheetName);

        Assert.Equal(2026d, ReadValueFor(summary, "Rapor Yili"));
        Assert.Equal(5d, ReadValueFor(summary, "Rapor Ayi"));
        Assert.Equal(31d, ReadValueFor(summary, "Tesisin Aylik Acik Oldugu Gun Sayisi"));
        Assert.Equal(40d, ReadValueFor(summary, "TCMB EUR/TRY Doviz Satis Kuru"));
        Assert.Equal(10_000d, ReadValueFor(summary, "Toplam Net Oda Geliri (TRY)"));
        Assert.Equal(5d, ReadValueFor(summary, "Toplam Oda-Gece"));
        Assert.Equal(50d, ReadValueFor(summary, "Aylik Ortalama Oda Fiyati (EUR)"));
    }

    [Fact]
    public async Task ExportAsync_WritesNationalityRowsAndTotalsRow()
    {
        var report = BuildReport(out _);
        await using var file = new TempFile();

        await _exportService.ExportAsync(report, file.Path, CancellationToken.None);

        using var workbook = new XLWorkbook(file.Path);
        var matrix = workbook.Worksheet(ExcelExportService.MatrixSheetName);

        Assert.Equal("Konuk Ulkesi", matrix.Cell(1, 1).GetString());
        Assert.Equal("Ortalama Oda Fiyati (EUR)", matrix.Cell(1, 8).GetString());

        // Rows are alphabetical: Germany then Turkiye.
        Assert.Equal("Germany", matrix.Cell(2, 1).GetString());
        Assert.Equal("Turkiye", matrix.Cell(3, 1).GetString());

        // Totals row follows the two nationality rows.
        var totalsRow = matrix.Cell(4, 1);
        Assert.Equal(ExcelExportService.TotalsRowLabel, totalsRow.GetString());

        // Total entrants weekday = Turkiye(2) + Germany(0); weekend = Germany(1).
        Assert.Equal(2d, matrix.Cell(4, 2).GetValue<double>());
        Assert.Equal(1d, matrix.Cell(4, 3).GetValue<double>());
        // Total room-nights = 5 split across the columns.
        Assert.Equal(5d, matrix.Cell(4, 6).GetValue<double>() + matrix.Cell(4, 7).GetValue<double>());
        // Facility average repeated on the totals row.
        Assert.Equal(50d, matrix.Cell(4, 8).GetValue<double>());
    }

    [Fact]
    public async Task ExportAsync_FreezesMatrixHeaderRow()
    {
        var report = BuildReport(out _);
        await using var file = new TempFile();

        await _exportService.ExportAsync(report, file.Path, CancellationToken.None);

        using var workbook = new XLWorkbook(file.Path);
        var matrix = workbook.Worksheet(ExcelExportService.MatrixSheetName);

        Assert.Equal(1, matrix.SheetView.SplitRow);
    }

    [Fact]
    public async Task ExportAsync_OmitsWarningsSheetWhenReportIsClean()
    {
        var report = BuildReport(out _);
        await using var file = new TempFile();

        await _exportService.ExportAsync(report, file.Path, CancellationToken.None);

        using var workbook = new XLWorkbook(file.Path);
        Assert.False(workbook.Worksheets.Contains(ExcelExportService.WarningsSheetName));
    }

    [Fact]
    public async Task ExportAsync_WritesWarningsSheetWhenMessagesExist()
    {
        // A duplicate reservation id produces warnings that flow into the report.
        var calculation = new TgaReportCalculator().Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 2), "101", 1, reservationId: "R-1"),
                new GuestStay("Turkiye", new DateOnly(2026, 5, 3), new DateOnly(2026, 5, 4), "102", 1, reservationId: "R-1")
            ]);
        var report = new TgaFinancialCalculator().CreateMonthlyReport(
            calculation,
            new FinancialInputs(31, 1_000m, new CurrencyRate("EUR", 40m, new DateOnly(2026, 5, 29), "TCMB")));

        await using var file = new TempFile();
        await _exportService.ExportAsync(report, file.Path, CancellationToken.None);

        using var workbook = new XLWorkbook(file.Path);
        Assert.True(workbook.Worksheets.Contains(ExcelExportService.WarningsSheetName));

        var warnings = workbook.Worksheet(ExcelExportService.WarningsSheetName);
        Assert.Equal("Tur", warnings.Cell(1, 1).GetString());
        Assert.Contains(
            warnings.CellsUsed(),
            cell => cell.GetString() == "PossibleDuplicateReservation");
    }

    private static MonthlyReport BuildReport(out CalculationResult calculation)
    {
        calculation = new TgaReportCalculator().Calculate(
            new ReportingMonth(2026, 5),
            [
                new GuestStay("Turkiye", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 4), "101", 2),
                new GuestStay("Germany", new DateOnly(2026, 5, 2), new DateOnly(2026, 5, 4), "102", 1)
            ]);

        return new TgaFinancialCalculator().CreateMonthlyReport(
            calculation,
            new FinancialInputs(31, 10_000m, new CurrencyRate("EUR", 40m, new DateOnly(2026, 5, 29), "TCMB")));
    }

    private static double ReadValueFor(IXLWorksheet sheet, string label)
    {
        var labelCell = sheet.CellsUsed().First(cell => cell.GetString() == label);
        return sheet.Cell(labelCell.Address.RowNumber, 2).GetValue<double>();
    }

    private sealed class TempFile : IAsyncDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"nezihotel-export-{Guid.NewGuid():N}.xlsx");

        public ValueTask DisposeAsync()
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }

            return ValueTask.CompletedTask;
        }
    }
}
