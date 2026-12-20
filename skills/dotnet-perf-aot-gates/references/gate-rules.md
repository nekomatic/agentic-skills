# Performance, Bounds & Native AOT Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Stage 3 Ref | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `PERF001` | `ERROR` | Anti-Pattern | `Channel.CreateUnbounded<T>` | Use `Channel.CreateBounded<T>` with explicit capacity & drop telemetry |
| `PERF002` | `WARN` | Anti-Pattern | `string.Intern` | Use bounded `StringPool` to avoid permanent heap retention |
| `PERF003` | `WARN` | Best Practice | `ArrayPool<T>.Shared.Rent` without nearby `finally` + `Return` | Always wrap rented arrays in `try/finally` (set `clearArray: true` for secrets) |
| `PERF004` | `WARN` | Best Practice | `DateTime.Now` | Inject `TimeProvider` and read UTC timestamps |
| `PERF005` | `WARN` | Anti-Pattern | `Expression.Compile` / `Reflection.Emit` / `Activator.CreateInstance` | Replace with source generators or static delegate tables for Native AOT |
| `PERF006` | `WARN` | Anti-Pattern | Dynamic-length `stackalloc` | Guard length `<= 1024` bytes or fall back to `ArrayPool<T>` |
| `PERF007` | `WARN` | Best Practice | `PublishAot` `.csproj` check | Enable `IsAotCompatible` and fail builds on `IL2026`/`IL3050` |
| `PERF008` | `WARN` | Best Practice | Heap-copying `.ToArray` / `.Substring(` on hot/stream paths | Prefer `ReadOnlySpan<T>`, `AsSpan`, `Slice`, `PipeReader`/`IBufferWriter<byte>`, or `GetReadOnlySequence` |

## False-Positive & Suppression Notes

- `PERF003` inspects a 600-character window after `.Rent(`; verify manually if returned inside a `Dispose` method.
- `PERF005` applies strictly to AOT/trimmed services; non-AOT startup-only code may accept compiled expressions.
