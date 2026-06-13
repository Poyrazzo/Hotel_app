using System.Diagnostics;
using ClosedXML.Excel;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class PerformanceTests
{
    private const int RowCount = 10_000;
    private const long MaxProcessingMilliseconds = 5_000;

    [Fact]
    public async Task ImportCalculateAndExport_TenThousandRows_CompletesUnderFiveSeconds()
    {
        var reportingMonth = new ReportingMonth(2026, 5);
        var workbookPath = WriteSourceWorkbook(reportingMonth);
        var exportPath = Path.Combine(Path.GetTempPath(), $"nezihotel-perf-out-{Guid.NewGuid():N}.xlsx");

        try
        {
            var importService = new ExcelImportService();
            var reportCalculator = new TgaReportCalculator();
            var financialCalculator = new TgaFinancialCalculator();
            var exportService = new ExcelExportService();

            // Time only the processing pipeline (import + calculate + financial + export),
            // not the test's own source-workbook generation.
            var stopwatch = Stopwatch.StartNew();

            var import = await importService.ImportAsync(workbookPath, reportingMonth, CancellationToken.None);
            var calculation = reportCalculator.Calculate(reportingMonth, import.Stays);
            var report = financialCalculator.CreateMonthlyReport(
                calculation,
                new FinancialInputs(31, 500_000m, new CurrencyRate("EUR", 40m, new DateOnly(2026, 5, 29), "TCMB")));
            await exportService.ExportAsync(report, exportPath, CancellationToken.None);

            stopwatch.Stop();

            Assert.False(import.HasErrors);
            Assert.Equal(RowCount, import.AcceptedRows);
            Assert.True(report.FinancialSummary.TotalRoomNights > 0);
            Assert.True(
                stopwatch.ElapsedMilliseconds < MaxProcessingMilliseconds,
                $"Processing {RowCount} rows took {stopwatch.ElapsedMilliseconds} ms, expected under {MaxProcessingMilliseconds} ms.");
        }
        finally
        {
            File.Delete(workbookPath);
            if (File.Exists(exportPath))
            {
                File.Delete(exportPath);
            }
        }
    }

    private static string WriteSourceWorkbook(ReportingMonth reportingMonth)
    {
        var path = Path.Combine(Path.GetTempPath(), $"nezihotel-perf-src-{Guid.NewGuid():N}.xlsx");

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Akcam");
        sheet.Cell(1, 1).Value = "Uyruk";
        sheet.Cell(1, 2).Value = "Giris Tarihi";
        sheet.Cell(1, 3).Value = "Cikis Tarihi";
        sheet.Cell(1, 4).Value = "Oda No";
        sheet.Cell(1, 5).Value = "Kisi";

        string[] nationalities = ["Turkiye", "Germany", "United Kingdom", "Russia", "Netherlands"];
        var checkIn = reportingMonth.StartDate.ToDateTime(TimeOnly.MinValue);

        for (var i = 0; i < RowCount; i++)
        {
            var row = i + 2;
            var arrival = checkIn.AddDays(i % 25);
            sheet.Cell(row, 1).Value = nationalities[i % nationalities.Length];
            sheet.Cell(row, 2).Value = arrival;
            sheet.Cell(row, 3).Value = arrival.AddDays(2);
            sheet.Cell(row, 4).Value = $"R{i % 200:D3}";
            sheet.Cell(row, 5).Value = (i % 3) + 1;
        }

        workbook.SaveAs(path);
        return path;
    }
}
