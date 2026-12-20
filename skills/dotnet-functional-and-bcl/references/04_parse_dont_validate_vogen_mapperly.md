# Parse-Don't-Validate, `Vogen` Value Objects & `Mapperly`

## Contents

- [1. Parse, Don't Validate at Every Boundary](#1-parse-dont-validate-at-every-boundary)
- [2. `Vogen` Strongly Typed Value Objects & Validation Hooks](#2-vogen-strongly-typed-value-objects--validation-hooks)
- [3. `Vogen` EF Core, `System.Text.Json` & Native AOT](#3-vogen-ef-core-systemtextjson--native-aot)
- [4. `Vogen` OpenAPI, Orleans, Blazor & Testing Notes](#4-vogen-openapi-orleans-blazor--testing-notes)
- [5. `Mapperly` Static Partial Mappers & Enum Safety](#5-mapperly-static-partial-mappers--enum-safety)
- [6. `Mapperly` Constructor Binding, Wrapper Hooks & Factories](#6-mapperly-constructor-binding-wrapper-hooks--factories)
- [7. `Mapperly` Derived Types, Generics & Cycle Handling](#7-mapperly-derived-types-generics--cycle-handling)
- [8. Hardening Diffs & Checklist](#8-hardening-diffs--checklist)

## 1. Parse, Don't Validate at Every Boundary

Instead of checking `if (string.IsNullOrWhiteSpace(sku))` repeatedly across
layers, parse raw input **once** into a constrained type whose constructor makes
invalid states unrepresentable.

- Accepts `ReadOnlySpan<char>` / `string?` only at HTTP, CLI, queue, or config edges.
- Returns `bool TryParse(..., out T)` or `ErrorOr<T>` / `ValueObjectOrError<T>`
  rather than throwing exceptions on expected bad user input.
- Eliminates primitive-obsession parameter swaps (`(Guid orderId, Guid tenantId)`
  becomes `(OrderId orderId, TenantId tenantId)`).

## 2. `Vogen` Strongly Typed Value Objects & Validation Hooks

Use `readonly partial struct` for zero-allocation strongly typed IDs and small
constrained wrappers:

```csharp
using Vogen;

[ValueObject<Guid>]
internal readonly partial struct OrderId
{
    private static Validation Validate(Guid value) =>
        value == Guid.Empty
            ? Validation.Invalid("OrderId cannot be empty.")
            : Validation.Ok;
}

[ValueObject<string>]
internal readonly partial struct SkuCode
{
    private static string NormalizeInput(string input) =>
        input.Trim().ToUpperInvariant();

    private static Validation Validate(string value) =>
        value.Length is >= 2 and <= 32
            ? Validation.Ok
            : Validation.Invalid("SkuCode must be 2..32 characters.");
}
```

Use `SkuCode.TryFrom(raw, out var sku)` at boundaries to avoid throwing
`ValueObjectValidationException` for routine `400` responses.

## 3. `Vogen` EF Core, `System.Text.Json` & Native AOT

Emit source-generated converters directly from `[ValueObject<T>]`:

```csharp
[ValueObject<Guid>(conversions: Conversions.SystemTextJson | Conversions.EfCoreValueConverter)]
internal readonly partial struct CustomerId
{
    private static Validation Validate(Guid value) =>
        value == Guid.Empty
            ? Validation.Invalid("CustomerId cannot be empty.")
            : Validation.Ok;
}
```

- **Native AOT JSON**: Attach `new VogenTypesFactory()` to
  `JsonSerializerOptions.Converters` and pass your `JsonSerializerContext` type
  info so zero reflection runs under `<PublishAot>true</PublishAot>`.
- **EF Core bulk registration trap**: Register generated converters once in
  `DbContext.ConfigureConventions` via `builder.RegisterAllInVogenEfCoreConverters()`.
  Forgetting `[EfCoreConverter<NewId>]` on the marker class **compiles cleanly**
  yet crashes EF Core model building at startup. Add a startup/integration test
  that builds the EF model to catch missing attributes immediately.

```csharp
[EfCoreConverter<CustomerId>]
[EfCoreConverter<OrderId>]
internal sealed partial class VogenEfCoreConverters;
```

## 4. `Vogen` OpenAPI, Orleans, Blazor & Testing Notes

- **OpenAPI**: Configure schema transformers/mappings so strongly typed IDs
  render as underlying primitives (`string`/`uuid`/`integer`) instead of empty
  wrapper objects.
- **Orleans**: Enable `Conversions.Orleans` (or appropriate serializer
  attribute) when passing value objects across grain boundaries.
- **Blazor / Model Binding**: Implement `IParsable<T>` / `TypeConverter`
  (emitted by `Vogen` conversions) so route parameters, query strings, and form
  bindings parse cleanly into value objects.
- **Hoisting & Analyzers**: Hoist Vogen assembly-level defaults
  (`[assembly: VogenDefaults(...)]`) carefully so you do not silently disable
  validation checks. Keep Vogen analyzer warnings (`VOG*`) as errors in CI and
  test invalid inputs, whitespace normalization, and JSON/EF round-trips.

## 5. `Mapperly` Static Partial Mappers & Enum Safety

`Riok.Mapperly` generates plain C# mapping code at compile time with zero
reflection and full Native AOT support. Always set
`EnumMappingStrategy = EnumMappingStrategy.ByName` so reordering enum integers
never silently remaps values, and promote unmapped diagnostics (`RMG012`,
`RMG020`) to errors where strict completeness is desired.

```csharp
using Riok.Mapperly.Abstractions;

[Mapper(
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class OrderMapper
{
    [MapProperty(nameof(Order.TotalCents), nameof(OrderDto.AmountCents))]
    [MapProperty(nameof(Order.Customer.Email), nameof(OrderDto.CustomerEmail))]
    public static partial OrderDto ToDto(Order order);

    public static partial IReadOnlyList<OrderDto> ToDtos(IReadOnlyList<Order> orders);
}
```

Always exclude server-owned properties (`Id`, `TenantId`, `Role`, `IsAdmin`)
explicitly with `[MapperIgnoreTarget(...)]` on write/update mappings to prevent
mass-assignment vulnerabilities.

## 6. `Mapperly` Constructor Binding, Wrapper Hooks & Factories

- Prefer `static partial class` whenever no DI service is required.
- Implement before/after hooks by wrapping a `private static partial` method
  inside a regular public method (debuggable, zero reflection closures).
- Use `[ObjectFactory]` when target types require domain factory methods or
  invariant-enforcing constructors instead of parameterless `new()`.

```csharp
[Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName)]
internal static partial class ProductMapper
{
    public static ProductDto ToDto(Product product) =>
        MapCore(product) with { Sku = product.Sku.Trim().ToUpperInvariant() };

    private static partial ProductDto MapCore(Product product);
}
```

## 7. `Mapperly` Derived Types, Generics & Cycle Handling

- **Closed polymorphic hierarchies**: Annotate base mappings with
  `[MapDerivedType(typeof(Sub), typeof(SubDto))]` for zero-reflection dispatch.
- **Generic mappings**: Declare generic mapper methods explicitly with closed
  or constrained type parameters supported by Mapperly.
- **Object graph cycles**: Enable `UseReferenceHandling = true` **only** when
  mapping cyclic graphs, because it adds dictionary tracking overhead per map
  call. For API DTOs, prefer acyclic projection shapes instead.

## 8. Hardening Diffs & Checklist

```diff
- [Mapper] // Defaults to ByValue -- enum reordering silently corrupts data!
+ [Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName)]
```

```diff
- Task CancelAsync(Guid orderId, Guid tenantId, CancellationToken ct);
+ Task CancelAsync(OrderId orderId, TenantId tenantId, CancellationToken ct);
```

- [ ] `NormalizeInput` runs before `Validate`; boundaries call `TryFrom` instead of throwing.
- [ ] Every persisted `Vogen` ID is listed on `[EfCoreConverter<T>]`; AOT uses `VogenTypesFactory`.
- [ ] `Mapperly` specifies `EnumMappingStrategy.ByName` and ignores sensitive target fields on writes.
- [ ] `RMG012`/`RMG020` and `VOG*` warnings are reviewed or promoted to errors.
- [ ] `UseReferenceHandling = true` is enabled only for genuinely cyclic models.
