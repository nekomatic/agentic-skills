// Original .NET 8--10 MIT illustration.
// Shared SignalR contracts compliant with TypedSignalR.Client analyzer rules (TSRC001--TSRC008).

using System.Text.Json.Serialization;
using System.Threading.Channels;
using TypedSignalR.Client;

namespace Example.Realtime.SignalR;

public sealed record AlertPayload(
    string AlertId,
    string TenantId,
    string Severity,
    string Summary,
    DateTimeOffset RaisedAtUtc);

[JsonSerializable(typeof(AlertPayload))]
internal partial class AlertJsonContext : JsonSerializerContext { }

[Hub]
public interface INotificationHub
{
    Task JoinTenantAsync(string tenantId);
    Task PublishAlertAsync(string tenantId, AlertPayload alert);
    IAsyncEnumerable<AlertPayload> StreamAlertsAsync(string tenantId, CancellationToken ct);
    Task UploadAlertsAsync(ChannelReader<AlertPayload> stream);
}

[Receiver]
public interface INotificationReceiver
{
    Task ReceiveAlertAsync(AlertPayload alert);
}
