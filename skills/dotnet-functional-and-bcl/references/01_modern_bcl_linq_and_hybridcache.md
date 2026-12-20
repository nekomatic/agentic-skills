# Modern BCL: LINQ, Lookups, `HybridCache`, IDs & Pooling (.NET 8--10)

## Contents

- [1. `.NET 9/10` Single-Pass LINQ & Outer Joins](#1-net-910-single-pass-linq--outer-joins)
- [2. `OrderedDictionary<K, V>`, `AlternateLookup` & `SearchValues`](#2-ordereddictionaryk-v-alternatelookup--searchvalues)
- [3. `Guid.CreateVersion7()` & `RandomNumberGenerator.GetItems`](#3-guidcreateversion7--randomnumbergeneratorgetitems)
- [4. `HybridCache`: Stampede Protection, Caps & L2](#4-hybridcache-stampede-protection-caps--l2)
- [5. Testing `HybridCache` with `FakeTimeProvider`](#5-testing-hybridcache-with-faketimeprovider)
- [6. `ArrayPoolBufferWriter<T>`, Bounded `StringPool` & Span Hashing](#6-arraypoolbufferwritert-bounded-stringpool--span-hashing)
- [7. Anti-Patterns & Checklist](#7-anti-patterns--checklist)

## 1. `.NET 9/10` Single-Pass LINQ & Outer Joins

`.NET 9` added `CountBy`, `AggregateBy`, and `Index`, removing intermediate
`IGrouping<TKey, TElement>` allocations. `.NET 10` added `LeftJoin` and
`RightJoin` in method syntax (translating cleanly to SQL joins in EF Core 10).

```csharp
internal sealed record SaleLine(string Category, decimal Amount);
internal sealed record Customer(int Id, string Name);
internal sealed record Order(int CustomerId, decimal Total);
internal sealed record CustomerOrderView(string CustomerName, decimal Total);

internal static class SalesSummaries
{
    internal static IReadOnlyList<KeyValuePair<string, int>> CountPerCategory(
        IEnumerable<SaleLine> lines) =>
        [.. lines.CountBy(static l => l.Category, StringComparer.Ordinal)];

    internal static IReadOnlyList<KeyValuePair<string, decimal>> TotalPerCategory(
        IEnumerable<SaleLine> lines) =>
        [.. lines.AggregateBy(
            keySelector: static l => l.Category,
            seed: 0m,
            func: static (total, line) => total + line.Amount,
            keyComparer: StringComparer.Ordinal)];

    internal static IReadOnlyList<(int Position, string Category)> IndexedCategories(
        IEnumerable<SaleLine> lines) =>
        [.. lines.Index().Select(static entry => (entry.Index, entry.Item.Category))];

    // .NET 10+ (guard with #if NET10_0_OR_GREATER in multi-targeted libraries)
    internal static IReadOnlyList<CustomerOrderView> CustomersWithOptionalOrders(
        IEnumerable<Customer> customers,
        IEnumerable<Order> orders) =>
        [.. customers.LeftJoin(
            orders,
            outerKeySelector: static c => c.Id,
            innerKeySelector: static o => o.CustomerId,
            resultSelector: static (c, o) => new CustomerOrderView(c.Name, o?.Total ?? 0m))];
}
```

Always pass `StringComparer.Ordinal` (or `OrdinalIgnoreCase`) for string keys.

## 2. `OrderedDictionary<K, V>`, `AlternateLookup` & `SearchValues`

- **`OrderedDictionary<TKey, TValue>` (`.NET 9+`)**: Generic O(1) lookup with
  deterministic insertion order, replacing boxed
  `System.Collections.Specialized.OrderedDictionary` and paired `List + Dictionary`.
- **`GetAlternateLookup<ReadOnlySpan<char>>` (`.NET 9+`)**: Queries
  `Dictionary<string, TValue>`, `HashSet<string>`, and `FrozenDictionary`
  without allocating a `.ToString()` key. Requires `StringComparer.Ordinal` or
  `OrdinalIgnoreCase` (use `TryGetAlternateLookup` if comparer is unknown).
- **`SearchValues<T>` (`.NET 8+`, multi-string `SearchValues.Create(ReadOnlySpan<string>, StringComparison)` in `.NET 9+`)**:
  Vectorized SIMD membership/substring scanning for allowlists, delimiters, and
  protocol header validation. Store as `static readonly` fields.

```csharp
using System.Buffers;

internal static class LookupHelpers
{
    private static readonly SearchValues<char> SafeSlugChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789-");

    internal static bool IsValidSlug(ReadOnlySpan<char> value) =>
        !value.IsEmpty && value.IndexOfAnyExcept(SafeSlugChars) < 0;

    internal static void Increment(Dictionary<string, int> counts, ReadOnlySpan<char> key)
    {
        var lookup = counts.GetAlternateLookup<ReadOnlySpan<char>>();
        if (lookup.TryGetValue(key, out int existing))
        {
            lookup[key] = existing + 1;
        }
        else
        {
            lookup[key] = 1; // Allocates string only on first insert.
        }
    }
}
```

## 3. `Guid.CreateVersion7()` & `RandomNumberGenerator.GetItems`

- **`Guid.CreateVersion7()` (`.NET 9+`)**: Time-ordered 48-bit Unix millisecond
  timestamp prefix plus random bits. Reduces B-tree page splits and index
  fragmentation compared to random `Guid.NewGuid()` (UUIDv4). Pass an explicit
  `DateTimeOffset` overload (`Guid.CreateVersion7(timeProvider.GetUtcNow())`) in
  deterministic tests. Never use UUIDv7 alone as a secret bearer token because
  its timestamp is predictable.
- **`RandomNumberGenerator.GetItems<T>` (`.NET 8+`)**: Cryptographically secure
  sampling directly into `Span<char>` / `Span<byte>` via `string.Create`. Never
  use `Random.Shared` for OTPs, reset tokens, API keys, or CSRF nonces.

```csharp
using System.Security.Cryptography;

internal static class TokenFactory
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    internal static string CreateOtp(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        return string.Create(length, Alphabet, static (destination, source) =>
            RandomNumberGenerator.GetItems(source.AsSpan(), destination));
    }
}
```

## 4. `HybridCache`: Stampede Protection, Caps & L2

`Microsoft.Extensions.Caching.Hybrid` (`HybridCache`) unifies L1 in-memory and
optional L2 distributed caches with built-in single-flight stampede protection
for concurrent misses on the same key.

```csharp
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

internal static class CacheRegistration
{
    internal static IServiceCollection AddBoundedAppCache(this IServiceCollection services)
    {
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 1024 * 1024; // 1 MiB cap per entry
            options.MaximumKeyLength = 512;
            options.ReportTagMetrics = false; // Avoid high-cardinality OTel tag explosion
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(10),
                LocalCacheExpiration = TimeSpan.FromMinutes(2)
            };
        });

        return services;
    }
}
```

Key design rules:
- Use unambiguous versioned, length-prefixed keys:
  `$"order:v1:{tenantId.Length}:{tenantId}:{orderId}"` -- never
  `$"order{tenantId}{orderId}"`, which collides across `("42", "123")` and
  `("421", "23")`.
- Validate untrusted user inputs before using them in keys so arbitrary strings
  cannot exhaust L1/L2 memory.
- Pass `CancellationToken` to `GetOrCreateAsync` and avoid storing mutable
  shared objects directly in L1 without immutable DTOs (or serialization).
- For L2 under Native AOT, supply a source-generated
  `IHybridCacheSerializerFactory` backed by `JsonSerializerContext`.
- Use `RemoveByTagAsync` for coarse logical invalidation (for example
  `"tenant:42"`), keeping `ReportTagMetrics = false` whenever tags carry entity
  or user IDs.

## 5. Testing `HybridCache` with `FakeTimeProvider`

Register `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing` so
expiration and L1/L2 refresh tests advance instantaneously with zero
`Task.Delay` flakiness.

```csharp
// Test setup concept:
// var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero));
// services.AddSingleton<TimeProvider>(fakeTime);
// services.AddHybridCache(...);
// fakeTime.Advance(TimeSpan.FromMinutes(3));
```

## 6. `ArrayPoolBufferWriter<T>`, Bounded `StringPool` & Span Hashing

From `CommunityToolkit.HighPerformance`:

- **`ArrayPoolBufferWriter<T>`**: Implements `IBufferWriter<T>` and
  `IMemoryOwner<T>` over `ArrayPool<T>.Shared`. Always wrap in `using var` and
  never retain `WrittenSpan` / `WrittenMemory` after `Dispose`.
- **`StringPool`**: Fixed-capacity LFU cache deduplicating repeated
  `ReadOnlySpan<char>` tokens (headers, CSV columns, protocol tags). Replaces
  unbounded `string.Intern`, which pins untrusted strings for the process life.
- **`HashCode<T>.Combine(ReadOnlySpan<T>)`**: Fast vectorized hashing of
  unmanaged spans without element-by-element loops.

## 7. Anti-Patterns & Checklist

| Defect | Risk | Fix |
| --- | --- | --- |
| `$"item{tenant}{id}"` | Cross-tenant cache collision | `$"item:v1:{tenant.Length}:{tenant}:{id}"` |
| Unbounded `ReportTagMetrics = true` | OTel cardinality explosion | Keep `false` for entity/user tags |
| `Random.Shared` for OTPs | Predictable token forgery | `RandomNumberGenerator.GetItems` |
| `string.Intern(header)` | Monotonic permanent heap growth | Bounded `StringPool(maxCapacity)` |
| `dict.TryGetValue(span.ToString(), out _)` | Hot-path string allocation | `GetAlternateLookup<ReadOnlySpan<char>>()` |

- [ ] `CountBy`/`AggregateBy`/`Index` used on `.NET 9+`; `LeftJoin`/`RightJoin` on `.NET 10`.
- [ ] String lookups use `StringComparer.Ordinal*` and `GetAlternateLookup` where hot.
- [ ] `HybridCache` sets `MaximumPayloadBytes`, `MaximumKeyLength`, and `ReportTagMetrics = false`.
- [ ] Security tokens use CSPRNG; sortable DB keys use `Guid.CreateVersion7()`.
- [ ] Pooled buffers (`ArrayPoolBufferWriter<T>`) are disposed deterministically via `using var`.
