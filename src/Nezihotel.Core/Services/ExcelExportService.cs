using ClosedXML.Excel;
using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

/// <summary>Builds the TGA-format Excel output workbook.</summary>
public sealed class ExcelExportService : IExcelExportService
{
    public const string SummarySheetName = "Ozet";
    public const string MatrixSheetName = "TGA Matrisi";
    public const string WarningsSheetName = "Uyarilar";

    public const string TotalsRowLabel = "TOPLAM";

    private const string IntegerFormat = "#,##0";
    private const string MoneyFormat = "#,##0.00";
    private const string RateFormat = "#,##0.0000";
    private const string DateFormat = "yyyy-mm-dd";

    private static readonly string[] MatrixHeaders =
    [
        "Konuk Ulkesi",
        "Giris (Hafta Ici)",
        "Giris (Hafta Sonu)",
        "Geceleme (Hafta Ici)",
        "Geceleme (Hafta Sonu)",
        "Oda-Gece (Hafta Ici)",
        "Oda-Gece (Hafta Sonu)",
        "Ortalama Oda Fiyati (EUR)"
    ];

    public Task ExportAsync(MonthlyReport report, string filePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var workbook = new XLWorkbook();

            BuildSummarySheet(workbook, report);
            BuildMatrixSheet(workbook, report);
            BuildWarningsSheet(workbook, report);

            cancellationToken.ThrowIfCancellationRequested();
            workbook.SaveAs(filePath);
        }, cancellationToken);
    }

    private static void BuildSummarySheet(XLWorkbook workbook, MonthlyReport report)
    {
        var sheet = workbook.Worksheets.Add(SummarySheetName);

        sheet.Cell(1, 1).Value = "Nezihotel TGA Aylik Rapor Ozeti";
        sheet.Range(1, 1, 1, 2).Merge();
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;

        var fields = new (string Label, XLCellValue Value, string? Format)[]
        {
            ("Rapor Yili", report.ReportingMonth.Year, "0"),
            ("Rapor Ayi", report.ReportingMonth.Month, "0"),
            ("Tesisin Aylik Acik Oldugu Gun Sayisi", report.FacilityOpenDays, IntegerFormat),
            ("TCMB EUR/TRY Doviz Satis Kuru", report.CurrencyRate.ForexSellingRate, RateFormat),
            ("Kur Tarihi", report.CurrencyRate.RateDate.ToDateTime(TimeOnly.MinValue), DateFormat),
            ("Kur Kaynagi", report.CurrencyRate.Source, null),
            ("Toplam Net Oda Geliri (TRY)", report.TotalNetRoomRevenueTry, MoneyFormat),
            ("Toplam Oda-Gece", report.FinancialSummary.TotalRoomNights, IntegerFormat),
            ("Toplam Oda Geliri (EUR)", report.FinancialSummary.TotalRoomRevenueEur, MoneyFormat),
            ("Aylik Ortalama Oda Fiyati (EUR)", report.FinancialSummary.AverageRoomPriceEur, MoneyFormat),
            ("Toplam Giris Yapan Misafir", report.NationalityMetrics.Sum(metric => metric.TotalEntrants), IntegerFormat),
            ("Toplam Geceleme", report.NationalityMetrics.Sum(metric => metric.TotalPersonNights), IntegerFormat),
            ("Milliyet Satiri Sayisi", report.NationalityMetrics.Count, IntegerFormat)
        };

        var row = 3;
        foreach (var (label, value, format) in fields)
        {
            sheet.Cell(row, 1).Value = label;
            sheet.Cell(row, 1).Style.Font.Bold = true;

            var valueCell = sheet.Cell(row, 2);
            valueCell.Value = value;
            if (format is not null)
            {
                valueCell.Style.NumberFormat.Format = format;
            }

            row++;
        }

        sheet.Columns(1, 2).AdjustToContents();
    }

    private static void BuildMatrixSheet(XLWorkbook workbook, MonthlyReport report)
    {
        var sheet = workbook.Worksheets.Add(MatrixSheetName);

        for (var column = 0; column < MatrixHeaders.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1);
            cell.Value = MatrixHeaders[column];
            cell.Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var metric in report.NationalityMetrics)
        {
            WriteMatrixRow(
                sheet,
                row,
                metric.Nationality,
                metric.EntrantsWeekday,
                metric.EntrantsWeekend,
                metric.PersonNightsWeekday,
                metric.PersonNightsWeekend,
                metric.RoomNightsWeekday,
                metric.RoomNightsWeekend,
                metric.AverageRoomPriceEur);
            row++;
        }

        WriteTotalsRow(sheet, row, report);

        sheet.SheetView.FreezeRows(1);
        sheet.Columns(1, MatrixHeaders.Length).AdjustToContents();
    }

    private static void WriteMatrixRow(
        IXLWorksheet sheet,
        int row,
        string nationality,
        int entrantsWeekday,
        int entrantsWeekend,
        int personNightsWeekday,
        int personNightsWeekend,
        int roomNightsWeekday,
        int roomNightsWeekend,
        decimal averageRoomPriceEur)
    {
        sheet.Cell(row, 1).Value = nationality;
        SetCount(sheet.Cell(row, 2), entrantsWeekday);
        SetCount(sheet.Cell(row, 3), entrantsWeekend);
        SetCount(sheet.Cell(row, 4), personNightsWeekday);
        SetCount(sheet.Cell(row, 5), personNightsWeekend);
        SetCount(sheet.Cell(row, 6), roomNightsWeekday);
        SetCount(sheet.Cell(row, 7), roomNightsWeekend);

        var priceCell = sheet.Cell(row, 8);
        priceCell.Value = averageRoomPriceEur;
        priceCell.Style.NumberFormat.Format = MoneyFormat;
    }

    private static void WriteTotalsRow(IXLWorksheet sheet, int row, MonthlyReport report)
    {
        var metrics = report.NationalityMetrics;

        WriteMatrixRow(
            sheet,
            row,
            TotalsRowLabel,
            metrics.Sum(metric => metric.EntrantsWeekday),
            metrics.Sum(metric => metric.EntrantsWeekend),
            metrics.Sum(metric => metric.PersonNightsWeekday),
            metrics.Sum(metric => metric.PersonNightsWeekend),
            metrics.Sum(metric => metric.RoomNightsWeekday),
            metrics.Sum(metric => metric.RoomNightsWeekend),
            report.FinancialSummary.AverageRoomPriceEur);

        sheet.Row(row).Style.Font.Bold = true;
    }

    private static void SetCount(IXLCell cell, int value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = IntegerFormat;
    }

    private static void BuildWarningsSheet(XLWorkbook workbook, MonthlyReport report)
    {
        var messages = report.Messages
            .Where(message => message.Severity != ValidationSeverity.Info)
            .ToList();

        if (messages.Count == 0)
        {
            return;
        }

        var sheet = workbook.Worksheets.Add(WarningsSheetName);

        string[] headers = ["Tur", "Kod", "Satir", "Mesaj"];
        for (var column = 0; column < headers.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1);
            cell.Value = headers[column];
            cell.Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var message in messages)
        {
            sheet.Cell(row, 1).Value = TranslateSeverity(message.Severity);
            sheet.Cell(row, 2).Value = message.Code;

            var rowCell = sheet.Cell(row, 3);
            if (message.SourceRowNumber.HasValue)
            {
                rowCell.Value = message.SourceRowNumber.Value;
                rowCell.Style.NumberFormat.Format = IntegerFormat;
            }

            sheet.Cell(row, 4).Value = message.Message;
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns(1, headers.Length).AdjustToContents();
    }

    private static string TranslateSeverity(ValidationSeverity severity)
    {
        return severity switch
        {
            ValidationSeverity.Error => "Hata",
            ValidationSeverity.Warning => "Uyari",
            _ => "Bilgi"
        };
    }
}
