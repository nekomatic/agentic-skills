// MIT License - Original .NET 9 Native AOT-safe NATS serializer skeleton
using System.Text.Json.Serialization;
using NATS.Client.Core;
using NATS.Client.Serializers.Json;

namespace Contoso.Messaging.Nats;

public sealed record OrderEvent(Guid OrderId, string EventType, DateTimeOffset OccurredAt);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OrderEvent))]
internal sealed partial class OrderJsonContext : JsonSerializerContext;

internal static class OrderEventSerializer
{
    public static INatsSerializer<OrderEvent> Create() =>
        new NatsJsonContextSerializer<OrderEvent>(OrderJsonContext.Default);
}
