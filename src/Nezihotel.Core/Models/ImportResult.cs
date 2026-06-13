namespace Nezihotel.Core.Models;

public sealed record ImportResult(
    string SourceFilePath,
    int TotalRows,
    int AcceptedRows,
    int SkippedRows,
    IReadOnlyList<GuestStay> Stays,
    ImportColumnMap ColumnMap,
    ImportRowGranularity RowGranularity,
    IReadOnlyList<ValidationMessage> Messages)
{
    public bool HasErrors => Messages.Any(message => message.Severity == ValidationSeverity.Error);
}
