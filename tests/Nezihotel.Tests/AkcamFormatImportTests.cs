using ClosedXML.Excel;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;


public sealed class AkcamFormatImportTests
{
    [Fact]
    public async Task Import_RealAkcamLayout_DetectsColumnsMapsNationalityAndDedupsRooms()
    {
        var month = new ReportingMonth(2026, 5);
        var path = WriteAkcamWorkbook();

        try
        {
            var import = await new ExcelImportService().ImportAsync(path, month, CancellationToken.None);

            Assert.False(import.HasErrors);
            Assert.NotNull(import.ColumnMap.NationalityColumn);
            Assert.NotNull(import.ColumnMap.CheckInDateColumn);
            Assert.NotNull(import.ColumnMap.CheckOutDateColumn);
            Assert.NotNull(import.ColumnMap.RoomNumberColumn);
            Assert.Equal(6, import.AcceptedRows);
            Assert.Equal(ImportRowGranularity.GuestLevel, import.RowGranularity);

            var calc = new TgaReportCalculator().Calculate(month, import.Stays);
            var report = new TgaFinancialCalculator().CreateMonthlyReport(
                calc,
                new FinancialInputs(31, 30_000m, new CurrencyRate("EUR", 40m, new DateOnly(2026, 5, 29), "TCMB")));

            Assert.Contains(report.NationalityMetrics, m => m.Nationality == "ROU");
            Assert.Contains(report.NationalityMetrics, m => m.Nationality == "DZA");
            Assert.Contains(report.NationalityMetrics, m => m.Nationality == "EGY");

            var romania = report.NationalityMetrics.Single(m => m.Nationality == "ROU");
            Assert.Equal(2, romania.TotalEntrants);
            Assert.Equal(6, romania.TotalPersonNights);
            Assert.Equal(3, romania.TotalRoomNights);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteAkcamWorkbook()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nezihotel-akcam-{Guid.NewGuid():N}.xlsx");

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Sheet1");

        // Row 1: report title band (must be ignored by header detection).
        sheet.Cell(1, 8).Value = "Gelen Misafirler";
        sheet.Cell(1, 9).Value = "01/05/2026 - 31/05/2026";

        // Row 2: real Akcam header row.
        string[] headers =
        [
            "Oda", "Adi / Soyadi", "Baba Adi", "Ana Adi", "TCK No",
            "G. Tarihi", "A. Tarihi", "Uyr.", "E/K", "D. Tarihi", "KTur", "K. Seri No"
        ];
        for (var c = 0; c < headers.Length; c++)
        {
            sheet.Cell(2, c + 1).Value = headers[c];
        }

        // Guest-level rows. Dates as day-first text to exercise robust parsing.
        var rows = new[]
        {
            // Oda, Ad, Baba, Ana, TCK, Giris, Ayrilis, Uyr, E/K, Dogum, KTur, KSeri
            new object[] { "A-1", "VASILE ION ION", ",,,", ",,,", "", "01/05/2026", "04/05/2026", "ROU", "E", "01/12/1970", "A", "MH743889" },
            new object[] { "A-1", "MEDALIA ION", ",,,", ",,,", "", "01/05/2026", "04/05/2026", "ROU", "K", "20/02/1972", "K", "062110446" },
            new object[] { "204", "MIRSADA IBRAHIMOVIC", ",,,", ",,,", "", "01/05/2026", "02/05/2026", "SCG", "K", "29/11/1967", "P", "019142284" },
            new object[] { "603", "MOTHANA BENMORSLI", ",,,", ",,,", "", "01/05/2026", "02/05/2026", "DZA", "E", "21/04/1994", "P", "319025391" },
            new object[] { "605", "NISRIN BELGHALEM", ",,,", ",,,", "", "01/05/2026", "02/05/2026", "DZA", "K", "29/08/2000", "P", "312887341" },
            new object[] { "202", "RAFIKA BOUALEM", ",,,", ",,,", "", "01/05/2026", "02/05/2026", "EGY", "K", "07/11/1976", "A", "A39587833" }
        };

        for (var r = 0; r < rows.Length; r++)
        {
            var data = rows[r];
            for (var c = 0; c < data.Length; c++)
            {
                sheet.Cell(r + 3, c + 1).Value = data[c].ToString();
            }
        }

        workbook.SaveAs(path);
        return path;
    }
}
