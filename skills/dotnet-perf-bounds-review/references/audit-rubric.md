# Performance, Bounds & Functional C# Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Zero-Copy Pipelines, Pooling & `TigerStyle` Bounds](#1-zero-copy-pipelines-pooling--tigerstyle-bounds)
- [2. Functional C# & Boundary Parsing](#2-functional-c--boundary-parsing)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Zero-Copy Pipelines, Pooling & `TigerStyle` Bounds

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement (Best Practice) |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Copying `name.Length` chars into pooled buffer without capacity check, casting `(byte)char`, or retaining oversized `1 MB` `ObjectPool` buffers | Check `GetByteCount` vs. buffer length and `TryReset` | `Encoding.UTF8.GetBytes` with explicit bounds check; `ArrayPool<byte>` / `RecyclableMemoryStreamManager` |
| Anti-Pattern | `BLOCK` | `string.Intern(headerOrRoute)` on untrusted or unbounded dynamic input | Confirm input is NOT drawn from a tiny compile-time constant set | `CommunityToolkit.HighPerformance.Buffers.StringPool` (bounded) or frozen dictionary |
| Anti-Pattern | `BLOCK` | Returning or storing `writer.WrittenMemory`, `ms.GetReadOnlySequence`, or rented `byte[]` past `Dispose` / `ArrayPool.Return` (or omitting `clearArray: true` on secrets/PII) | Trace lifetime across `await`, `Task.Run`, and `return` statements | Finish all reads inside `using`/`try-finally` or copy (`ToArray`); pass `clearArray: true` for secrets |
| Anti-Pattern | `BLOCK` | `Channel.CreateUnbounded<T>`, loops over attacker-controlled counts without upper cap, unchecked offset/size `+`, or heap/closure/boxing allocs inside tight framing loops (`TigerStyle` / NASA Power of 10) | Verify whether loop is bounded by a constant or validated `ThrowIfGreaterThan` | `CreateBounded<T>`, explicit max counts, `checked` arithmetic, paired `Debug.Assert`, hoisted buffers |

## 2. Functional C# & Boundary Parsing

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement (Best Practice) |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `observable.ToAsyncEnumerable` feeding HTTP/SSE/`IAsyncEnumerable<T>` responses (unbounded `ConcurrentQueue<T>`) | Confirm source is push-based `IObservable<T>` | Bounded `Channel<T>` (`DropOldest` or `Wait`) exposing `Reader.ReadAllAsync(ct)` |
| Anti-Pattern | `BLOCK` | `LanguageExt` v5 `Validation<F, A>` with custom `F` lacking verified `Monoid<F>` (throws runtime `TypeLoadException`) | Inspect `F` type argument and unit tests | Use `Seq<Error>`, `ErrorOr<T>`, or `.NET 10` `AddValidation` |
| Anti-Pattern | `CONCERNS` | `CSharpFunctionalExtensions` `ReadResultAsync` calling `ReadAsStringAsync` without `CancellationToken` or max-byte cap and embedding raw upstream bodies in `Result.Failure` | Check whether upstream body is truncated/sanitized | Bounded read + sanitized `ApiError` record + `CancellationToken` |
| Anti-Pattern | `CONCERNS` | Shotgun parsing & primitive obsession (`string sku`, `string email`, `Guid id` passed unvalidated with scattered `IsNullOrWhiteSpace` checks) | Confirm whether types are already validated at HTTP/gRPC boundary | *Parse, Don't Validate* `readonly record struct` / `Vogen` IDs at edge; pure Functional Core |

### Minimal Bad -> Good Diff (Original `.NET 8--10` `TigerStyle` + Zero-Copy Pool Lifetime)

```diff
- var buf = ArrayPool<byte>.Shared.Rent(len);
- WriteToken(buf, secret);
- ArrayPool<byte>.Shared.Return(buf);
- return buf.AsMemory(0, len); // Use-after-return + secret leak!
+ var buf = ArrayPool<byte>.Shared.Rent(len);
+ try
+ {
+     int written = WriteToken(buf.AsSpan(0, len), secret);
+     Debug.Assert(written >= 0 && written <= len);
+     destination.Write(buf.AsSpan(0, written)); // write to IBufferWriter<byte> (zero extra copy)
+ }
+ finally { ArrayPool<byte>.Shared.Return(buf, clearArray: true); }
```

## 3. Conditional Boundary Checks

- **`PipeReader`**: Flag `CONCERNS` if missing `result.IsCanceled`, `buffer.Length > MaxFrameBytes`, or calling `AdvanceTo(buffer.Start, buffer.Start)` (infinite spin).
- **`Nerdbank.Streams` `MultiplexingStream`**: Flag `CONCERNS` if exposed without underlying TLS, auth, and per-channel limits.
- **DOD / Init-Only Zero-Alloc SoA**: Flag `INFO` if applied unnecessarily to low-traffic CRUD endpoints; verify capacity validation on startup.
- **`LanguageExt` v5**: Flag `CONCERNS` if used with `<PublishAot>true</PublishAot>` (no `IsAotCompatible` flag) or beta API churn.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `string.Intern` is NOT strictly on a small fixed startup allowlist before filing.
- `[ ]` Confirm `ArrayPool.Return` actually omits `try/finally` or `clearArray: true` (for sensitive data) before filing.
- `[ ]` Confirm `RecyclableMemoryStreamManager` sets `MaximumSmallPoolFreeBytes`, `MaximumLargePoolFreeBytes`, and `ThrowExceptionOnToArray = true`.
- `[ ]` Confirm `Dunet` union `Match(...)` calls do NOT hide new error cases behind catch-all `_ =>` arms.
