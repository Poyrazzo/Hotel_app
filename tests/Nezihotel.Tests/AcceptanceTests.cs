using ClosedXML.Excel;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;


public sealed class AcceptanceTests
{
    private static readonly SampleRow[] SampleRows =
    [
        new("Turkiye", "2026-05-01", "2026-05-03", "101", 2, "Check-in"),
        new("Germany", "2026-05-02", "2026-05-04", "102", 1, "Check-out"),
        new("Turkiye", "2026-05-04", "2026-05-06", "101", 1, "Konakliyor"),
        new("Germany", "2026-05-10", "2026-05-12", "201", 1, "Check-in"),
        new("Germany", "2026-05-10", "2026-05-12", "201", 1, "Check-in"),
        new("Turkiye", "2026-05-15", "2026-05-17", "105", 1, "Iptal"),
        new("Russia",  "2026-06-05", "2026-06-07", "106", 1, "Check-in")
    ];

    [Fact]
    public async Task EndToEnd_SanitizedMonth_MatchesHandCalculatedTotals()
    {
        var month = new ReportingMonth(2026, 5);
        var sourcePath = WriteWorkbook(SampleRows);
        var exportPath = TempXlsx("acc-out");

        try
        {
            var import = await new ExcelImportService().ImportAsync(sourcePath, month, CancellationToken.None);
            Assert.False(import.HasErrors);
            Assert.Equal(5, import.AcceptedRows);   // 7 rows minus cancelled and outside-month
            Assert.Equal(2, import.SkippedRows);

            var calc = new TgaReportCalculator().Calculate(month, import.Stays);
            var report = new TgaFinancialCalculator().CreateMonthlyReport(
                calc,
                new FinancialInputs(31, 16_000m, new CurrencyRate("EUR", 40m, new DateOnly(2026, 5, 29), "TCMB")));

            Assert.False(report.HasErrors);

            var turkiye = report.NationalityMetrics.Single(m => m.Nationality == "Turkiye");
            Assert.Equal(3, turkiye.EntrantsWeekday);
            Assert.Equal(0, turkiye.EntrantsWeekend);
            Assert.Equal(4, turkiye.PersonNightsWeekday);
            Assert.Equal(2, turkiye.PersonNightsWeekend);
            Assert.Equal(3, turkiye.RoomNightsWeekday);
            Assert.Equal(1, turkiye.RoomNightsWeekend);

            var germany = report.NationalityMetrics.Single(m => m.Nationality == "Germany");
            Assert.Equal(0, germany.EntrantsWeekday);
            Assert.Equal(3, germany.EntrantsWeekend);
            Assert.Equal(2, germany.PersonNightsWeekday);
            Assert.Equal(4, germany.PersonNightsWeekend);
            Assert.Equal(1, germany.RoomNightsWeekday);
            Assert.Equal(3, germany.RoomNightsWeekend);

            Assert.Equal(6, report.NationalityMetrics.Sum(m => m.TotalEntrants));
            Assert.Equal(12, report.NationalityMetrics.Sum(m => m.TotalPersonNights));
            Assert.Equal(8, report.FinancialSummary.TotalRoomNights);
            Assert.Equal(50m, report.FinancialSummary.AverageRoomPriceEur);

            // Export and read the matrix totals row back.
            await new ExcelExportService().ExportAsync(report, exportPath, CancellationToken.None);
            using var workbook = new XLWorkbook(exportPath);
            var matrix = workbook.Worksheet(ExcelExportService.MatrixSheetName);
            var totalsRow = matrix.RowsUsed().Single(r => r.Cell(1).GetString() == ExcelExportService.TotalsRowLabel);
            Assert.Equal(8d, totalsRow.Cell(6).GetValue<double>() + totalsRow.Cell(7).GetValue<double>());
            Assert.Equal(50d, totalsRow.Cell(8).GetValue<double>());
        }
        finally
        {
            File.Delete(sourcePath);
            if (File.Exists(exportPath))
            {
                File.Delete(exportPath);
            }
        }
    }

    [Fact]
    public async Task Backfill_EveryMonthFromJan2025ToApr2026_ProcessesWithManualRate()
    {
        var importService = new ExcelImportService();
        var reportCalculator = new TgaReportCalculator();
        var financialCalculator = new TgaFinancialCalculator();
        var exportService = new ExcelExportService();

        var month = new ReportingMonth(2025, 1);
        var end = new ReportingMonth(2026, 4);

        while (true)
        {
            var firstDay = month.StartDate;
            var rows = new[]
            {
                new SampleRow(
                    "Turkiye",
                    firstDay.ToString("yyyy-MM-dd"),
                    firstDay.AddDays(2).ToString("yyyy-MM-dd"),
                    "101",
                    2,
                    "Check-in")
            };

            var sourcePath = WriteWorkbook(rows);
            var exportPath = TempXlsx($"backfill-{month}");
            try
            {
                var import = await importService.ImportAsync(sourcePath, month, CancellationToken.None);
                Assert.False(import.HasErrors, $"Import failed for {month}.");

                var calc = reportCalculator.Calculate(month, import.Stays);

                // Offline path: manual rate for the last business day of the month.
                var rate = TcmbCurrencyService.CreateManualEurTryRate(
                    40m,
                    TcmbCurrencyService.GetLastBusinessDayOfMonth(month));
                var report = financialCalculator.CreateMonthlyReport(
                    calc,
                    new FinancialInputs(month.DaysInMonth, 5_000m, rate));

                Assert.False(report.HasErrors, $"Report had errors for {month}.");
                Assert.True(report.FinancialSummary.TotalRoomNights > 0, $"No room-nights for {month}.");

                await exportService.ExportAsync(report, exportPath, CancellationToken.None);
                Assert.True(File.Exists(exportPath), $"Export missing for {month}.");
            }
            finally
            {
                File.Delete(sourcePath);
                if (File.Exists(exportPath))
                {
                    File.Delete(exportPath);
                }
            }

            if (month.Year == end.Year && month.Month == end.Month)
            {
                break;
            }

            var next = month.StartDate.AddMonths(1);
            month = new ReportingMonth(next.Year, next.Month);
        }
    }

    private static string WriteWorkbook(IReadOnlyList<SampleRow> rows)
    {
        var path = TempXlsx("acc-src");

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Akcam");
        sheet.Cell(1, 1).Value = "Uyruk";
        sheet.Cell(1, 2).Value = "Giris Tarihi";
        sheet.Cell(1, 3).Value = "Cikis Tarihi";
        sheet.Cell(1, 4).Value = "Oda No";
        sheet.Cell(1, 5).Value = "Kisi";
        sheet.Cell(1, 6).Value = "Durum";

        for (var i = 0; i < rows.Count; i++)
        {
            var row = i + 2;
            var data = rows[i];
            sheet.Cell(row, 1).Value = data.Nationality;
            sheet.Cell(row, 2).Value = DateTime.Parse(data.CheckIn);
            sheet.Cell(row, 3).Value = DateTime.Parse(data.CheckOut);
            sheet.Cell(row, 4).Value = data.Room;
            sheet.Cell(row, 5).Value = data.Guests;
            sheet.Cell(row, 6).Value = data.Status;
        }

        workbook.SaveAs(path);
        return path;
    }

    private static string TempXlsx(string prefix)
    {
        return Path.Combine(Path.GetTempPath(), $"nezihotel-{prefix}-{Guid.NewGuid():N}.xlsx");
    }

    private sealed record SampleRow(
        string Nationality,
        string CheckIn,
        string CheckOut,
        string Room,
        int Guests,
        string Status);
}
