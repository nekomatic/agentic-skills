# 05. Span Data Layout and Zero-Allocation Telemetry Paths

High-throughput logging, redaction, and span-enrichment paths run on every
request. Small allocations multiply into severe Gen 0 GC churn and tail latency.

## 1. Avoiding Hidden Allocations in Telemetry Code

| Common Pattern | Hidden Cost | Zero-Alloc Replacement |
| --- | --- | --- |
| `logger.LogDebug($"User {id}")` | Formats string even when disabled | `[LoggerMessage]` partial method |
| `activity.SetTag("k", computed)` | Evaluates & boxes when unsampled | Guard with `if (activity?.IsAllDataRequested is true)` |
| `raw.Split(',')` | Allocates `string[]` + substrings | `ReadOnlySpan<char>` slice loop (`IndexOf`) |
| `char[]` / `ContainsAny` loop | Linear scan or temp array | `static readonly SearchValues<char>` |
| `$"{prefix}:{id}"` | Intermediate allocations | `string.Create` or `stackalloc char[...]` |
| Lambda capturing local variable | `<>c__DisplayClass` heap alloc | `static` lambda passing state argument |

## 2. `SearchValues<T>` and `string.Create`

Hoist delimiter tables into `static readonly SearchValues<char>` so .NET uses
vectorized SIMD scanning when scrubbing or tokenizing telemetry strings:

```csharp
using System.Buffers;

internal static class HeaderTokenHelper
{
    private static readonly SearchValues<char> ForbiddenChars =
        SearchValues.Create("\r\n\0");

    public static bool ContainsControlChars(ReadOnlySpan<char> value) =>
        value.ContainsAny(ForbiddenChars);

    public static string BuildMetricKey(string prefix, int code) =>
        string.Create(prefix.Length + 1 + 4, (prefix, code), static (dest, state) =>
        {
            state.prefix.AsSpan().CopyTo(dest);
            dest[state.prefix.Length] = ':';
            state.code.TryFormat(dest[(state.prefix.Length + 1)..], out _, "D4");
        });
}
```

## 3. Struct Field Layout for Telemetry Context

Order fields on hot-path `readonly record struct` contexts from largest
alignment (`8` bytes) to smallest (`1` byte) to minimize padding bytes and avoid
unnecessary copies when passing across `in` / `ref readonly`:

```csharp
internal readonly record struct SpanTagEntry(
    string Key,       // 8-byte ref (64-bit)
    string Value,     // 8-byte ref (64-bit)
    long TimestampMs, // 8 bytes
    int Code,         // 4 bytes
    bool IsRedacted); // 1 byte (+ 3 padding)
```

## 4. `[Params]` Sweeps for Size Regressions

Always test hot telemetry helpers across small and large inputs (for example
`[Params(16, 128, 1024)]`). An algorithm that beats the baseline on 16 bytes
may regress badly on 1 KB headers due to branching or stack-buffer overflow.

## Checklist

- [+] Use `SearchValues<char>` for repeated delimiter/control-char scans.
- [+] Guard `SetTag` and formatting with `IsAllDataRequested` / `[LoggerMessage]`.
- [+] Prefer `static` lambdas in `string.Create` and `Propagator.Inject` callbacks.
- [-] Never `stackalloc` unbounded caller-controlled lengths (`if (len <= 256)` guard required).
