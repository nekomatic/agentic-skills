# 08. MemoryPack Binary Serialization & Streaming (.NET 8--10)

## Contents

- [Trust Boundary & When to Use](#trust-boundary--when-to-use)
- [`[MemoryPackable]` Source-Gen & Zero-Copy Buffers](#memorypackable-source-gen--zero-copy-buffers)
- [ASP.NET Core Formatters vs. Hardened AOT Endpoints](#aspnet-core-formatters-vs-hardened-aot-endpoints)
- [`MemoryPackStreamingSerializer` & Collection Header Bounds](#memorypackstreamingserializer--collection-header-bounds)
- [Schema Evolution with `GenerateType.VersionTolerant`](#schema-evolution-with-generatetypeversiontolerant)
- [Brotli Compression & String Encoding](#brotli-compression--string-encoding)
- [Custom `MemoryPackFormatter<T>` & Static Lookups](#custom-memorypackformattert--static-lookups)
- [Anti-Patterns & Bounds Diffs](#anti-patterns--bounds-diffs)
- [Checklist](#checklist)

## Trust Boundary & When to Use

`MemoryPack` (`MemoryPack`, `MemoryPack.Streaming`,
`MemoryPack.AspNetCoreMvcFormatter`, MIT) is strictly for **trusted,
authenticated `.NET`-to-`.NET` internal hops** where JSON or Protobuf CPU is a
measured bottleneck. Never expose `application/x-memorypack` on public REST
APIs, browser endpoints, or polyglot contracts.

## `[MemoryPackable]` Source-Gen & Zero-Copy Buffers

Annotate `partial` classes, records, or structs with `[MemoryPackable]` to emit
zero-reflection serializers. Write directly to `IBufferWriter<byte>` or
`PipeWriter` instead of allocating transient `byte[]` arrays per message:

```csharp
using MemoryPack;

[MemoryPackable]
internal readonly partial record struct TradeTick(
    long TimestampTicks,
    int SymbolId,
    double Price,
    int Size);

[MemoryPackable]
internal sealed partial class OrderBatch
{
    public required Guid BatchId { get; init; }
    public required IReadOnlyList<TradeTick> Ticks { get; init; }
}
```

Always check payload length BEFORE calling `MemoryPackSerializer.Deserialize<T>`:

```csharp
internal static OrderBatch? ReadBounded(ReadOnlySpan<byte> payload, int maxBytes)
{
    if (payload.Length == 0 || payload.Length > maxBytes)
        throw new InvalidDataException($"Payload length {payload.Length} out of bounds.");
    return MemoryPackSerializer.Deserialize<OrderBatch>(payload);
}
```

## ASP.NET Core Formatters vs. Hardened AOT Endpoints

For legacy internal MVC services, `MemoryPackInputFormatter` and
`MemoryPackOutputFormatter` register `application/x-memorypack`. **AOT trap**:
upstream `MemoryPackInputFormatter` calls the non-generic
`DeserializeAsync(context.ModelType, ...)` overload. In Native AOT Minimal APIs,
use generic `DeserializeAsync<T>` behind explicit auth and body size limits:

```csharp
app.MapPost("/internal/ticks", [Authorize("InternalMesh"), RequestSizeLimit(2 * 1024 * 1024)]
    async (HttpContext ctx, CancellationToken ct) =>
    {
        if (!string.Equals(ctx.Request.ContentType, "application/x-memorypack", StringComparison.OrdinalIgnoreCase))
            return TypedResults.StatusCode(StatusCodes.Status415UnsupportedMediaType);

        var batch = await MemoryPackSerializer.DeserializeAsync<OrderBatch>(ctx.Request.Body, cancellationToken: ct);
        if (batch is null || batch.Ticks.Count > 10_000)
            return TypedResults.BadRequest();

        return TypedResults.Accepted();
    });
```

## `MemoryPackStreamingSerializer` & Collection Header Bounds

`MemoryPackStreamingSerializer.SerializeAsync` emits a 4-byte collection count
header and flushes in bounded `flushRate` batches. On the read side, the
upstream reader decodes the 4-byte header without enforcing an application item
cap, so **always** enforce `maxItems`, `CancellationToken`, and total byte
limits, and ensure `readMinimumSize >= bufferAtLeast`:

```csharp
using System.IO.Pipelines;
using MemoryPack.Streaming;

internal static async Task ConsumeBoundedAsync(
    PipeReader reader,
    int maxItems,
    CancellationToken ct)
{
    var seen = 0;
    await foreach (var tick in MemoryPackStreamingSerializer.DeserializeAsync<TradeTick>(
        reader, bufferAtLeast: 4096, readMinimumSize: 8192, cancellationToken: ct))
    {
        if (++seen > maxItems)
            throw new InvalidDataException($"Stream exceeded max item cap ({maxItems}).");
        Handle(tick);
    }
}
```

## Schema Evolution with `GenerateType.VersionTolerant`

| Mode | Wire Overhead | Rolling Deploy Safety | Best Fit |
| --- | --- | --- | --- |
| Default (`GenerateType.Object`) | Minimal | Fragile -- reordering/adding breaks peers | Ephemeral in-proc / lockstep deploys |
| `GenerateType.VersionTolerant` | Member count + lengths | `[+]` Safe for **append-only** fields | Microservices, Redis caches, durable queues |

Never renumber or reuse existing `[MemoryPackOrder(n)]` indices. Append new
fields as optional/nullable with strictly higher indices, and keep golden-byte
v1 -> v2 fixture tests:

```csharp
[MemoryPackable(GenerateType.VersionTolerant)]
internal sealed partial class AccountSnapshot
{
    [MemoryPackOrder(0)] public required Guid AccountId { get; init; }
    [MemoryPackOrder(1)] public required decimal Balance { get; init; }
    [MemoryPackOrder(2)] public string? CurrencyCode { get; init; }
}
```

## Brotli Compression & String Encoding

- **`StringEncoding.Utf16`** (default): fastest in-.NET copy, 2x wire bytes for ASCII.
- **`StringEncoding.Utf8`**: ~50% smaller for ASCII strings (better for Redis/WAN),
  small transcode cost. Producer and consumer must agree on encoding options.
- **`BrotliCompressor` / `BrotliDecompressor`**: apply only to repetitive
  payloads `> 1 KB` on bandwidth-bound internal links. Always pass an explicit
  `maxDecompressedLength` to block zip-bomb OOM:

```csharp
using var decompressor = new BrotliDecompressor();
var sequence = decompressor.Decompress(compressedSeq, maxDecompressedLength: 8 * 1024 * 1024);
var restored = MemoryPackSerializer.Deserialize<OrderBatch>(sequence);
```

## Custom `MemoryPackFormatter<T>` & Static Lookups

Register custom formatters once at startup via
`MemoryPackFormatterProvider.Register(...)`. Validate invariants in
`Deserialize` and throw `MemoryPackSerializationException` on invalid values.
For bounded known keys (metric tags, currency codes), map strings to compact
numeric IDs via `FrozenDictionary` -- never call `string.Intern` on dynamic
input.

## Anti-Patterns & Bounds Diffs

```diff
- var decompressed = decompressor.Decompress(bytes); // No output ceiling!
+ var decompressed = decompressor.Decompress(bytes, maxDecompressedLength: 8 * 1024 * 1024);
```

```diff
- var obj = await MemoryPackSerializer.DeserializeAsync(context.ModelType, req.Body, cancellationToken: ct);
+ var obj = await MemoryPackSerializer.DeserializeAsync<OrderBatch>(req.Body, cancellationToken: ct);
```

## Checklist

- [ ] Strictly scoped to authenticated internal `.NET`-to-`.NET` endpoints.
- [ ] `MaxRequestBodySize`, `maxItems` streaming cap, and `maxDecompressedLength` enforced.
- [ ] `readMinimumSize >= bufferAtLeast` verified on streaming consumers.
- [ ] Cross-service and cached DTOs use `GenerateType.VersionTolerant` with append-only `[MemoryPackOrder]`.
- [ ] Native AOT paths call generic `DeserializeAsync<T>` (never untyped `Type` overloads).
- [ ] Custom formatters validate parsed values and use `FrozenDictionary` instead of `string.Intern`.
