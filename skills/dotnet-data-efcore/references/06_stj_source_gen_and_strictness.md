# 06. System.Text.Json Source-Gen, Dual Options & Strictness (.NET 8--10)

`System.Text.Json` is the default JSON serializer for `.NET 8--10` APIs and
clients. Native AOT safety requires compile-time `JsonSerializerContext`
metadata, and security requires aligning both ASP.NET Core JSON pipelines with
strict parsing limits.

## Complete `JsonSerializerContext` (Server + Client)

Declare every root DTO, collection wrapper, SSE payload, `ProblemDetails`, and
`HttpValidationProblemDetails` type explicitly so zero runtime reflection occurs.

```csharp
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

internal sealed record OrderDto(Guid Id, string Sku, int Quantity, decimal Total);
internal sealed record CreateOrderRequest(string Sku, int Quantity);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OrderDto))]
[JsonSerializable(typeof(IReadOnlyList<OrderDto>))]
[JsonSerializable(typeof(CreateOrderRequest))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
```

On typed `HttpClient` callers, always pass the generated `JsonTypeInfo<T>`
overload (`GetFromJsonAsync(url, AppJsonContext.Default.OrderDto, ct)`) instead
of reflection-based `GetFromJsonAsync<T>(url, ct)`.

## Dual `JsonOptions` Alignment

ASP.NET Core maintains **two independent** `JsonSerializerOptions` objects:
- Minimal APIs / `TypedResults` / OpenAPI: `Microsoft.AspNetCore.Http.Json.JsonOptions`
- MVC Controllers / Formatters: `Microsoft.AspNetCore.Mvc.JsonOptions`

Configuring only one creates silent drift in casing, `MaxDepth`, duplicate-key
checks, and unmapped-member behavior across endpoints. Route both through one
shared helper:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

internal static class JsonDefaults
{
    public static void ConfigureSharedJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = false;
#if NET10_0_OR_GREATER
        options.AllowDuplicateProperties = false; // Blocks duplicate-key smuggling
#endif
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.MaxDepth = 32;
        options.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
    }
}

builder.Services.ConfigureHttpJsonOptions(o =>
    JsonDefaults.ConfigureSharedJson(o.SerializerOptions));
builder.Services.AddControllers().AddJsonOptions(o =>
    JsonDefaults.ConfigureSharedJson(o.JsonSerializerOptions));
```

## `.NET 10` Strictness & Per-DTO Opt-Outs

- **`AllowDuplicateProperties = false` (`.NET 10+`)**: Rejects payloads such as
  `{"role":"user","role":"admin"}` that enable parser-differential smuggling
  between proxies, validators, and handlers. On `.NET 8/9`, enforce duplicate-key
  rejection explicitly when parsing signed or security-sensitive JSON.
- **`UnmappedMemberHandling = Disallow`**: Blocks mass-assignment and catches
  typoed client fields early. When an external webhook adds optional fields
  faster than your server deploys, opt out narrowly on that single DTO only:

```csharp
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
internal sealed record ExternalWebhookEnvelope(string EventId, string Kind);
```

- **`MaxDepth = 32`**: Reduces deeply nested stack/CPU exhaustion compared to
  the default `64`. Pair with bounded request body limits.

## `ProblemDetails` & OpenAPI Alignment

Under `<PublishAot>true</PublishAot>`, omitting `ProblemDetails` or
`HttpValidationProblemDetails` from `JsonSerializerContext` crashes precisely
when the first `400` or `500` error is emitted. Populate `traceId` from
`Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier` and clear `Detail`
outside Development to prevent internal disclosure.

For strongly typed IDs (`Vogen`), add an OpenAPI schema transformer (`.NET 9/10`
`AddOpenApi`) so schemas emit primitive `string`/`uuid` instead of `{}`:

```csharp
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer((schema, ctx, _) =>
    {
        if (ctx.JsonTypeInfo.Type == typeof(OrderId))
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = "uuid";
        }
        return Task.CompletedTask;
    });
});
```

## Bad -> Good Diffs

```diff
- var dto = JsonSerializer.Deserialize<OrderDto>(utf8Bytes); // IL2026 / IL3050!
+ var dto = JsonSerializer.Deserialize(utf8Bytes, AppJsonContext.Default.OrderDto);
```

```diff
- builder.Services.AddControllers().AddJsonOptions(o =>
-     o.JsonSerializerOptions.MaxDepth = 32); // Minimal APIs stay at default 64!
+ builder.Services.ConfigureHttpJsonOptions(o => JsonDefaults.ConfigureSharedJson(o.SerializerOptions));
+ builder.Services.AddControllers().AddJsonOptions(o => JsonDefaults.ConfigureSharedJson(o.JsonSerializerOptions));
```

## Checklist

- [ ] Every DTO, collection, SSE payload, and `ProblemDetails` type is registered via `[JsonSerializable]`.
- [ ] `AppJsonContext.Default` is inserted at index `0` in `TypeInfoResolverChain`.
- [ ] Both `ConfigureHttpJsonOptions` and `AddJsonOptions` call one shared helper.
- [ ] `.NET 10` hosts set `AllowDuplicateProperties = false` on security-sensitive endpoints.
- [ ] `MaxDepth = 32` and `UnmappedMemberHandling.Disallow` are active with narrow opt-outs only.
- [ ] `ProblemDetails.Detail` is stripped outside Development; strongly typed IDs map to primitive OpenAPI schemas.
