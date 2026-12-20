# 02. Minimal APIs: .NET 10 AddValidation & Strict JSON

`.NET 10` introduces built-in, source-generated, reflection-free request
validation (`AddValidation`) for Minimal API JSON bodies, query/route
parameters, and nested `[FromForm]` graphs.

## 1. Host Wiring with `JsonUnmappedMemberHandling.Disallow`

By default, `System.Text.Json` silently ignores unknown JSON properties (`Skip`).
Always pair `AddValidation()` with `JsonUnmappedMemberHandling.Disallow` on
strict write contracts so typos and mass-assignment fields fail with `400 Bad
Request`.

```csharp
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Validation;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, OrdersJsonContext.Default);
});

var app = builder.Build();
app.MapPost("/api/orders", (CreateOrderDto dto) =>
    TypedResults.Created($"/api/orders/{dto.Sku}", dto))
    .RequireAuthorization();
app.Run();
```

## 2. Root, Nested & Collection `[ValidatableType]` Graphs

Annotate every DTO in the object graph (including nested records and element
types) with `[ValidatableType]` and pair `[MinLength]` with `[MaxLength]` on
collections to bound payload expansion:

```csharp
[ValidatableType]
internal sealed record CreateOrderDto(
    [property: Required, StringLength(64, MinimumLength = 2)] string Sku,
    [property: Range(1, 500)] int Quantity,
    [property: Required] AddressDto Shipping,
    [property: MinLength(1), MaxLength(50)] IReadOnlyList<OrderLineDto> Lines);

[ValidatableType]
internal sealed record AddressDto(
    [property: Required, StringLength(120)] string Street,
    [property: Required, StringLength(16)] string PostalCode);

[ValidatableType]
internal sealed record OrderLineDto(
    [property: Required, StringLength(64)] string ItemCode,
    [property: Range(1, 100)] int Count);

[JsonSerializable(typeof(CreateOrderDto))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
[JsonSerializable(typeof(ProblemDetails))]
internal partial class OrdersJsonContext : JsonSerializerContext;
```

## 3. Nested `[FromForm]` Validation with Antiforgery

Combine `AddValidation` with `IAntiforgery` on browser-submitted HTML forms so
nested fields (`Customer.Name`, `Items[0].Quantity`) validate automatically
before handler execution. Keep `FormOptions.ValueCountLimit` tight to stop
indexed-form exhaustion (`Items[99999]=1`).

```csharp
builder.Services.AddValidation();
builder.Services.AddAntiforgery();

app.MapPost("/forms/order", async (
    [FromForm] OrderForm form,
    IAntiforgery antiforgery,
    HttpContext ctx) =>
{
    await antiforgery.ValidateRequestAsync(ctx);
    return TypedResults.Ok(new { form.Customer.Name, Count = form.Items.Count });
});

[ValidatableType]
internal sealed class OrderForm
{
    [Required] public required CustomerPart Customer { get; init; }
    [Required, MinLength(1), MaxLength(20)] public IReadOnlyList<LinePart> Items { get; init; } = [];
}

[ValidatableType]
internal sealed class CustomerPart
{
    [Required, MinLength(2), StringLength(100)] public required string Name { get; init; }
    [Required, EmailAddress] public required string Email { get; init; }
}

[ValidatableType]
internal sealed class LinePart
{
    [Required, StringLength(64)] public required string Sku { get; init; }
    [Range(1, 100)] public int Quantity { get; init; } = 1;
}
```

## 4. Known Traps & Negative Test Requirements

- **Cross-assembly DTO trap**: DTOs defined in an external class library that
  lacks generated validation descriptors can silently bypass validation at
  runtime. Always mark shared DTOs with `[ValidatableType]` and write negative
  HTTP `400` integration tests against every endpoint.
- **Nullable value-type parameters**: Verify invalid inputs on nullable route,
  query, and body value types (`int?`, `DateOnly?`, `decimal?`).
- **Exception-driven `400`s**: Do not throw `ValidationException` for routine
  invalid payloads; let `AddValidation` short-circuit with RFC 9457
  `HttpValidationProblemDetails`.
- **Native AOT smoke test**: Publish the real Native AOT binary and send an
  invalid JSON payload to verify `HttpValidationProblemDetails` serializes
  without trim failures.

## 5. Bad -> Good Diff

```diff
- builder.Services.AddValidation(); // Default UnmappedMemberHandling.Skip!
- public sealed record PatchUser(string DisplayName); // External assembly risks silent skip!
+ builder.Services.AddValidation();
+ builder.Services.ConfigureHttpJsonOptions(o =>
+     o.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
+ [ValidatableType]
+ public sealed record PatchUser([property: Required, StringLength(80)] string DisplayName);
```

## Checklist

- `[ ]` `JsonUnmappedMemberHandling.Disallow` configured on strict write contracts.
- `[ ]` Every DTO and nested record carries `[ValidatableType]`; collections define `[MaxLength]`.
- `[ ]` Negative HTTP `400` integration tests cover invalid JSON, unmapped fields, nullable value types, and cross-assembly DTOs.
- `[ ]` `HttpValidationProblemDetails` and `ProblemDetails` are registered in `JsonSerializerContext` for AOT.
