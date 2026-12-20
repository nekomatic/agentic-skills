# Lock-Free Concurrency, CPU SIMD, Modern BCL & Globalization

- **Domain**: `systems-interop-and-bcl` (Stage 3 Best-Practice Guide)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (C# `12 / 13 / 14`; strictly capped at `net10.0`)
- **Side**: Shared (Server, Worker, Client, High-Perf Libraries)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-015/02` (`P01`--`P18`)
- **Decision Counts**: **`6 [+] BP` / `4 [ ] CP` / `5 [-] AP` = `15` decisions**

---

## 1. Context & When to Apply

Modern `.NET 8 / 9 / 10` applications achieve substantial throughput, memory, and correctness wins using built-in concurrency primitives, `HybridCache`, portable SIMD (`TensorPrimitives` / `SearchValues<T>`), single-pass LINQ aggregations, zero-allocation span lookups, and explicit time-zone models -- without rolling brittle custom locks, ad-hoc caching, or naive culture-sensitive string logic.

Apply this guide when designing or reviewing:
- Lock-free state transitions, async signaling, periodic background loops, or ambient `AsyncLocal<T>` context.
- L1+L2 caching with stampede protection (`HybridCache`).
- Hot-path string/byte parsing, pooling, hashing, or vectorized numerical kernels (`Vector128`/`256`, `TensorPrimitives`).
- Data aggregation, span-keyed dictionaries, sortable IDs (`Guid.CreateVersion7`), or CSPRNG token generation.
- Cross-timezone scheduling, DST boundaries (`NodaTime` vs. `TimeZoneInfo`), and identifier comparisons.

**License & C# Hygiene Notes**:
- All cited repositories are permissive OSS: `nodatime/nodatime` (`Apache-2.0`), `nietras/Sep` (`MIT`), `dotnet/extensions` (`MIT`), `CommunityToolkit/dotnet` (`MIT`), `dotnet/AspNetCore.Docs` (`CC-BY-4.0`/`MIT`). All code snippets below are minimal, original `.NET 8--10` examples.
- **Mandatory C# Hygiene Defaults**: zero unflagged `null!`/`default!`/`!.`, immutable defaults (`sealed record`, `readonly record struct`, `ImmutableArray<T>`, `IReadOnlyList<T>`), zero-copy spans/SIMD/pooling, and `internal sealed` by default.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Title | 5-Pillar Justification Summary | Primary Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Lock-Free `Interlocked`, Safe `TCS` & `System.Threading.Lock` | Correctness `[+]`, Perf `[+]`: prevents sync continuation hijacking and multi-word races with minimal allocation. | `P14`, official MS Learn |
| `BP-02` | `[+]` | `PeriodicTimer` + Bounded `Parallel.ForEachAsync` | Correctness `[+]`, Ops `[+]`: drift-free polling, bounded concurrency, deterministic `FakeTimeProvider` tests. | `dotnet/extensions @ 8205ed0` (`P05`), `P16` |
| `BP-03` | `[+]` | `HybridCache` Stampede Guard & Payload/Key Caps | Security/DoS `[+]`, Perf `[+]`: single-flight partitioned locks, `1 MiB` payload & `1024`-char key caps. | `dotnet/extensions @ 8205ed0` (`P01`--`P03`) |
| `BP-04` | `[+]` | Zero-Copy Pooling (`ArrayPoolBufferWriter`, `StringPool`, `HashCode<T>`) | Memory `[+]`, AOT `[+]`: eliminates unbounded `string.Intern`, LOH copies, and JIT-unfriendly boxing. | `CommunityToolkit/dotnet @ b135626` (`P08`--`P10`) |
| `BP-05` | `[+]` | Modern `.NET 8--10` BCL (`CountBy`, `LeftJoin`, `AlternateLookup`, `Guid` v7, CSPRNG) | Perf `[+]`, Security `[+]`: single-pass LINQ, zero-alloc span lookups, B-tree friendly IDs, CSPRNG tokens. | `P17`, official MS Learn |
| `BP-06` | `[+]` | `StringComparison.Ordinal` & Explicit `NodaTime` DST Resolvers | Correctness `[+]`, Maintainability `[+]`: kills Turkish-I bugs and silent DST gap/overlap miscalculations. | `nodatime/nodatime @ a0daa7b` (`P11`--`P13`) |
| `CP-01` | `[ ]` | Portable SIMD (`TensorPrimitives`/`SearchValues`) vs. `Vector128/256` | Perf `[+]`, Portability `[+]`, Maintenance `[ ]`: start portable; drop to vectors only after profiling. | `INV-015/02` Sec. 3.2 |
| `CP-02` | `[ ]` | Architecture-Specific Intrinsics & `[SkipLocalsInit]` Dispatch | Perf `[+]`, Safety/Maint `[-]`: requires `CheckPaddingAndIsZero`, `IsAddressLessThan`, and `BenchmarkDotNet` proof. | `nietras/Sep @ ccee22b` (`P06`, `P07`) |
| `CP-03` | `[ ]` | `NodaTime` vs. BCL `DateTimeOffset`/`TimeZoneInfo` | Correctness `[+]`, Deps `[ ]`: choose `NodaTime` for recurring zoned business rules; BCL suffices for UTC timestamps. | `nodatime/nodatime @ a0daa7b` (`P11`--`P13`) |
| `CP-04` | `[ ]` | `HybridCache` Keyed L2 & `ReportTagMetrics` Controls | Ops `[+]`, Cost/Cardinality `[ ]`: keep tag metrics off high-cardinality or sensitive keys. | `dotnet/extensions @ 8205ed0` (`P02`, `P03`) |
| `AP-01` | `[-]` | Mutating Reference Objects Inside `AsyncLocal<T>` | Correctness `[-]`: leaks state across sibling async flows sharing the same object reference. | `P15`, official MS Learn |
| `AP-02` | `[-]` | Ambiguous `HybridCache` Keys & Unvalidated User-Input Key DoS | Security `[-]`, Correctness `[-]`: cross-entity collisions (`order42123`) and cache saturation attacks. | `dotnet/AspNetCore.Docs @ 52ce13b` (`P04`) |
| `AP-03` | `[-]` | Culture-Sensitive `.ToLower()` & `Random.Shared` Security Tokens | Security `[-]`, Correctness `[-]`: Turkish-I auth bypasses and predictable PRNG tokens. | `P18`, official MS Learn |
| `AP-04` | `[-]` | Unbounded `string.Intern`, Concurrent `PeriodicTimer` & Unflagged `TCS` | Stability `[-]`, Deadlock `[-]`: memory leaks, runtime exceptions, and hijacked producer threads. | `P08`, `P14`, `P16` |
| `AP-05` | `[-]` | Null-Forgiving `selection.Parser!` & Un-Profiled Intrinsics | Maintainability `[-]`, Correctness `[-]`: masks fallback invariants and multiplies platform bug surface. | `nietras/Sep @ ccee22b` (`P06`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Lock-Free `Interlocked`, Safe `TaskCompletionSource` & `System.Threading.Lock`

- **Why Best Practice**: Use `Interlocked` for single-word atomic state flags/counters (zero allocation, lock-free), `TaskCreationOptions.RunContinuationsAsynchronously` on every `TaskCompletionSource<T>` (prevents caller-thread hijacking and reentrancy deadlocks), `SemaphoreSlim` for bounded async gates (`WaitAsync(ct)` + `finally { Release(); }`), and `.NET 9+` `System.Threading.Lock` for short synchronous multi-field critical sections.
- **Why Not Alternatives**: Bare `bool` flags race under CPU reordering; default `TaskCompletionSource` runs awaiting continuations inline on the signaling thread; `lock (this)` or `await` inside `lock` causes deadlocks/compiler errors.

```csharp
// Original .NET 8-10 pattern: lock-free single-shot signal + System.Threading.Lock (.NET 9+)
internal sealed class SingleShotSignal
{
    private readonly TaskCompletionSource<bool> _tcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _signaled;

    internal Task WaitAsync(CancellationToken ct) => _tcs.Task.WaitAsync(ct);

    internal bool TrySignal() =>
        Interlocked.Exchange(ref _signaled, 1) == 0 && _tcs.TrySetResult(true);
}
```

### `[+] BP-02`: `PeriodicTimer` + Bounded `Parallel.ForEachAsync` + `FakeTimeProvider`

- **Why Best Practice**: `PeriodicTimer(period, timeProvider)` avoids overlapping timer callbacks and integrates seamlessly with `FakeTimeProvider` (`dotnet/extensions @ 8205ed0`, `FakeTimeProvider.cs` L16--L85, `P05` -- note its C# 14 `field` guard and `volatile int _wakeWaitersGate`). Pairing it with `Parallel.ForEachAsync` and an explicit `MaxDegreeOfParallelism` caps downstream fan-out cleanly.
- **Why Not Alternatives**: `Task.WhenAll(items.Select(work))` launches unbounded concurrency against APIs/DBs; `System.Timers.Timer` risks overlapping ticks on thread-pool threads.

```csharp
internal static class BatchScheduler
{
    internal static async Task RunLoopAsync(
        IReadOnlyList<Uri> endpoints,
        Func<Uri, CancellationToken, ValueTask> probeAsync,
        TimeProvider clock,
        CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15), clock);
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = 4,
            CancellationToken = ct,
        };

        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            await Parallel.ForEachAsync(endpoints, options, probeAsync).ConfigureAwait(false);
    }
}
```

### `[+] BP-03`: `HybridCache` Stampede Protection & Payload/Key Caps

- **Why Best Practice**: `dotnet/extensions @ 8205ed0` (`DefaultHybridCache.Stampede.cs` L14--L94, `HybridCacheOptions.cs` L53--L79, `P01`--`P03`) combines fast-path `ConcurrentDictionary.TryGetValue` with rare partitioned locking so only **one** factory executes per missing key under concurrent bursts, while enforcing `MaximumPayloadBytes` (default `1 MiB`) and `MaximumKeyLength` (default `1024`) to bound memory and Redis/L2 pressure.
- **Why Not Alternatives**: Hand-rolled `IMemoryCache` + `IDistributedCache` + global `SemaphoreSlim` serializes unrelated keys and routinely drops exception/cancellation propagation on waiting callers.

```csharp
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

internal sealed record CatalogEntry(string Sku, decimal Price);

internal static class CacheSetup
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHybridCache(opts =>
        {
            opts.MaximumPayloadBytes = 1024 * 1024; // 1 MiB cap
            opts.MaximumKeyLength = 512;
            opts.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(10),
                LocalCacheExpiration = TimeSpan.FromMinutes(2),
            };
        });
    }

    internal static ValueTask<CatalogEntry> GetAsync(
        HybridCache cache,
        string tenantId,
        string sku,
        Func<CancellationToken, ValueTask<CatalogEntry>> load,
        CancellationToken ct)
    {
        // Delimited unambiguous key prevents ("42","123") vs ("421","23") collision:
        var key = $"catalog:v1:{tenantId.Length}:{tenantId}:{sku}";
        return cache.GetOrCreateAsync(key, load, cancellationToken: ct);
    }
}
```

### `[+] BP-04`: Zero-Copy Buffer & Bounded String Pooling

- **Why Best Practice**: `CommunityToolkit/dotnet @ b135626` (`StringPool.cs` L27--L95, `ArrayPoolBufferWriter{T}.cs` L32--L89, `HashCode{T}.cs` L29--L76, `P08`--`P10`) provides reusable, bounded, AOT-safe building blocks:
  - Bounded `StringPool` (LFU eviction) deduplicates repeated `ReadOnlySpan<char>` tokens without permanent memory leaks.
  - `ArrayPoolBufferWriter<T>` implements `IBufferWriter<T>` + `IMemoryOwner<T>` over `ArrayPool<T>.Shared` (zero LOH churn when disposed).
  - `RuntimeHelpers.IsReferenceOrContainsReferences<T>()` lets JIT/AOT fold dead branches on unmanaged spans during hashing/serialization.
- **Why Not Alternatives**: Unbounded `string.Intern(...)` pins strings for the entire process lifetime (memory DoS on untrusted input); `new MemoryStream()` + `.ToArray()` copies payloads repeatedly.

```csharp
using CommunityToolkit.HighPerformance.Buffers;

internal static class SpanPoolHelper
{
    internal static string InternBounded(StringPool pool, ReadOnlySpan<char> token) =>
        pool.GetOrAdd(token);

    internal static void WriteFramed(Action<ArrayPoolBufferWriter<byte>> encode, Action<ReadOnlySpan<byte>> send)
    {
        using var writer = new ArrayPoolBufferWriter<byte>(initialCapacity: 512);
        encode(writer);
        send(writer.WrittenSpan);
    }
}
```

### `[+] BP-05`: Modern `.NET 8--10` BCL Fast Paths

- **Why Best Practice**: Prefer first-party `.NET 8--10` APIs over allocation-heavy legacy idioms (`P17`):
  - **`.NET 9+` LINQ**: `CountBy`, `AggregateBy`, `Index` (single-pass; zero intermediate `IGrouping` allocations).
  - **`.NET 10` LINQ**: `LeftJoin` and `RightJoin` (method syntax; EF Core 10 translates directly to SQL `LEFT`/`RIGHT JOIN`).
  - **`.NET 9+` collections**: `OrderedDictionary<TKey, TValue>` (strongly typed O(1) + insertion order) and `dict.GetAlternateLookup<ReadOnlySpan<char>>()` (zero-allocation lookups).
  - **`.NET 9+` IDs**: `Guid.CreateVersion7()` (RFC 9562 time-ordered UUIDs for clustered B-tree index locality).
  - **`.NET 8+` crypto randomness**: `RandomNumberGenerator.GetItems<T>(alphabet, length)` for OTPs, tokens, and nonces.

```csharp
using System.Numerics.Tensors;
using System.Security.Cryptography;

internal static class ModernBclHelpers
{
    internal static int LookupSpan(Dictionary<string, int> counts, ReadOnlySpan<char> key) =>
        counts.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out var val) ? val : 0;

    internal static IReadOnlyList<KeyValuePair<string, int>> CountByKey(IEnumerable<string> keys) =>
        keys.CountBy(static k => k, StringComparer.Ordinal).ToArray();

    internal static float Similarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right) =>
        TensorPrimitives.CosineSimilarity(left, right);

    internal static Guid NewSortableId() => Guid.CreateVersion7();

    internal static string NewToken(int length)
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return string.Create(length, alphabet, static (dst, src) =>
            RandomNumberGenerator.GetItems(src.AsSpan(), dst));
    }
}
```

### `[+] BP-06`: Culture-Safe Comparisons & Explicit `NodaTime` DST Resolvers

- **Why Best Practice**: Machine identifiers (HTTP headers, JSON keys, roles, SKUs, file extensions) MUST use `StringComparison.Ordinal` / `OrdinalIgnoreCase` (or `StringComparer.Ordinal*`) to stay immune to locale quirks (`tr-TR` Turkish-I). For zoned business schedules, `nodatime/nodatime @ a0daa7b` (`ZonedDateTime.cs` L54--L90, `Resolvers.cs` L24--L94, `SystemClock.cs` L17--L38, `P11`--`P13`) separates `Instant`, `LocalDateTime`, and `ZonedDateTime` and forces explicit DST gap/overlap `Resolvers` (`ReturnEarlier`, `ReturnLater`, `ThrowWhenAmbiguous`, `ReturnForwardShifted`) plus injectable `IClock` (or BCL `TimeProvider`).

```csharp
using NodaTime;
using NodaTime.TimeZones;

internal sealed class ScheduleResolver(IClock clock, DateTimeZone zone)
{
    private static readonly ZoneLocalMappingResolver StrictResolver =
        Resolvers.CreateMappingResolver(Resolvers.ReturnForwardShifted, Resolvers.ReturnEarlier);

    internal Instant Now() => clock.GetCurrentInstant();

    internal ZonedDateTime ResolveLocal(LocalDateTime local) =>
        zone.ResolveLocal(local, StrictResolver);

    internal static bool IsBearerScheme(ReadOnlySpan<char> scheme) =>
        scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase);
}
```

---

### `[ ] CP-01`: Portable SIMD (`TensorPrimitives`/`SearchValues<T>`) vs. `Vector128`/`256`

- **Apply Only When**: Profiling identifies a CPU-bound loop scanning bytes/chars or performing vector math over spans.
- **Do NOT Apply When**: Code is I/O-bound (DB/HTTP/disk) or runs infrequently; readability beats speculative vectorization.
- **Why Conditional**: Start with `TensorPrimitives` (`System.Numerics.Tensors`) and `SearchValues<T>` (`System.Buffers`, multi-string search in `.NET 9+`) -- both offer built-in portable fallbacks and near-zero maintenance cost. Move to `Vector128<T>`/`Vector256<T>` only after `BenchmarkDotNet` confirms a bottleneck.

### `[ ] CP-02`: Architecture-Specific Intrinsics (`Avx2`/`Avx512BW`/`AdvSimd`) & `[SkipLocalsInit]`

- **Apply Only When**: Maintaining specialized zero-alloc library kernels (`nietras/Sep @ ccee22b`, `SepParserVector256NrwCmpExtMsbTzcnt.cs` L12--L95, `P07`) verified across x64 and ARM64 CI runners with `IsTrimmable=true` and `IsAotCompatible=true`.
- **Do NOT Apply When**: Building typical ASP.NET Core / worker / business apps without cross-architecture SIMD fuzz tests.
- **Why Conditional**: `nietras/Sep` demonstrates empirical ordering (`Avx512To2x256To512` beating naive `Avx512` due to mask-register codegen) -- **but** demands explicit buffer padding (`CheckPaddingAndIsZero`), `Unsafe.IsAddressLessThan` bounds discipline, and a safe portable fallback (`SepParserIndexOfAny`).

### `[ ] CP-03`: `NodaTime` vs. BCL `DateTimeOffset` + `TimeZoneInfo`

- **Apply Only When**: Choose **`NodaTime`** (Apache-2.0) when handling recurring calendar rules, user-facing time zones, IANA IDs across OSes, or DST gap/overlap billing logic.
- **Do NOT Apply When**: Storing purely UTC timeline instants (`CreatedAt`, event logs, JWT `exp`) where BCL `DateTimeOffset` + `TimeProvider` + `FakeTimeProvider` add zero external package dependencies.
- **Why Conditional**: Avoids an extra dependency for UTC-only apps while guaranteeing strict compile-time separation of wall-clock vs. instant types for scheduling domains.

### `[ ] CP-04`: `HybridCache` Keyed L2 & `ReportTagMetrics` Cardinality Control

- **Apply Only When**: Running multi-instance services needing an L2 distributed cache (`IDistributedCache` keyed registration) alongside L1 memory (`P02`, `P03`).
- **Do NOT Apply When**: Running a single-node app (L1-only suffices) or attaching user/order IDs as `HybridCache` tag metrics (`ReportTagMetrics = true` causes high-cardinality OTel metric explosions or leaks sensitive tag names).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Mutating Reference Objects Inside `AsyncLocal<T>`

- **What It Looks Like**: Storing a mutable `List<string>` or `Dictionary<string, object>` inside `AsyncLocal<T>` and calling `.Add(...)` inside a child `Task`.
- **Why It Is a Bad Practice**: `ExecutionContext` copies the **reference**, not the object graph (`P15`). Mutating in place leaks correlation tags or tenant claims across sibling concurrent tasks!
- **Replace With**: Immutable `internal sealed record AmbientScope(string CorrelationId, ImmutableArray<string> Tags)` swapped atomically via `holder.Value = current with { Tags = current.Tags.Add(tag) }`.

### `[-] AP-02`: Ambiguous `HybridCache` Keys & Unvalidated User-Input Key DoS

- **What It Looks Like**: Concatenating raw parameters (`$"order{tenantId}{orderId}"`) or forwarding unbounded user strings straight into `HybridCache.GetOrCreateAsync(userInput, ...)` (`dotnet/AspNetCore.Docs @ 52ce13b`, `hybrid.md` L48--L88, `P04`).
- **Why It Is a Bad Practice**: `("42", "123")` collides with `("421", "23")` (cross-tenant data leak!), and arbitrary user keys saturate L1 RAM and L2 Redis.
- **Replace With**: Length-prefixed or fixed-delimiter versioned keys (`$"order:v1:{tenantId.Length}:{tenantId}:{orderId}"`), strict input validation, and `MaximumKeyLength` caps (`BP-03`).

### `[-] AP-03`: Culture-Sensitive `.ToLower()` & `Random.Shared` Security Tokens

- **What It Looks Like**: `if (header.ToLower() == "bearer")` or `Random.Shared.GetItems(alphabet, 32)` for password resets / API keys (`P18`).
- **Why It Is a Bad Practice**: Under Turkish locale (`tr-TR`), `"I".ToLower()` produces dotless `'i'` (`U+0131`), breaking auth/header comparisons. `Random.Shared` is a non-cryptographic PRNG whose outputs can be predicted.
- **Replace With**: `StringComparison.OrdinalIgnoreCase` and `RandomNumberGenerator.GetItems(...)` (`BP-05`, `BP-06`).

### `[-] AP-04`: Unbounded `string.Intern`, Concurrent `PeriodicTimer` & Unflagged `TCS`

- **What It Looks Like**: Calling `string.Intern(untrustedHeader)`, calling `timer.WaitForNextTickAsync()` from two concurrent tasks, or constructing `new TaskCompletionSource<bool>()` without `RunContinuationsAsynchronously`.
- **Why It Is a Bad Practice**: Unbounded memory leak, runtime `InvalidOperationException` (single-waiter contract violation), and inline continuation hijacking/deadlocks (`P08`, `P14`, `P16`).
- **Replace With**: Bounded `StringPool` (`BP-04`), single consumer loop around `PeriodicTimer` (`BP-02`), and `TaskCreationOptions.RunContinuationsAsynchronously` (`BP-01`).

### `[-] AP-05`: Null-Forgiving `selection.Parser!` Fallback & Un-Profiled Intrinsics

- **What It Looks Like**: `nietras/Sep @ ccee22b` (`SepParserFactory.cs` L36, `P06`) returns `selection.Parser!` relying on implicit invariant that a fallback always matched.
- **Why It Is a Bad Practice**: Turns a broken invariant into a `NullReferenceException` instead of a clean compile-time fallback.
- **Replace With**: Explicit non-null fallback: `return selection.Parser ?? new SepParserIndexOfAny();` (and gate custom SIMD intrinsics strictly behind `BenchmarkDotNet` evidence).

---

## 5. Production Hardening & Review Checklist

- `[ ]` Every `TaskCompletionSource<T>` specifies `TaskCreationOptions.RunContinuationsAsynchronously`.
- `[ ]` Every `PeriodicTimer` has **one** reader loop and receives an injected `TimeProvider`.
- `[ ]` Every `Parallel.ForEachAsync` sets an explicit `MaxDegreeOfParallelism` and passes `CancellationToken`.
- `[ ]` Every `AsyncLocal<T>` holds strictly immutable `sealed record` / `readonly record struct` / `ImmutableArray<T>` values.
- `[ ]` `HybridCache` keys use unambiguous delimiters/lengths, validated inputs, and bounded `MaximumPayloadBytes` / `MaximumKeyLength`.
- `[ ]` `ArrayPoolBufferWriter<T>` and pooled buffers are always disposed/returned in `finally`; bounded `StringPool` replaces `string.Intern`.
- `[ ]` All identifier comparisons specify `StringComparison.Ordinal` or `OrdinalIgnoreCase`; all security tokens use `RandomNumberGenerator`.
- `[ ]` Multi-timezone scheduling uses `NodaTime` with explicit DST `Resolvers` and injected `IClock` (no static `DateTime.UtcNow` / `SystemClock.Instance`).
- `[ ]` Zero unflagged `null!`, `default!`, or `!.`; `internal sealed` by default; strictly `.NET 8 / 9 / 10`.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-015/02` (`P01`--`P18`)
  - `nodatime/nodatime` (`main @ a0daa7b`, Apache-2.0)
  - `nietras/Sep` (`main @ ccee22b`, MIT)
  - `dotnet/extensions` (`main @ 8205ed0`, MIT)
  - `CommunityToolkit/dotnet` (`main @ b135626`, MIT)
  - `dotnet/AspNetCore.Docs` (`main @ 52ce13b`, CC-BY-4.0 / MIT)
