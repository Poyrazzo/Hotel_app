using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public interface IReportCalculationService
{
    CalculationResult Calculate(ReportingMonth reportingMonth, IEnumerable<GuestStay> stays);
}
