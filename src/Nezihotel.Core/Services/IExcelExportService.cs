using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public interface IExcelExportService
{
    Task ExportAsync(MonthlyReport report, string filePath, CancellationToken cancellationToken);
}
