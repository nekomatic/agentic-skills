# 07. System.Text.Json Polymorphism, Converters & Streaming (.NET 8--10)

## Contents

- [Closed `[JsonPolymorphic]` Allowlist](#closed-jsonpolymorphic-allowlist)
- [`Dunet` `[Union]` Integration](#dunet-union-integration)
- [Custom Converters & `.NET 10` `reader.HasValueSequence`](#custom-converters--net-10-readerhasvaluesequence)
- [`Vogen` Strongly Typed IDs & `VogenTypesFactory`](#vogen-strongly-typed-ids--vogentypesfactory)
- [Zero-String Output with `Utf8JsonWriter` & Async Streaming](#zero-string-output-with-utf8jsonwriter--async-streaming)
- [Bad -> Good Diffs](#bad---good-diffs)
- [Checklist](#checklist)

Advanced `System.Text.Json` patterns for closed discriminated unions, custom
converters compatible with `.NET 10` `Json+PipeReader`, `Vogen` ID integration,
and zero-string streaming I/O.

## Closed `[JsonPolymorphic]` Allowlist

Declare every allowed subtype explicitly with `FailSerialization` so unknown or
attacker-supplied discriminators fail cleanly without reflection or gadget RCE.

```csharp
using System.Text.Json.Serialization;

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
```

By default, the discriminator property (`kind` or `$type`) must appear **first**
in incoming JSON payloads. Only enable `AllowOutOfOrderMetadataProperties`
(`.NET 9/10`) when an external producer cannot guarantee property order, and
benchmark buffering overhead first.

## `Dunet` `[Union]` Integration

`Dunet` (MIT) source-generates sealed union hierarchies that pair cleanly with
`[JsonPolymorphic]` and `[JsonDerivedType]`:

```csharp
using Dunet;
using System.Text.Json.Serialization;

[Union]
[JsonPolymorphic(
    TypeDiscriminatorPropertyName = "kind",
    UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(Circle), "circle")]
[JsonDerivedType(typeof(Rect), "rect")]
internal partial record Shape
{
    partial record Circle(double Radius);
    partial record Rect(double Width, double Height);
}
```

## Custom Converters & `.NET 10` `reader.HasValueSequence`

In `.NET 10`, ASP.NET Core automatically deserializes request bodies via
`PipeReader` (`ReadOnlySequence<byte>`). Reading `reader.ValueSpan`
unconditionally can silently truncate or fail when a token spans multiple buffer
segments. Always branch on `reader.HasValueSequence` and enforce length bounds
before allocating strings or arrays.

```csharp
using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed class BoundedTrimmedStringConverter(int maxChars) : JsonConverter<string>
{
    public override string Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Expected JSON string token.");

        var raw = reader.HasValueSequence
            ? Encoding.UTF8.GetString(reader.ValueSequence)
            : Encoding.UTF8.GetString(reader.ValueSpan);

        var trimmed = raw.Trim();
        if (trimmed.Length > maxChars)
            throw new JsonException($"String exceeds max length {maxChars}.");

        return trimmed;
    }

    public override void Write(
        Utf8JsonWriter writer,
        string value,
        JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
```

## `Vogen` Strongly Typed IDs & `VogenTypesFactory`

Generate zero-allocation `readonly partial struct` IDs with AOT-safe converters
and attach `VogenTypesFactory` alongside `JsonSerializerContext`:

```csharp
using Vogen;

[ValueObject<Guid>(conversions: Conversions.SystemTextJson | Conversions.EfCoreValueConverter)]
internal readonly partial struct OrderId
{
    private static Validation Validate(Guid value) =>
        value == Guid.Empty ? Validation.Invalid("OrderId cannot be empty.") : Validation.Ok;
}
```

```csharp
var options = new JsonSerializerOptions
{
    Converters = { new VogenTypesFactory() }
};
var context = new AppJsonContext(options);
```

## Zero-String Output with `Utf8JsonWriter` & Async Streaming

Pre-encode static property names with `JsonEncodedText` and write directly to
`IBufferWriter<byte>` / `PipeWriter`:

```csharp
internal static class HealthJsonWriter
{
    private static readonly JsonEncodedText StatusKey = JsonEncodedText.Encode("status");
    private static readonly JsonEncodedText HealthyVal = JsonEncodedText.Encode("healthy");

    public static void WriteHealthy(IBufferWriter<byte> output)
    {
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString(StatusKey, HealthyVal);
        writer.WriteEndObject();
    }
}
```

For large JSON array exports, stream incrementally instead of buffering
`List<T>` or calling `StreamReader.ReadToEndAsync`:

```csharp
using var response = await http.GetAsync(
    "/api/export/orders", HttpCompletionOption.ResponseHeadersRead, ct);
response.EnsureSuccessStatusCode();
await using var stream = await response.Content.ReadAsStreamAsync(ct);

await foreach (var order in JsonSerializer.DeserializeAsyncEnumerable(
    stream, AppJsonContext.Default.OrderDto, ct))
{
    if (order is not null)
        Process(order);
}
```

## Bad -> Good Diffs

```diff
- string value = Encoding.UTF8.GetString(reader.ValueSpan); // Breaks on PipeReader multi-segment!
+ string value = reader.HasValueSequence
+     ? Encoding.UTF8.GetString(reader.ValueSequence)
+     : Encoding.UTF8.GetString(reader.ValueSpan);
```

```diff
- string raw = await new StreamReader(request.Body).ReadToEndAsync(ct);
- var dto = JsonSerializer.Deserialize(raw, AppJsonContext.Default.CreateOrderRequest);
+ var dto = await JsonSerializer.DeserializeAsync(
+     request.Body, AppJsonContext.Default.CreateOrderRequest, ct);
```

## Checklist

- [ ] Every polymorphic base declares a closed `[JsonDerivedType]` allowlist with `FailSerialization`.
- [ ] Negative test confirms unknown discriminator throws `JsonException` / returns HTTP `400`.
- [ ] Custom converters validate `TokenType`, handle `reader.HasValueSequence`, and bound decoded length.
- [ ] `VogenTypesFactory` is registered alongside `JsonSerializerContext` for AOT builds.
- [ ] Static JSON keys use `JsonEncodedText`; large exports use `DeserializeAsyncEnumerable` + `ResponseHeadersRead`.
