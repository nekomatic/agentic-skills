# 08. TigerStyle Bounds, DOD Criteria & 6-Phase Optimization Pipeline

## Contents

1. [Normative TigerStyle & Safety-Critical C# Rules (`RFC 2119`)](#1-normative-tigerstyle--safety-critical-c-rules-rfc-2119)
2. [`Guard`, `ThrowHelper`, `checked` Math & Paired Assertions](#2-guard-throwhelper-checked-math--paired-assertions)
3. [Data-Oriented Design (DOD) / SoA Conditional Criteria](#3-data-oriented-design-dod--soa-conditional-criteria)
4. [Gated 6-Phase Optimization Pipeline](#4-gated-6-phase-optimization-pipeline)
5. [Human-in-the-Loop Stop-Gates, Retry Cap & Rollback Protocol](#5-human-in-the-loop-stop-gates-retry-cap--rollback-protocol)
6. [Profiling Tools & Sign-Off Summary Template](#6-profiling-tools--sign-off-summary-template)

---

## 1. Normative TigerStyle & Safety-Critical C# Rules (`RFC 2119`)

Priority order: **Safety > Performance > Developer Experience**.

1. Every loop, batch, queue, and parser recursion depth **MUST** declare an
   explicit upper bound (`Channel.CreateBounded<T>`, `MaxBatchItems`).
2. Size, length, and offset arithmetic on untrusted counts **MUST** use
   `checked(...)` or explicit overflow guards.
3. Non-trivial functions **SHOULD** pair precondition checks
   (`Guard` / `ArgumentOutOfRangeException.ThrowIf*`) with postcondition
   assertions (`Debug.Assert`).
4. Non-trivial functions **SHOULD** stay compact (~60--70 lines target) with
   flat, decidable control flow and zero unbounded recursion.
5. Hot-path buffers **MUST** use `ArrayPool<T>.Shared`,
   `ArrayPoolBufferWriter<T>`, `MemoryOwner<T>`, `SpanOwner<T>`, or capped
   `RecyclableMemoryStreamManager` -- returned inside `finally` or `using`.
6. Pooled buffers holding secrets, tokens, or PII **MUST** pass
   `clearArray: true` to `ArrayPool<byte>.Shared.Return`.
7. Callers **MUST NOT** escape pooled `Span<T>`, `Memory<T>`, or
   `ReadOnlySequence<byte>` past `Dispose` or `Return`.
8. Hot-path code **MUST NOT** call `string.Intern` on dynamic input; use
   bounded `StringPool` or a static allowlist.
9. `PipeReader` loops **MUST** check `buffer.Length > MaxFrameBytes`,
   `result.IsCanceled`, and `result.IsCompleted` before advancing.
10. Hot-path logging and delimiter scanning **SHOULD** use `[LoggerMessage]` and
    `SearchValues<T>` (never `(byte)char` truncation).
11. CI projects **MUST** enable `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
    and fail Native AOT builds on `IL2026`, `IL3050`, and `IL2060`.
12. Hot-path code **MUST** avoid `null!`, `default!`, `!.`, and gratuitous
    `T?`; prefer `bool Try*(..., out var)`, typed result records, or `[]`.
13. Data structures **SHOULD** stay immutable (`readonly record struct`,
    `sealed record`, `ImmutableArray<T>`, `FrozenDictionary<K, V>`) except
    init-only owned SoA arrays inside profiled subsystems.
14. Parsing and serialization **MUST** slice `Span<T>`, `ReadOnlySpan<T>`,
    `ReadOnlyMemory<T>`, and `IBufferWriter<byte>` (zero `.ToArray()` or
    `.Substring()` on hot paths).
15. Internal engine helpers, codecs, and ring buffers **MUST** default to
    `internal sealed` or `internal readonly record struct`.

## 2. `Guard`, `ThrowHelper`, `checked` Math & Paired Assertions

Moving cold `throw new ...` statements into `CommunityToolkit.Diagnostics.ThrowHelper`
keeps hot-path method IL small enough for JIT inlining. `Guard` captures
parameter names automatically via `[CallerArgumentExpression]`.

```csharp
using System.Diagnostics;
using CommunityToolkit.Diagnostics;

internal static class BatchBudgetValidator
{
    private const int MaxFramesPerBatch = 128;

    internal static int SumValidatedFrameBytes(ReadOnlySpan<int> frameLengths, int maxTotalBytes)
    {
        Guard.IsLessThanOrEqualTo(frameLengths.Length, MaxFramesPerBatch);
        Guard.IsGreaterThan(maxTotalBytes, 0);

        int total = 0;
        for (int i = 0; i < frameLengths.Length; i++)
        {
            Guard.IsGreaterThanOrEqualTo(frameLengths[i], 0);
            total = checked(total + frameLengths[i]);
            if (total > maxTotalBytes)
            {
                ThrowHelper.ThrowInvalidDataException("Batch exceeded byte budget.");
            }
        }

        Debug.Assert(total >= 0 && total <= maxTotalBytes);
        return total;
    }
}
```

## 3. Data-Oriented Design (DOD) / SoA Conditional Criteria

- **Apply only when**: profiling proves GC pauses or CPU cache misses dominate
  p99 latency in an isolated, fixed-capacity subsystem (matching engine, codec,
  telemetry ring, audio/frame loop).
- **Do NOT apply when**: ordinary CRUD endpoints or business workflows where
  clear immutable records outperform micro-optimized index arrays on safety and
  maintainability.

## 4. Gated 6-Phase Optimization Pipeline

```text
1. Discover -> 2. Plan -> 3. Implement -> 4. Verify -> 5. Hardening -> 6. Sign-Off
```

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| **1. Discover** | Capture allocation/CPU/p99 baseline (`BenchmarkDotNet`, `dotnet-counters`, `dotnet-trace`). Locate unbounded queues/loops, `string.Intern`, pooled escapes, `DateTime.Now`, dynamic `stackalloc`, hot `.ToArray()`/`.Substring()`, and interpolated logs. | Measured hotspot list + numeric target |
| **2. Plan** | Pick the **simplest** lever first (`[LoggerMessage]`, `SearchValues<T>`, bounded `StringPool`) before manual pooling, `PipeReader`, SIMD, or SoA. Record hard bounds, pool caps, and `clearArray` policy. | **GATE-1** approved for high-complexity changes |
| **3. Implement** | Apply one isolated optimization per commit (`ArrayPoolBufferWriter`, `MemoryOwner`, `RecyclableMemoryStreamManager`, bounded `Channel`, `checked` math, `TensorPrimitives`). | Focused minimal diff; zero speculative pooling |
| **4. Verify** | Re-run benchmarks vs. baseline. Stress-test `finally` pool returns, secret clearing, fragmented/canceled `PipeReader` reads, overflow counts, and `FakeTimeProvider` timers. | Measurable win + zero lifetime/race regressions |
| **5. Hardening** | Confirm zero escaped spans, zero `string.Intern` on dynamic input, zero `ToAsyncEnumerable`, zero `IQbservable` in AOT builds, capped stream pools, and static gate pass (`0` errors/warnings). | **GATE-2** / **GATE-3** approved |
| **6. Sign-Off** | Publish before/after delta table (alloc/op, Gen0/Gen2/LOH, p95/p99, peak RSS), safety ceilings, metrics/alerts, and rollback commit SHA. | Ready for independent read-only Pass 2 audit |

## 5. Human-in-the-Loop Stop-Gates, Retry Cap & Rollback Protocol

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Complexity) | Introducing DOD/SoA rings, custom `PipeReader` protocol framing, `unsafe` code, or ISA-specific SIMD intrinsics | Measured baseline proving simpler BCL paths fail budget + team sign-off |
| **GATE-2** (Contract) | Changing overflow/drop behavior (`Wait` vs. `DropOldest`), tightening batch/frame hard limits, or switching exception contracts | Caller compatibility audit + approved rejection/drop handling |
| **GATE-3** (Prod Memory) | Shipping tuned `RecyclableMemoryStreamManager` ceilings, fixed ring sizes, or major hot-path rewrites to production | Load-test memory watermark verified below container OOM limit + canary plan |

- **Fix-Cycle Cap**: Maximum **3** optimize/verify iterations per hotspot. If
  allocations/latency do not cleanly beat baseline or a lifetime/spin bug recurs
  twice, **STOP**, revert the optimization, and reassess.
- **No Unsound Pooling**: Never drop `clearArray: true` on secret/PII buffers or
  remove `checked` arithmetic to chase micro-benchmarks.
- **Rollback Discipline**: Keep each hot-path rewrite in an isolated commit so
  it reverts cleanly without unwinding correctness fixes. Monitor Gen2/LOH,
  RSS, OOMKills, and queue drop counters during canary rollout.

## 6. Profiling Tools & Sign-Off Summary Template

- **Micro-benchmarks**: `BenchmarkDotNet` with `[MemoryDiagnoser]` (track
  `Mean`, `Allocated`, `Gen0`/`Gen1`/`Gen2`).
- **Live counters**: `dotnet-counters monitor --process-id <pid>` (GC heap
  size, allocation rate, thread-pool queue length, lock contention).
- **CPU / allocation traces**: `dotnet-trace collect --profile cpu-sampling`
  or `gc-verbose` for flamegraphs of unexpected allocations.

```markdown
### Optimization Sign-Off
- Target TFM: net8.0 | net9.0 | net10.0
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Baseline -> After: alloc=<before -> after> | p95/p99=<before -> after> | RSS=<before -> after>
- Hard Bounds / Pool Caps: <MaxFrameBytes, ChannelCap, SmallPoolFreeBytes, clearArray=true>
- Rollback Commit: <sha>
- Static Gate Result: 0 errors, 0 warnings
```
