# 05. MSBuild Binary Logs and CI Performance Baselines

Combine MSBuild binary logs (`-bl`) for build/analyzer regression triage with
statistically sound `BenchmarkDotNet` CI baselines for runtime performance
gates.

## 1. MSBuild Binary Log (`-bl`) Triage

Generate a structured binary log when builds stall, Roslyn analyzers slow down
compilation, or transitive package versions drift:

```text
dotnet build -c Release -bl:artifacts/build.binlog --no-incremental
```

High-signal checks inside the structured log viewer:
- **Analyzer timing summary**: Identify slow Roslyn analyzers or source
  generators adding seconds per project compilation.
- **Double-evaluation / redundant target runs**: Spot `Restore` or custom
  `BeforeBuild` targets running more than once per project graph.
- **NuGet conflict resolution**: Inspect version downgrades affecting
  `OpenTelemetry.*` or `Serilog.*` transitive packages.
- **Treat `.binlog` as sensitive**: Binary logs embed environment variables,
  command lines, and directory paths. Redact secrets before uploading to public
  CI artifacts or issue trackers.

## 2. Repeatable CI Benchmark Baselines

Shared virtualized CI runners fluctuate wildly. Enforce statistical discipline
before flagging a regression:

| Rule | Why It Matters |
| --- | --- |
| Run on a dedicated/quiet perf job, not inside `dotnet test` | Prevents CPU steal and parallel test GC noise |
| Use `SimpleJob` with explicit warmup and iteration counts | Guarantees comparable sample sizes across commits |
| Archive JSON artifacts (`--exporters json`) per commit | Enables automated diffing against baseline branch |
| Pin `[GcServer(true)]` or `[GcServer(false)]` | Stops runtime GC mode drift across `.NET 8/9/10` |
| Require non-overlapping confidence intervals / error bars | Avoids chasing 2% noise when margin of error is 5% |

```csharp
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

[SimpleJob(RuntimeMoniker.Net10_0, warmupCount: 5, iterationCount: 15)]
[MemoryDiagnoser]
[GcServer(true)]
public class CiLogPipelineBenchmarks
{
    private readonly string _orderId = "ORD-2026-0001";

    [Benchmark]
    public int FormatLength() => _orderId.Length;
}
```

## 3. Comparing Baseline vs Candidate

Always check **three** columns together before approving or rejecting a change:
1. **Mean + Error / StdDev**: Are the intervals disjoint? If they overlap, the
   timing difference is inconclusive.
2. **Allocated (Bytes/op)**: Even small allocation drops (for example `128 B`
   to `0 B`) pay huge p99 dividends by eliminating Gen 0 pressure.
3. **Gen0 / Gen1 / Gen2 per 1k ops**: Confirms reduced GC pause frequency on
   high-QPS logging/serialization paths.

## Checklist

- [+] Scrub environment variables and tokens from `.binlog` artifacts before sharing.
- [+] Isolate CI benchmark runs from parallel unit/integration test jobs.
- [+] Require non-overlapping error bars before claiming a timing win or regression.
- [-] Never gate pull requests on raw `ShortRun` timings on shared noisy runners.
