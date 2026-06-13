namespace Nezihotel.Core.Models;

public sealed record ValidationMessage(
    string Code,
    string Message,
    ValidationSeverity Severity,
    int? SourceRowNumber = null);

public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}
