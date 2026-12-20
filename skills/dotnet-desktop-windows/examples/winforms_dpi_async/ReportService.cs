// MIT License - Immutable DTO and internal sealed service for WinForms async example.
namespace Example.WinFormsDpiAsync;

internal sealed record ReportSummary(string Title, int LineCount, DateTimeOffset CreatedAt);

internal interface IReportService
{
    Task<ReportSummary> GenerateAsync(CancellationToken ct);
}

internal sealed class ReportService : IReportService
{
    public async Task<ReportSummary> GenerateAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(150), ct).ConfigureAwait(false);
        return new ReportSummary("Daily Operations", 128, DateTimeOffset.UtcNow);
    }
}
