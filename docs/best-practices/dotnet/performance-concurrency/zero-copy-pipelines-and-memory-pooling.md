# Zero-Copy Pipelines & Memory Pooling

- **Domain**: `performance-and-functional`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap)
- **Side**: ASP.NET Core Server + C# Client Shared
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-002/04`, `INV-007/01`, `INV-010/03`

## 1. Context & When to Apply

Apply this guide on **measured hot paths** (high-RPS serialization, network framing, gRPC custom marshallers, streaming parsers, logging) where GC Gen2/LOH pauses or allocation rate dominate CPU and latency budgets.

- Start with simple, correct code (`Stream`, `System.Text.Json` source-gen) and profile with BenchmarkDotNet / `dotnet-counters` before adding manual pooling complexity.
- Always treat pooled memory lifetimes (`Span<T>`, `Memory<T>`, `ArrayPool<T>`, `MemoryOwner<T>`, `ReadOnlySequence<byte>`) as **strictly scoped ownership contracts** -- use-after-return causes silent cross-request data corruption and security leaks.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `ArrayPool<T>`, `IBufferWriter<byte>` & `ArrayPoolBufferWriter<T>` | Clear ownership via `try/finally` or `using` | `clearArray: true` for secret/PII buffers | Eliminates Gen2/LOH churn | Built-in BCL / CommunityToolkit MIT | Stable tail latency |
| BP-02 | `[+]` | `MemoryOwner<T>` (`IMemoryOwner<T>`) & `RecyclableMemoryStreamManager` | Deterministic `Dispose()` returns buffer | Set `MaximumBufferSize` / block-size caps | Multi-segment pooled streams, no copy resize | MIT (`CommunityToolkit`, Microsoft) | Reduces OOM bursts |
| BP-03 | `[+]` | Zero-Copy gRPC `Marshaller` (`PayloadAsReadOnlySequence`) | Direct Kestrel buffer access | Respect `MaxReceiveMessageSize` | Skips intermediate `byte[]` copies | Standard `Grpc.Core.Api` | Lower CPU per RPC |
| BP-04 | `[+]` | `[LoggerMessage]`, `SearchValues<T>` & `StringPool` (Bounded) | Compile-time log template checks | Bounded `StringPool` prevents intern DoS | Zero boxing / SIMD scanning | Source-gen, fully AOT safe | Cheaper log ingestion |
| BP-05 | `[+]` | Bounded Loops, Queues & Paired Invariant Assertions (`TigerStyle` / NASA Power of 10) | `checked` math + entry/exit asserts catch bugs early | Blocks overflow, wraparound & unbounded OOM DoS | Predictable memory ceiling & p99 latency | BCL guards + `TreatWarningsAsErrors`, AOT-safe | Fewer runaway-loop outages; zero new deps |
| CP-01 | `[ ]` | `System.IO.Pipelines` `PipeReader` + `AdvanceTo(consumed, examined)` | Easy to hang/spin on wrong `examined` | Cap max buffered line/frame bytes | Zero-copy incremental framing | Higher complexity than `Stream` | Best for custom parsers |
| CP-02 | `[ ]` | `Nerdbank.Streams` `Sequence<T>`, `UsePipe()` & `MultiplexingStream` | Clean `ReadOnlySequence<T>` builder | Add auth + channel limits on multiplexed streams | Pooled linked buffers | MIT, active ecosystem | Niche multi-channel framing |
| CP-03 | `[ ]` | Data-Oriented Design (DOD) & Init-Only Zero-Alloc Subsystems (`Span<T>`, SoA, AOT) | Strict lifetime & index discipline required | Fixed pre-allocated capacity prevents burst OOM | Max cache locality; zero post-init GC pauses | High cognitive cost vs. ordinary classes | Extreme p99 hot paths only; avoid in CRUD |
| AP-01 | `[-]` | `ObjectPoolSample8` Unguarded Copy & `(byte)char` Truncation | `IndexOutOfRangeException` on long input | Silent UTF-8/ASCII truncation bug | Allocates 1 MB per pooled item | Sample bug in `AspNetCore.Docs` | Misleads copy-paste adopters |
| AP-02 | `[-]` | Unbounded `string.Intern` on Untrusted Input | Never garbage-collected | **Permanent memory-leak DoS** | Exhausts heap over uptime | Hard to diagnose in prod | Process restarts required |
| AP-03 | `[-]` | Returning Pooled `Span<T>` / `ReadOnlySequence<byte>` After Return | Silent data corruption / torn reads | **Cross-request secret/PII leakage** | Saves allocs at catastrophic cost | Heisenbug nightmare | Critical incident risk |
| AP-04 | `[-]` | Unbounded Loops/Queues & Dynamic Heap Allocation in Tight Hot-Path Loops | Silent hangs, wraparound & GC thrash | Adversarial input triggers OOM / CPU DoS | Repeated Gen0/LOH spikes destroy p99 | Harder to bound or test under load | Pod restarts & inflated compute cost |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` `ArrayPool<T>`, `IBufferWriter<byte>` & `ArrayPoolBufferWriter<T>`

- **Why Best Practice**: Renting variable-size buffers from `ArrayPool<byte>.Shared` or writing into `CommunityToolkit.HighPerformance.Buffers.ArrayPoolBufferWriter<T>` (`INV-002/04` P02, `INV-007/01` P05) eliminates repeated array doubling and LOH allocations. Using `clearArray: true` when returning buffers containing tokens, passwords, or PII prevents stale bytes from leaking to subsequent tenants.
- **Why Not Alternatives**: `new byte[size]` per request above 85 KB hits the LOH and triggers expensive Gen2 GC sweeps.

```csharp
using var writer = new ArrayPoolBufferWriter<byte>(initialCapacity: 4096);
WritePayload(writer); // writes via IBufferWriter<byte>
await destination.WriteAsync(writer.WrittenMemory, ct);
// Dispose() returns the underlying rented array before scope exit.

// Manual ArrayPool<byte> with explicit secret clearing:
var buf = ArrayPool<byte>.Shared.Rent(minSize);
try
{
    var written = FormatSensitiveFrame(buf.AsSpan(0, minSize));
    await socket.SendAsync(buf.AsMemory(0, written), ct);
}
finally
{
    ArrayPool<byte>.Shared.Return(buf, clearArray: true);
}
```

### BP-02: `[+]` `MemoryOwner<T>` (`IMemoryOwner<T>`) & `RecyclableMemoryStreamManager`

- **Why Best Practice**: `MemoryOwner<T>` (`INV-007/01` P06) wraps pooled arrays in an `IDisposable` with exact `.Length` slicing (avoiding the classic `ArrayPool` oversized-array bug where `buf.Length > requestedLength`). When APIs require a `Stream`, `RecyclableMemoryStreamManager` (`INV-002/04` P03) provides pooled block chains with `.GetReadOnlySequence()` and hard memory caps (`MaximumSmallPoolFreeBytes`, `MaximumLargePoolFreeBytes`, `ThrowExceptionOnToArray = true`).
- **Why Not Alternatives**: Standard `MemoryStream` doubles contiguous arrays into LOH repeatedly and returns a copied buffer on `.ToArray()`.

```csharp
private static readonly RecyclableMemoryStreamManager StreamPool = new(new RecyclableMemoryStreamManager.Options
{
    BlockSize = 64 * 1024,
    LargeBufferMultiple = 1024 * 1024,
    MaximumBufferSize = 16 * 1024 * 1024,
    MaximumSmallPoolFreeBytes = 32 * 1024 * 1024,
    MaximumLargePoolFreeBytes = 16 * 1024 * 1024,
    ThrowExceptionOnToArray = true
});

using var ms = StreamPool.GetStream("grpc-encode");
await JsonSerializer.SerializeAsync(ms, dto, AppJsonContext.Default.OrderDto, ct);
var sequence = ms.GetReadOnlySequence(); // zero-copy multi-segment read before Dispose()
```

### BP-03: `[+]` Zero-Copy gRPC `Marshaller` (`PayloadAsReadOnlySequence`)

- **Why Best Practice**: Custom gRPC `Marshaller<T>` implementations using `SerializationContext.GetBufferWriter()` and `DeserializationContext.PayloadAsReadOnlySequence()` (`INV-002/04` P09) write/read directly against Kestrel's pipeline buffers, eliminating intermediate `byte[]` copies on high-throughput RPCs.
- **Why Not Alternatives**: `PayloadAsNewBuffer()` allocates and copies the entire message on every call.

```csharp
public static readonly Marshaller<EventEnvelope> EventMarshaller = Marshallers.Create(
    serializer: static (value, ctx) =>
    {
        MemoryPackSerializer.Serialize(ctx.GetBufferWriter(), value);
        ctx.Complete();
    },
    deserializer: static ctx =>
        MemoryPackSerializer.Deserialize<EventEnvelope>(ctx.PayloadAsReadOnlySequence())!);
```

### BP-04: `[+]` `[LoggerMessage]`, `SearchValues<T>` & `StringPool` (Bounded)

- **Why Best Practice**: `[LoggerMessage]` source-generates allocation-free structured logging with level guards (`INV-002/04` P10); `.NET 8/10` `SearchValues<char>`/`SearchValues<string>` uses vectorized SIMD scans for delimiters/control chars; and `CommunityToolkit.HighPerformance.Buffers.StringPool` (`INV-007/01` P07) deduplicates repeated protocol keys inside a **bounded**, GC-evictable cache.
- **Why Not Alternatives**: String-interpolated `_logger.LogInformation($"...")` allocates even when `Information` logging is disabled; `string.Intern` leaks permanently.

```csharp
private static readonly SearchValues<char> HeaderUnsafeChars = SearchValues.Create("\r\n\0");
private static readonly StringPool KeyPool = new(minimumSize: 256);

[LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Processed order {OrderId} in {ElapsedMs}ms")]
static partial void LogOrderProcessed(ILogger logger, Guid orderId, double elapsedMs);

static bool ContainsUnsafeHeaderChar(ReadOnlySpan<char> value)
    => value.ContainsAny(HeaderUnsafeChars);
```

### BP-05: `[+]` Bounded Loops, Queues & Paired Invariant Assertions (`TigerStyle` / NASA Power of 10)

- **Why Best Practice**: Distilled from `TigerStyle`, Gerard Holzmann's NASA *Power of Ten*, and JPL safety-critical rules (`INV-010/03` Family B), placing explicit upper bounds on every loop, queue (`Channel.CreateBounded<T>`), and parser recursion depth -- paired with `checked` integer math and entry/exit assertions (`ArgumentOutOfRangeException.ThrowIfGreaterThan`, `Debug.Assert`) -- improves all five pillars: **Correctness & Concurrency** (fails fast on violated preconditions/postconditions), **Security** (eliminates integer wraparound and unbounded-buffer/queue OOM DoS), **Performance & Memory** (predictable memory ceilings and stable p99 latency), **Maintainability & AOT** (pure BCL primitives compatible with Native AOT and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`), and **Ops / Licensing** (zero extra packages, far fewer runaway-loop incidents).
- **Why Not Alternatives**: Unchecked arithmetic wraps silently, `Channel.CreateUnbounded<T>()` hides backpressure failures until OOM, and unasserted assumptions propagate corrupt offsets deep into parsers or workers.

```csharp
// .NET 8/9/10 TigerStyle-inspired bounded frame batch accumulator.
const int MaxFramesPerBatch = 128;

static int SumValidatedFrameBytes(ReadOnlySpan<int> frameLengths, int maxTotalBytes)
{
    ArgumentOutOfRangeException.ThrowIfGreaterThan(frameLengths.Length, MaxFramesPerBatch);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTotalBytes);

    int total = 0;
    for (int i = 0; i < frameLengths.Length; i++)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameLengths[i]);
        total = checked(total + frameLengths[i]); // reject silent overflow
        if (total > maxTotalBytes)
            throw new InvalidDataException("Batch exceeded maximum byte budget.");
    }

    Debug.Assert(total >= 0 && total <= maxTotalBytes);
    return total;
}
```

### CP-01: `[ ]` `System.IO.Pipelines` `PipeReader` + `AdvanceTo(consumed, examined)`

- **Apply Only When**: Writing custom streaming protocol parsers or transforming HTTP request/response bodies incrementally without buffering full payloads.
- **Do NOT Apply When**: Standard `JsonSerializer.DeserializeAsync` or `Stream.CopyToAsync` already meets throughput targets.
- **Why Conditional**: Incorrectly passing `AdvanceTo(buffer.End)` skips partial trailing frames, while passing `AdvanceTo(buffer.Start, buffer.Start)` causes an infinite spin loop (`INV-002/04` P01). Always cap max unconsumed buffer length and check `readResult.IsCanceled` and `CancellationToken`.

```csharp
while (true)
{
    var result = await reader.ReadAsync(ct);
    if (result.IsCanceled) break;
    var buffer = result.Buffer;
    if (buffer.Length > MaxFrameBytes) throw new InvalidDataException("Frame exceeds limit.");

    while (TryReadFrame(ref buffer, out var frame))
        await HandleFrameAsync(frame, ct);

    reader.AdvanceTo(buffer.Start, buffer.End);
    if (result.IsCompleted) break;
}
```

### CP-02: `[ ]` `Nerdbank.Streams` `Sequence<T>`, `UsePipe()` & `MultiplexingStream`

- **Apply Only When**: Adapting `WebSocket` to `IDuplexPipe` (`UsePipe()`), building variable-length `ReadOnlySequence<T>` buffers (`Sequence<T>`), or multiplexing sub-streams over one reliable stream (`INV-002/04` P04, P05).
- **Do NOT Apply When**: HTTP/2 + gRPC already provides native multiplexing, flow control, and auth.
- **Why Conditional**: `MultiplexingStream` carries no built-in authentication or per-channel memory limits; enforce strict limits and TLS underneath.

### CP-03: `[ ]` Data-Oriented Design (DOD) & Init-Only Zero-Allocation Subsystems (`Span<T>`, SoA, Native AOT)

- **Apply Only When**: Profiling proves extreme p99 latency, cache misses, or GC pauses dominate a self-contained subsystem (e.g., matching engines, telemetry ingestion, protocol codecs, game/simulation ticks) with fixed, predictable capacity ceilings.
- **Do NOT Apply When**: Writing ordinary ASP.NET Core CRUD endpoints, business workflows, or low-volume background jobs where clear object modeling and maintainability outweigh micro-benchmark gains.
- **Why Conditional**: Pre-allocating contiguous Struct-of-Arrays (SoA) buffers after startup and operating via `Span<T>` / `ReadOnlySpan<T>` under `<IsAotCompatible>true</IsAotCompatible>` (`INV-010/03` Family B) maximizes **Performance & Memory** (zero post-init heap churn, strong CPU cache locality) and **Security** (fixed upper memory caps), while trading away **Maintainability** (higher cognitive overhead, strict index/lifetime discipline, and `Span<T>` ref-struct restrictions) and requiring careful **Correctness** testing (bounds checks, no stale slot reuse) and **Ops** capacity sizing before enabling in production.

```csharp
// Init-only fixed-capacity SoA telemetry ring (zero post-init heap allocations).
public sealed class FixedTelemetryRing(int capacity)
{
    private readonly long[] _timestamps = new long[ValidateCapacity(capacity)];
    private readonly double[] _values = new double[capacity];
    private int _writeIndex;

    public void Record(long timestampTicks, double value)
    {
        int slot = _writeIndex % _timestamps.Length;
        _timestamps[slot] = timestampTicks;
        _values[slot] = value;
        _writeIndex++;
    }

    private static int ValidateCapacity(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        return capacity;
    }
}
```

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` `ObjectPoolSample8` Unguarded Copy & `(byte)char` Truncation

- **What It Looks Like**: `dotnet/AspNetCore.Docs` `ObjectPoolSample8/Program.cs` L29-L32 (`INV-002/04` P10) copies `name.Length` chars into `buffer.Data` with no capacity check and casts `char` directly to `(byte)`.
- **Why It Is a Bad Practice**: Inputs longer than capacity throw `IndexOutOfRangeException`; non-ASCII chars silently truncate high bits (data corruption / validation bypass); fixed `1 MB` items bloat memory because `ObjectPool` only bounds *retained* items, not burst allocations.
- **Replace With**: BP-01 (`ArrayPool<byte>` / `Encoding.UTF8.GetBytes` with explicit `GetByteCount` bounds check) and BP-02 (`RecyclableMemoryStreamManager`).

### AP-02: `[-]` Unbounded `string.Intern` on Untrusted Input

- **What It Looks Like**: Calling `string.Intern(headerValue)` or `string.Intern(routeSegment)` on attacker-controlled strings.
- **Why It Is a Bad Practice**: Interned strings remain pinned in the CLR intern table for the lifetime of the process -- trivial remote OOM DoS.
- **Replace With**: BP-04 (`CommunityToolkit` bounded `StringPool` or fixed allowlist dictionary).

### AP-03: `[-]` Returning Pooled `Span<T>` / `ReadOnlySequence<byte>` After Return

- **What It Looks Like**: Capturing `writer.WrittenMemory`, `ms.GetReadOnlySequence()`, or a rented `byte[]` inside a fire-and-forget task or storing it in a field past `Dispose()` / `ArrayPool.Return()`.
- **Why It Is a Bad Practice**: Subsequent requests overwrite the recycled buffer -- causing silent data corruption and **cross-tenant secret leakage**.
- **Replace With**: Complete all consumers synchronously before `Dispose()`, or materialize an owned copy (`ToArray()` / `string`) before escaping scope.

### AP-04: `[-]` Unbounded Loops/Queues & Dynamic Heap Allocation in Tight Hot-Path Loops

- **What It Looks Like**: Using `Channel.CreateUnbounded<T>()`, iterating attacker-controlled counts with no upper cap, accumulating offsets with unchecked `+`, or allocating `new byte[]`, `string`, LINQ closures, or boxed values inside high-frequency parsing/framing loops (`INV-010/03` Family B).
- **Why It Is a Bad Practice**: Violates **Security** (adversarial payloads cause OOM, integer wraparound, or CPU exhaustion), **Performance & Memory** (Gen0/LOH stalls inflate p99 latency and GC CPU), **Correctness** (unbounded retry/parse loops hang workers), and **Ops / Cost** (auto-scaling churn and pod OOMKills).
- **Replace With**: BP-05 (`Channel.CreateBounded<T>`, explicit loop/batch limits, `checked` arithmetic, paired assertions) and BP-01 (`ArrayPool<T>` / `Span<T>` buffers hoisted outside loops).

## 5. Production Hardening & Review Checklist

- `[ ]` Profile allocation hotspots before introducing manual pooling (`ArrayPool<T>` / `PipeReader`).
- `[ ]` Always return `ArrayPool<T>` buffers in `finally` with `clearArray: true` for sensitive data.
- `[ ]` Use `MemoryOwner<T>` or `writer.WrittenMemory` so callers never accidentally read past logical length into oversized rented arrays.
- `[ ]` Set `MaximumSmallPoolFreeBytes`, `MaximumLargePoolFreeBytes`, and `ThrowExceptionOnToArray = true` on `RecyclableMemoryStreamManager`.
- `[ ]` Check `buffer.Length > MaxFrameBytes`, `result.IsCanceled`, and `result.IsCompleted` inside every `PipeReader` loop.
- `[ ]` Use `Encoding.UTF8.GetBytes` with capacity checks -- never cast `char` to `(byte)`.
- `[ ]` Replace `string.Intern` with bounded `StringPool` on any dynamic input.
- `[ ]` Use `[LoggerMessage]` and `SearchValues<T>` on hot logging/parsing paths.
- `[ ]` Enforce explicit upper bounds on every loop, queue (`Channel.CreateBounded<T>`), batch count, and parser depth, using `checked` arithmetic for size/offset math.
- `[ ]` Add paired entry/exit assertions (`ThrowIfGreaterThan`, `Debug.Assert`) and hoist buffer allocations out of tight hot-path loops.

## 6. Source Citations

- `INV-002/04`: INV-002/04: Zero-Copy & High-Perf Techniques
- `INV-007/01`: INV-007/01: Framework Enablers Catalog
- `INV-010/03`: INV-010/03: Engineering, Testing & Design Style Skills
