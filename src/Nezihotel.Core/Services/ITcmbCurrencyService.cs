using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public interface ITcmbCurrencyService
{
    Task<CurrencyRate> GetEurTryForexSellingRateAsync(ReportingMonth reportingMonth, CancellationToken cancellationToken);
}
