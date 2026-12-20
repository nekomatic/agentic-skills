using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vogen;

namespace Example.Data.StjMemoryPackAot;

[ValueObject<Guid>(conversions: Conversions.SystemTextJson | Conversions.EfCoreValueConverter)]
internal readonly partial struct OrderId
{
    private static Validation Validate(Guid value) =>
        value == Guid.Empty ? Validation.Invalid("OrderId cannot be empty.") : Validation.Ok;
}

internal sealed record OrderDto(OrderId Id, string Sku, int Quantity, decimal Total);

internal sealed record CreateOrderRequest(string Sku, int Quantity);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
internal sealed record ExternalWebhookEnvelope(string EventId, string Kind);

[JsonPolymorphic(
    TypeDiscriminatorPropertyName = "kind",
    UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(PaymentSettled), "payment_settled")]
[JsonDerivedType(typeof(PaymentFailed), "payment_failed")]
internal abstract record PaymentEvent(Guid EventId, DateTimeOffset OccurredAt);

internal sealed record PaymentSettled(Guid EventId, DateTimeOffset OccurredAt, decimal Amount)
    : PaymentEvent(EventId, OccurredAt);

internal sealed record PaymentFailed(Guid EventId, DateTimeOffset OccurredAt, string Reason)
    : PaymentEvent(EventId, OccurredAt);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OrderId))]
[JsonSerializable(typeof(OrderDto))]
[JsonSerializable(typeof(IReadOnlyList<OrderDto>))]
[JsonSerializable(typeof(CreateOrderRequest))]
[JsonSerializable(typeof(ExternalWebhookEnvelope))]
[JsonSerializable(typeof(PaymentEvent))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
