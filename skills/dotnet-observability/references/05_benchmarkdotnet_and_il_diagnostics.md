# 05. BenchmarkDotNet, Live Diagnostics, and Static IL Inspection

Measure logging, serialization, and hot-path telemetry overhead scientifically
with `BenchmarkDotNet`, triage live processes with `dotnet-counters` /
`dotnet-trace` / `dotnet-gcdump`, and verify compiler lowering statically via
`ilspycmd`.

## Contents

- [1. Canonical `BenchmarkDotNet` Harness](#1-canonical-benchmarkdotnet-harness)
- [2. Anti-DCE, Constant Folding, and `Job.ShortRun` Caveats](#2-anti-dce-constant-folding-and-jobshortrun-caveats)
- [3. Separate `EventPipeProfiler` Allocation Runs](#3-separate-eventpipeprofiler-allocation-runs)
- [4. Live Runtime Diagnostics (`dotnet-counters`, `dotnet-trace`, `dotnet-gcdump`)](#4-live-runtime-diagnostics-dotnet-counters-dotnet-trace-dotnet-gcdump)
- [5. Static IL and Public API Surface Inspection](#5-static-il-and-public-api-surface-inspection)
- [Checklist](#checklist)

## 1. Canonical `BenchmarkDotNet` Harness

- Run strictly in **`-c Release`** with no debugger attached.
- Decorate with `[MemoryDiagnoser]` and pin `[GcServer(true)]` (or `false`) on
  `.NET 9/10` because default `DATAS` resizes heaps dynamically.
- Populate inputs inside `[GlobalSetup]`, never inside `[Benchmark]`.
- Use `BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args)` to
  support `--filter` and `--exporters json` from the command line.

```csharp
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

[MemoryDiagnoser]
[GcServer(true)]
public class TemplateFormattingBenchmarks
{
    private readonly Consumer _consumer = new();
    private string _raw = string.Empty;

    [Params(16, 128)]
    public int SegmentCount { get; set; }

    [GlobalSetup]
    public void Setup() =>
        _raw = string.Join(',', Enumerable.Range(0, SegmentCount).Select(i => $"k{i}={i}"));

    [Benchmark(Baseline = true)]
    public int SplitAllocate() => _raw.Split(',').Length;

    [Benchmark]
    public void ParseSpan()
    {
        ReadOnlySpan<char> span = _raw.AsSpan();
        int count = 0;
        while (!span.IsEmpty)
        {
            int idx = span.IndexOf(',');
            var token = idx < 0 ? span : span[..idx];
            _consumer.Consume(token.Length);
            count++;
            span = idx < 0 ? [] : span[(idx + 1)..];
        }

        _consumer.Consume(count);
    }
}
```

## 2. Anti-DCE, Constant Folding, and `Job.ShortRun` Caveats

- **Dead-code elimination (DCE)**: Always return the computed value or pass it
  to `BenchmarkDotNet.Engines.Consumer.Consume(...)`. Pure ignored calls can be
  deleted entirely by the JIT.
- **Constant folding**: Read inputs from instance fields populated in
  `[GlobalSetup]`, never hardcoded literals or `const` expressions.
- **`Job.ShortRun` (3 warmup + 3 target)**: Useful only for rapid smoke checks
  while iterating locally. Never treat `Job.ShortRun` or a manual `Stopwatch`
  loop in Debug mode as a production verdict.

## 3. Separate `EventPipeProfiler` Allocation Runs

`MemoryDiagnoser` shows *how many bytes* were allocated per operation;
`[EventPipeProfiler(EventPipeProfile.GcVerbose)]` shows *which call frame*
allocated them. Always run them in **two separate passes** -- never compare
latency from a profiled run against an unprofiled baseline.

## 4. Live Runtime Diagnostics (`dotnet-counters`, `dotnet-trace`, `dotnet-gcdump`)

Escalate from lowest to highest overhead:

| Symptom | Tool | Key Signal / Command Flag |
| --- | --- | --- |
| Live CPU, GC, ThreadPool, lock spikes | `dotnet-counters monitor` | Watch `alloc-rate`, `gen-2-gc-count`, `loh-size`, `threadpool-queue-length` |
| Hot allocating/CPU call stacks | `dotnet-trace collect` | Always pass `--duration 00:00:20` to avoid filling disks |
| Growing retained heap objects | `dotnet-gcdump collect` | Diff two dumps 5 min apart at steady load (ignore `DATAS` burst ramp) |
| Native/managed crash analysis | `dotnet-dump collect` | High risk: memory contains secrets; never share publicly |

```text
dotnet-counters monitor --process-id <PID> --refresh-interval 2 --counters System.Runtime,Microsoft.AspNetCore.Hosting
dotnet-trace collect --process-id <PID> --duration 00:00:20 --providers Microsoft-Windows-DotNETRuntime:0x1:5 --output alloc.nettrace
dotnet-gcdump collect --process-id <PID> -o heap-t1.gcdump
```

## 5. Static IL and Public API Surface Inspection

Inspect your **own Release builds** with `ilspycmd` to confirm hidden compiler
allocations (`<>c__DisplayClass` closure captures, `box`, `ldstr`, `newobj`,
async state-machine boxing, or `params ReadOnlySpan` lowering):

```text
dotnet ilspycmd src/MyLib/bin/Release/net10.0/MyLib.dll -t MyLib.FastParser --il
```

Pair library builds with `<EnablePackageValidation>true</EnablePackageValidation>`
and `PublicAPI.Shipped.txt`/`Unshipped.txt` analyzers to catch breaking API
changes before publishing. Never decompile or copy restricted third-party code.

## Checklist

- [+] Run benchmarks strictly in `-c Release` with zero attached debuggers.
- [+] Return values or call `Consumer.Consume(...)` to defeat DCE.
- [+] Pin `[GcServer(true)]` or `[GcServer(false)]` explicitly on `.NET 9/10`.
- [+] Bound `dotnet-trace` with `--duration` and scrub shared dumps.
- [-] Never report `Job.ShortRun` or Debug `Stopwatch` timings as final evidence.
