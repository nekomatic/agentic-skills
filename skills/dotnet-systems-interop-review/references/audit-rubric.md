# Systems, Interop & BCL Audit Rubric (`.NET 8--10`)

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs for `dotnet-systems-interop-review`.

## Contents

- [1. Native Interop, Unsafe & Ownership](#1-native-interop-unsafe--ownership)
- [2. Concurrency, Null Safety & Hygiene](#2-concurrency-null-safety--hygiene)
- [3. HybridCache, Globalization, Tokens & Time](#3-hybridcache-globalization-tokens--time)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Native Interop, Unsafe & Ownership

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `new string\s*\(.*sbyte\*`, raw `void\*`/`int\*` exports returning `null` | Check if caller supplies explicit validated length before reading | `(byte* ptr, int length)` + null/length guard + `ReadOnlySpan<byte>` |
| Anti-Pattern | `BLOCK` | `\[UnmanagedCallersOnly`, `\+\+` on static callback/class ID counters | Verify entire method body sits inside `try/catch` and uses atomic counter | `try/catch` returning status code + `Interlocked.Increment` + `System.Threading.Lock` |
| Anti-Pattern | `BLOCK` | `DangerousAddRef`, `DestroyIcon`, raw `IntPtr` OS handles, missing `_disposed` | Confirm matching `DangerousRelease` inside `try/finally` and `SafeHandle` ownership | `SafeHandle` subclass (`ReleaseHandle`), `PInvoke015`--`018` scoped `using` leases |
| Anti-Pattern | `BLOCK` | `Dispose\(` calling `.Result`/`.GetAwaiter.GetResult`, `~ClassName\(` on `sealed`, Scoped in Singleton | Confirm whether `IAsyncDisposable` can be implemented instead of sync blocking | `IAsyncDisposable` + `await using` + `CreateAsyncScope`; drop needless finalizer |
| Anti-Pattern | `CONCERNS` | `\[DllImport\(`, missing `DisableRuntimeMarshalling`, missing `DefaultDllImportSearchPaths`, `\[LibraryImport` inside `extension` | Exempt `[DllImport]` inside `#if NETFRAMEWORK` multi-target guards | `[LibraryImport]` + `DefaultDllImportSearchPaths(System32)` in `internal static partial class` |

### Minimal Bad -> Good Diff

```diff
- [UnmanagedCallersOnly]
- public static int ReadName(sbyte* raw)
- {
-     var id = _classIdCounter++;
-     var name = new string(raw); // unbounded read + uncaught exception crashes process!
-     return name.Length + id;
- }
+ [UnmanagedCallersOnly]
+ public static int ReadName(byte* ptr, int length)
+ {
+     if (ptr is null || length < 0) return -1;
+     try
+     {
+         var id = Interlocked.Increment(ref _classIdCounter);
+         ReadOnlySpan<byte> utf8 = new(ptr, length);
+         return utf8.Length + id;
+     }
+     catch
+     {
+         return -1;
+     }
+ }
```

## 2. Concurrency, Null Safety & Hygiene

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `AsyncLocal<.*(List|Dictionary|HashSet|StringBuilder)` or mutating `.Value.Prop =` | Confirm object is never replaced with a copy before mutation | Immutable `sealed record` with `ImmutableArray<T>` updated via `with` expression |
| Anti-Pattern | `BLOCK` | `null!`, `default!`, `!\.` (e.g. `selection.Parser!`), `ToString\(\).*return null` | Filter only explicitly documented third-party interop stub comments | Explicit fallback (`?? new SepParserIndexOfAny`), `Result<T, E>`/`Try*`, `string.Empty` |
| Anti-Pattern | `CONCERNS` | `string\.Intern\(`, `new TaskCompletionSource` without `RunContinuationsAsynchronously`, shared `PeriodicTimer`, custom `Avx2`/`Avx512` | Confirm `BenchmarkDotNet` evidence and portable fallback for intrinsics | Bounded `StringPool`, single `PeriodicTimer` loop, `TaskCreationOptions.RunContinuationsAsynchronously`, `TensorPrimitives` |
| Anti-Pattern | `CONCERNS` | `public class` internal helpers, mutable `{ get; set; }` DTOs, `.ToArray`/`.Substring` in hot loops | Keep `public` strictly on exported native/SDK contracts and `[UnmanagedCallersOnly]` hosts | `internal sealed`, `sealed record`/`readonly record struct`, `ReadOnlySpan<T>`, `ArrayPoolBufferWriter<T>` |

### Minimal Bad -> Good Diff

```diff
- private static readonly AsyncLocal<List<string>> _tags = new();
- internal SepParser SelectParser(ParserSelection selection)
- {
-     _tags.Value!.Add("pick"); // mutates shared reference across tasks + null-forgiving!
-     return selection.Parser!;
- }
+ private static readonly AsyncLocal<AmbientTags> _tags = new();
+ internal static SepParser SelectParser(ParserSelection selection)
+ {
+     var current = _tags.Value ?? AmbientTags.Empty;
+     _tags.Value = current with { Items = current.Items.Add("pick") };
+     return selection.Parser ?? new SepParserIndexOfAny();
+ }
```

## 3. HybridCache, Globalization, Tokens & Time

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `GetOrCreateAsync\(\$"[a-zA-Z0-9]*\{.*\}\{`, raw user input as cache key, missing `MaximumPayloadBytes` / `MaximumKeyLength` | Confirm whether inputs are validated, bounded, and length-prefixed/delimited | `$"order:v1:{tenantId.Length}:{tenantId}:{orderId}"` + input allowlist + caps |
| Anti-Pattern | `BLOCK` | `\.ToLower\(\)`, `\.ToUpper\(\)` on headers/keys/roles/SKUs; `Random\.Shared` near `token`/`key`/`otp`/`nonce`/`secret` | Allow culture-sensitive casing strictly on user-displayed UI prose | `StringComparison.Ordinal` / `OrdinalIgnoreCase`; `RandomNumberGenerator.GetItems` |
| Anti-Pattern | `CONCERNS` | `DateTime\.Now`, `TimeZoneInfo` recurring wall-clock math without DST ambiguity handling, static `SystemClock.Instance` | Exempt pure UTC event timestamps (`DateTimeOffset` + `TimeProvider`) | `NodaTime` `Instant`/`LocalDateTime`/`ZonedDateTime`, explicit DST `Resolvers`, injected `IClock` |

### Minimal Bad -> Good Diff

```diff
- var key = $"order{tenantId}{orderId}";
- if (scheme.ToLower() == "bearer") { return Random.Shared.NextInt64().ToString(); }
+ var key = $"order:v1:{tenantId.Length}:{tenantId}:{orderId}";
+ if (scheme.AsSpan().Equals("Bearer", StringComparison.OrdinalIgnoreCase))
+ {
+     return Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
+ }
```

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Keep `[DllImport]` untouched when strictly guarded by `#if NETFRAMEWORK` for downlevel multi-targets.
- `[ ]` Keep `public` on `[UnmanagedCallersOnly]` C-ABI exports, published SDK contracts, and Roslyn analyzer entry classes.
- `[ ]` Do NOT flag `DateTimeOffset` + `TimeProvider` when the domain only stores UTC timeline instants.
- `[ ]` Confirm whether `DangerousAddRef` already pairs with `DangerousRelease` inside a `try/finally` block before filing.
- `[ ]` Confirm custom `Vector128`/`Avx2` code has a portable fallback and `CheckPaddingAndIsZero` / bounds checks before dropping.
