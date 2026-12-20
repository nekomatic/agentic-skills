using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace FastEndpointsSlice;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(CreateOrderRequest))]
[JsonSerializable(typeof(CreateOrderResponse))]
[JsonSerializable(typeof(ProblemDetails))]
internal partial class OrdersSerializerContext : JsonSerializerContext;
