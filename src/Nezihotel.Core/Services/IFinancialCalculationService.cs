using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public interface IFinancialCalculationService
{
    MonthlyReport CreateMonthlyReport(CalculationResult calculationResult, FinancialInputs financialInputs);
}
