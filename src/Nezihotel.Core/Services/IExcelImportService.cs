using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public interface IExcelImportService
{
    Task<ImportResult> ImportAsync(string filePath, ReportingMonth reportingMonth, CancellationToken cancellationToken);
}
