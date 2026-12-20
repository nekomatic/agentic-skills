// Original .NET 8--10 MIT illustration.
// Source-generated TypedSignalR.Client runner with AccessTokenProvider, jittered retry, and observer.

using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TypedSignalR.Client;

namespace Example.Realtime.SignalR;

internal sealed class AlertSessionObserver(
    ILogger<AlertSessionObserver> logger,
    Func<Task> rejoinGroupsAsync)
    : INotificationReceiver, IHubConnectionObserver
{
    public Task ReceiveAlertAsync(AlertPayload alert)
    {
        logger.LogInformation("Received alert {AlertId} ({Severity})", alert.AlertId, alert.Severity);
        return Task.CompletedTask;
    }

    public Task OnClosed(Exception? exception)
    {
        logger.LogWarning(exception, "SignalR connection closed.");
        return Task.CompletedTask;
    }

    public Task OnReconnecting(Exception? exception)
    {
        logger.LogInformation(exception, "SignalR reconnecting.");
        return Task.CompletedTask;
    }

    public async Task OnReconnected(string? connectionId)
    {
        logger.LogInformation("SignalR reconnected ({ConnectionId}); rejoining tenant groups.", connectionId);
        await rejoinGroupsAsync();
    }
}

internal sealed class JitteredRetryPolicy : IRetryPolicy
{
    private const int MaxRetries = 10;
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    public TimeSpan? NextRetryDelay(RetryContext retryContext)
    {
        if (retryContext.PreviousRetryCount >= MaxRetries)
        {
            return null;
        }

        var expSeconds = Math.Min(Math.Pow(2, retryContext.PreviousRetryCount), MaxDelay.TotalSeconds);
        var jitterMs = Random.Shared.Next(0, 1000);
        return TimeSpan.FromSeconds(expSeconds) + TimeSpan.FromMilliseconds(jitterMs);
    }
}

internal static class NotificationClientRunner
{
    public static async Task RunAsync(
        Uri hubUri,
        string tenantId,
        Func<Task<string?>> getFreshTokenAsync,
        ILogger<AlertSessionObserver> logger,
        CancellationToken ct)
    {
        await using var connection = new HubConnectionBuilder()
            .WithUrl(hubUri, options =>
            {
                options.AccessTokenProvider = getFreshTokenAsync;
            })
            .AddMessagePackProtocol()
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, AlertJsonContext.Default);
            })
            .WithAutomaticReconnect(new JitteredRetryPolicy())
            .Build();

        var proxy = connection.CreateHubProxy<INotificationHub>(ct);
        var observer = new AlertSessionObserver(logger, () => proxy.JoinTenantAsync(tenantId));
        using var subscription = connection.Register<INotificationReceiver>(observer);

        await connection.StartAsync(ct);
        await proxy.JoinTenantAsync(tenantId);

        var upload = Channel.CreateBounded<AlertPayload>(new BoundedChannelOptions(64)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

        var uploadTask = proxy.UploadAlertsAsync(upload.Reader);
        try
        {
            await upload.Writer.WriteAsync(
                new AlertPayload("a-1", tenantId, "info", "Client connected", DateTimeOffset.UtcNow),
                ct);
        }
        finally
        {
            upload.Writer.TryComplete();
        }

        await uploadTask;
    }
}
