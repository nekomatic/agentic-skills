// Original .NET 8--10 MIT illustration.
// Strongly typed SignalR hub enforcing [Authorize], tenant claim checks, keyed DI, and bounded streams.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace Example.Realtime.SignalR;

internal interface IAlertFeed
{
    IAsyncEnumerable<AlertPayload> ReadForTenantAsync(string tenantId, CancellationToken ct);
}

internal interface IAlertAuditSink
{
    ValueTask RecordAsync(string actorId, AlertPayload alert, CancellationToken ct);
}

[Authorize]
internal sealed class NotificationHub(
    IAlertFeed feed,
    [FromKeyedServices("audit")] IAlertAuditSink auditSink)
    : Hub<INotificationReceiver>, INotificationHub
{
    private const int MaxUploadItems = 500;
    private const int MaxSummaryLength = 512;

    public async Task JoinTenantAsync(string tenantId)
    {
        var verifiedTenant = EnsureTenantAccess(tenantId);
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            $"tenant:{verifiedTenant}",
            Context.ConnectionAborted);
    }

    public async Task PublishAlertAsync(string tenantId, AlertPayload alert)
    {
        var verifiedTenant = EnsureTenantAccess(tenantId);
        if (string.IsNullOrWhiteSpace(alert.Summary) || alert.Summary.Length > MaxSummaryLength)
        {
            throw new HubException("Alert summary rejected.");
        }

        var actor = Context.UserIdentifier ?? "unknown";
        await auditSink.RecordAsync(actor, alert, Context.ConnectionAborted);
        await Clients.Group($"tenant:{verifiedTenant}").ReceiveAlertAsync(alert);
    }

    public async IAsyncEnumerable<AlertPayload> StreamAlertsAsync(
        string tenantId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var verifiedTenant = EnsureTenantAccess(tenantId);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, Context.ConnectionAborted);
        await foreach (var alert in feed.ReadForTenantAsync(verifiedTenant, linked.Token))
        {
            yield return alert;
        }
    }

    public async Task UploadAlertsAsync(ChannelReader<AlertPayload> stream)
    {
        var actor = Context.UserIdentifier ?? "unknown";
        var count = 0;
        while (await stream.WaitToReadAsync(Context.ConnectionAborted))
        {
            while (stream.TryRead(out var item))
            {
                if (++count > MaxUploadItems)
                {
                    throw new HubException("Stream item limit exceeded.");
                }

                await auditSink.RecordAsync(actor, item, Context.ConnectionAborted);
            }
        }
    }

    private string EnsureTenantAccess(string requestedTenantId)
    {
        var callerTenant = Context.User?.FindFirst("tenant_id")?.Value;
        if (string.IsNullOrWhiteSpace(callerTenant) ||
            !string.Equals(callerTenant, requestedTenantId, StringComparison.Ordinal))
        {
            throw new HubException("Forbidden tenant group.");
        }

        return callerTenant;
    }
}
