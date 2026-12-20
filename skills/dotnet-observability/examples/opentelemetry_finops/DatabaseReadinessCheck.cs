using Microsoft.Extensions.Diagnostics.HealthChecks;

internal interface IDbPing
{
    Task PingAsync(CancellationToken cancellationToken);
}

internal sealed class DatabaseReadinessCheck(IDbPing ping) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(2));

        try
        {
            await ping.PingAsync(timeoutCts.Token).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Database ping timed out.");
        }
        catch (Exception)
        {
            // Never return raw connection strings, hostnames, or exception messages.
            return HealthCheckResult.Unhealthy("Database unavailable.");
        }
    }
}
