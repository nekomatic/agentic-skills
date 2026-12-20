// Original .NET 8--10 MIT illustration.
// Immutable SSE DTOs and System.Text.Json source-gen context.

using System.Text.Json.Serialization;

namespace Example.Realtime.Streaming;

internal sealed record OrderEventDto(string SequenceId, string OrderId, string Status);

[JsonSerializable(typeof(OrderEventDto))]
internal partial class EventsJsonContext : JsonSerializerContext { }

internal interface IOrderEventFeed
{
    IAsyncEnumerable<OrderEventDto> ReadFromAsync(string? lastEventId, CancellationToken ct);
}
