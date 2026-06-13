namespace Nezihotel.Core.Models;

public sealed record CalculationResult(
    ReportingMonth ReportingMonth,
    IReadOnlyList<NationalityMetric> NationalityMetrics,
    IReadOnlyList<ValidationMessage> Messages,
    int SourceStayCount,
    int AcceptedStayCount,
    int SkippedStayCount)
{
    public bool HasErrors => Messages.Any(message => message.Severity == ValidationSeverity.Error);

    public int TotalEntrants => NationalityMetrics.Sum(metric => metric.TotalEntrants);

    public int TotalPersonNights => NationalityMetrics.Sum(metric => metric.TotalPersonNights);

    public int TotalRoomNights => NationalityMetrics.Sum(metric => metric.TotalRoomNights);
}
