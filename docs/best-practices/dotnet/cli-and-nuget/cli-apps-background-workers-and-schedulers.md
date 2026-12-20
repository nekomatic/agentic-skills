# CLI Apps, Background Workers & Job Schedulers (.NET 8--10)

- **Domain**: `cli-workers-and-library-engineering`
- **Target Scope**: Strictly **`.NET 8`, `.NET 9`, and `.NET 10`** (C# `12 / 13 / 14`; post-.NET 10 targets explicitly excluded)
- **Side**: CLI Executables, Interactive Console TUIs, Background Worker Services, Clustered Cron Schedulers
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability/AOT, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-015/03` (`P01`--`P16`)
- **License Hygiene**: MIT (`dotnet/command-line-api`, `spectreconsole/spectre.console`) and Apache-2.0 (`quartznet/quartznet`) distilled patterns only; all C# snippets are original minimal illustrations. `Hangfire` (`LGPL-3.0`/Pro) and `TickerQ` (commercial 5.x+) are **not cloned** -- factual license summary only, zero verbatim copy.

---

## 1. Context & When to Apply

Apply this document when building `.NET 8/9/10` command-line tools, CI utilities, developer TUIs, `BackgroundService` workers, or multi-node cron job schedulers.

Key cross-cutting boundaries:
- **CLI Native AOT**: `System.CommandLine` 2.0 GA (`dotnet/command-line-api @ 3e1964c`) ships `IsTrimmable=true` and `IsAotCompatible=true` for instant-startup single-file tools; `Spectre.Console.Cli` emits reflection warnings (`IL2104`/`IL3053`) under Native AOT.
- **Scheduler Licensing**: Always verify license obligations before adopting `Hangfire` (`LGPL-3.0` Core; paid Pro/Business/Enterprise for Redis/Batches) or `TickerQ` (`5.x+` commercial agreement) versus permissive Apache-2.0 `Quartz.NET` v4.
- **Mandatory C# Hygiene in Recommended Code**:
  1. Zero unflagged `null!`, `default!`, or `!.` (use `required init`, `Try*`, `Result<T, E>`, or `[]`).
  2. Immutable options, parsed args, and job payloads (`sealed record`, `readonly record struct`, `IReadOnlyList<T>`).
  3. Zero-copy spans/buffers (`ReadOnlySpan<char>`, `ReadOnlySpan<byte>`, `ArrayPool<byte>.Shared`) on CLI/worker parsing paths.
  4. `internal sealed` by default for commands, workers, jobs, and helpers.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | `System.CommandLine` 2.0 GA for AOT CLIs & testable IO | `IsAotCompatible`, immutable `ParseResult`, built-in `SIGINT`/`SIGTERM` timeout, injected `TextWriter` | `INV-015/03` P01--P04 |
| `BP-02` | `[+]` | `Spectre.Console` `MarkupInterpolated` & `TestConsole` | Prevents markup injection/bracket crashes; deterministic headless output capture; `EquatableArray<T>` | `INV-015/03` P06, P08, P09 |
| `BP-03` | `[+]` | `PosixSignalRegistration` & semantic exit codes (`0`/`1`/`2`/`130`) | Clean container `SIGTERM` drain and machine-parseable CI failure signaling | `INV-015/03` P02, P16 |
| `BP-04` | `[+]` | `BackgroundService` + `PeriodicTimer` + `IHostedLifecycleService` | Drift-free injectable-clock scheduling, ordered startup/shutdown hooks, zero thread-pool starvation | `INV-015/03` P15 |
| `BP-05` | `[+]` | `Quartz.NET` v4 `QuartzHostedService`, `Lock`, & `Quartz.Analyzers` | Graceful drain (`WaitForJobsToComplete`), `.NET 9/10` `System.Threading.Lock`, compile-time cron/CT checks | `INV-015/03` P10, P11, P13 |
| `BP-06` | `[+]` | Pairing `[DisallowConcurrentExecution]` + `[PersistJobDataAfterExecution]` | Eliminates lost-update race conditions on persistent job state across clustered triggers | `INV-015/03` P12 |
| `CP-01` | `[ ]` | `Spectre.Console.Cli` vs. `System.CommandLine` 2.0 GA | Rich ANSI ergonomics vs. strict Native AOT (`IL2104`/`IL3053` warnings in `.Cli`) | `INV-015/03` Sec 3.1 |
| `CP-02` | `[ ]` | `Terminal.Gui` v2 full-screen TUI vs. line-oriented CLI | Interactive keyboard/mouse workflows vs. scriptable POSIX stdin/stdout pipes | `INV-015/03` Sec 3.1 |
| `CP-03` | `[ ]` | Scheduler license choice (`Quartz` vs. `Hangfire` vs. `TickerQ`) | Apache-2.0 OSS vs. `LGPL-3.0`/paid Pro vs. commercial 5.x+ agreement & AOT source-gen | `INV-015/03` Sec 1, 3.2 |
| `CP-04` | `[ ]` | Cron scheduler vs. durable workflows (`Temporal`/`DurableTask`/`Elsa`) | Simple periodic jobs vs. multi-day sagas, replay history, human approvals, compensation | `INV-015/03` Sec 3.2 |
| `AP-01` | `[-]` | `EnvironmentVariablesDirective` (`[env:k=v]`) & secrets on `argv` | Exposes secrets in process listings, shell history, and untrusted directive injection | `INV-015/03` P05 |
| `AP-02` | `[-]` | Raw `AnsiConsole.Markup($"...{user}...")` string interpolation | Brackets (`[`/`]`) crash the parser or allow ANSI style spoofing on untrusted input | `INV-015/03` P07 |
| `AP-03` | `[-]` | `[PersistJobDataAfterExecution]` without `[DisallowConcurrentExecution]` | Concurrent trigger executions race and overwrite `JobDataMap` updates silently | `INV-015/03` P14 |
| `AP-04` | `[-]` | `Task.Delay` loops, missing `ShutdownTimeout`, or `WaitForJobsToComplete=false` | Causes timing drift, uninterruptible hangs, or mid-transaction `SIGKILL` corruption | `INV-015/03` P11, P15 |
| `AP-05` | `[-]` | Global `Console.SetOut` mutation & swallowing `OperationCanceledException` | Breaks parallel unit tests and turns graceful shutdowns into false error alerts | `INV-015/03` P02, P08 |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: `System.CommandLine` 2.0 GA for Native AOT CLIs

- **Evidence**: `dotnet/command-line-api @ 3e1964c` (`src/System.CommandLine/RootCommand.cs` L21--L56, `InvocationConfiguration.cs` L7--L54, `ParseResult.cs` L17--L60, `System.CommandLine.csproj`).
- **Why Best Practice**: Ships `IsTrimmable=true` and `IsAotCompatible=true`, uses immutable `ParseResult.Tokens = []`, wires built-in `SIGINT`/`SIGTERM` cancellation via `ProcessTerminationTimeout` (default `2s`), and accepts injected `Output`/`Error` `TextWriter` instances so unit tests run concurrently without touching global `Console.Out`.
- **Why Not Alternatives**: Hand-rolled `args[i]` switch loops lose completion scripts, validation, and signal cancellation; reflection-heavy CLI binders break Native AOT trimming.
- **Original Minimal Snippet**:

```csharp
using System.CommandLine;

internal static class CliApp
{
    internal static Task<int> RunAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        var inputOption = new Option<FileInfo>("--input")
        {
            Description = "Input UTF-8 manifest file.",
            Required = true
        };

        var root = new RootCommand("Validates service manifests.");
        root.Options.Add(inputOption);

        root.SetAction(async (parseResult, token) =>
        {
            var file = parseResult.GetValue(inputOption);
            if (file is null || !file.Exists)
            {
                await stderr.WriteLineAsync("Input file not found.");
                return 2;
            }

            await stdout.WriteLineAsync($"Validated {file.Name}");
            return 0;
        });

        var config = new InvocationConfiguration
        {
            Output = stdout,
            Error = stderr,
            ProcessTerminationTimeout = TimeSpan.FromSeconds(5)
        };

        return root.Parse(args).InvokeAsync(config, ct);
    }
}
```

### `BP-02` `[+]`: `Spectre.Console` `MarkupInterpolated` & `TestConsole`

- **Evidence**: `spectreconsole/spectre.console @ 300c574` (`src/Spectre.Console/AnsiConsole.Markup.cs` L27--L43, `src/Spectre.Console.Testing/TestConsole.cs` L6--L50, `src/Spectre.Console.SourceGenerator/EquatableArray.cs`).
- **Why Best Practice**: `AnsiConsole.MarkupInterpolated(FormattableString)` automatically escapes interpolated values containing `[` or `]`, preventing markup-parser crashes and styling spoofing. `TestConsole` enables deterministic unit assertions on ANSI output without mutating global console state.
- **Why Not Alternatives**: Raw `Markup($"...")` crashes whenever a filename, stack trace, or JSON snippet contains square brackets.
- **Original Minimal Snippet**:

```csharp
using Spectre.Console;

internal static class ConsoleReporter
{
    internal static void WriteStatus(IAnsiConsole console, string fileName, int errorCount)
    {
        // Auto-escapes brackets in fileName (safe even for "report[1].json").
        console.MarkupInterpolated($"[bold]{fileName}[/]: {errorCount} error(s)\n");
    }
}
```

### `BP-03` `[+]`: `PosixSignalRegistration` & Semantic Exit Codes

- **Evidence**: `INV-015/03` P02, P16 (`PosixSignalRegistration.Create`).
- **Why Best Practice**: Container runtimes send `SIGTERM` before `SIGKILL`; registering `PosixSignal.SIGTERM` and `PosixSignal.SIGINT` maps signals cleanly to a shared `CancellationTokenSource` so loops flush checkpoints and return standard exit codes (`0` success, `1` domain/check failure, `2` usage error, `130` cancelled).
- **Why Not Alternatives**: Relying solely on `Console.CancelKeyPress` misses `SIGTERM` in Linux Docker/Kubernetes containers.
- **Original Minimal Snippet**:

```csharp
using System.Runtime.InteropServices;

internal sealed class ShutdownSignal : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly PosixSignalRegistration _sigTerm;
    private readonly PosixSignalRegistration _sigInt;

    internal ShutdownSignal()
    {
        _sigTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
        _sigInt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
    }

    internal CancellationToken Token => _cts.Token;

    private void OnSignal(PosixSignalContext ctx)
    {
        ctx.Cancel = true; // Defer process exit until graceful drain completes.
        _cts.Cancel();
    }

    public void Dispose()
    {
        _sigTerm.Dispose();
        _sigInt.Dispose();
        _cts.Dispose();
    }
}
```

### `BP-04` `[+]`: `BackgroundService` + `PeriodicTimer` + `IHostedLifecycleService`

- **Evidence**: `INV-015/03` P15 (MS Learn `.NET 8--10` workers, `PeriodicTimer(period, timeProvider)`).
- **Why Best Practice**: Injecting `TimeProvider` into `PeriodicTimer` keeps interval loops drift-free, non-overlapping, zero-allocation per tick, and instantaneously testable via `FakeTimeProvider`. `IHostedLifecycleService` (`Starting`/`Started`/`Stopping`/`Stopped`) orders startup warmup and pre-shutdown drains explicitly.
- **Why Not Alternatives**: `while (!ct.IsCancellationRequested) { await Work(); await Task.Delay(period, ct); }` drifts by work duration and allocates a timer per iteration; `System.Timers.Timer` fires overlapping `async void` callbacks.
- **Original Minimal Snippet**:

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

internal sealed record WorkerSchedule(TimeSpan Interval, int MaxBatchSize);

internal sealed class MetricsFlushWorker(
    WorkerSchedule schedule,
    TimeProvider clock,
    ILogger<MetricsFlushWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(schedule.Interval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await FlushBatchAsync(schedule.MaxBatchSize, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("MetricsFlushWorker drained cleanly.");
        }
    }

    private Task FlushBatchAsync(int maxBatch, CancellationToken ct) => Task.CompletedTask;
}
```

### `BP-05` `[+]`: `Quartz.NET` v4 Graceful Drain, `System.Threading.Lock`, & `Quartz.Analyzers`

- **Evidence**: `quartznet/quartznet @ 9af388a` (`src/Quartz/Hosting/QuartzHostedService.cs` L44--L80, `QuartzHostedServiceOptions.cs` L31--L35, `src/Quartz.Analyzers/Diagnostics/{CronLiteralAnalyzer,CancellationTokenAnalyzer}.cs`).
- **Why Best Practice**: `Quartz.NET` v4 integrates natively with `IHostedLifecycleService`, guards scheduler shutdown with `.NET 9/10` `System.Threading.Lock`, drains active jobs cleanly when `WaitForJobsToComplete = true` (paired with `HostOptions.ShutdownTimeout` matching container `terminationGracePeriodSeconds`), and catches bad cron literals or missing `CancellationToken` propagation at compile time via `Quartz.Analyzers`.
- **Why Not Alternatives**: Abruptly tearing down the scheduler during shutdown leaves database locks stale or interrupts half-committed batches.
- **Original Minimal Snippet**:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Quartz;

internal static class SchedulerRegistration
{
    internal static void AddSafeQuartz(IServiceCollection services)
    {
        services.Configure<HostOptions>(o =>
            o.ShutdownTimeout = TimeSpan.FromSeconds(30));

        services.AddQuartz();
        services.AddQuartzHostedService(o =>
        {
            o.WaitForJobsToComplete = true;
            o.AwaitApplicationStarted = true;
        });
    }
}
```

### `BP-06` `[+]`: Pairing `[DisallowConcurrentExecution]` + `[PersistJobDataAfterExecution]`

- **Evidence**: `quartznet/quartznet @ 9af388a` (`DisallowConcurrentExecutionAttribute.cs` L34--L37, `PersistJobDataAfterExecutionAttribute.cs` L43--L45).
- **Why Best Practice**: Guarantees at most one active execution of a job key across the cluster when mutating `JobDataMap` checkpoints, eliminating lost-update race conditions.
- **Why Not Alternatives**: Persisting `JobDataMap` without concurrency serialization allows overlapping runs to overwrite each other's watermarks silently.
- **Original Minimal Snippet**:

```csharp
using Quartz;

[DisallowConcurrentExecution]
[PersistJobDataAfterExecution]
internal sealed class WatermarkSyncJob : IJob
{
    public Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        ct.ThrowIfCancellationRequested();
        var cursor = context.MergedJobDataMap.GetLong("cursor");
        context.JobDetail.JobDataMap.Put("cursor", cursor + 1);
        return Task.CompletedTask;
    }
}
```

### `CP-01` `[ ]`: `Spectre.Console.Cli` vs. `System.CommandLine` 2.0 GA

- **Evidence**: `INV-015/03` Sec 3.1.
- **Apply Only When**: Using `Spectre.Console.Cli` for developer-facing interactive tools where Native AOT is not required and rich ANSI tables/prompts outweigh reflection trade-offs.
- **Do NOT Apply When**: Publishing `<PublishAot>true</PublishAot>` single-file CI binaries (`Spectre.Console.Cli` emits `IL2104`/`IL3053` warnings).
- **Why Conditional**: `Spectre.Console` core + source-gen remain clean, while `.Cli` command binding uses runtime reflection.

### `CP-02` `[ ]`: `Terminal.Gui` v2 Full-Screen TUI vs. Line-Oriented CLI

- **Evidence**: `INV-015/03` Sec 3.1; cross-ref `INV-014/02` P15--P16.
- **Apply Only When**: Operators need persistent keyboard/mouse panes, tables, or modal workflows inside a terminal session.
- **Do NOT Apply When**: Building CI automation scripts intended for shell piping, JSON output, or non-TTY stdout capture.
- **Why Conditional**: Full-screen TUIs require alternate screen buffers and interactive TTY capabilities.

### `CP-03` `[ ]`: Scheduler Licensing Matrix (`Quartz.NET` vs. `Hangfire` vs. `TickerQ`)

- **Evidence**: `INV-015/03` Sec 1 & Sec 3.2 (factual web docs only; `Hangfire` and `TickerQ` NOT cloned).
- **Apply Only When**:
  - **`Quartz.NET` v4 (`Apache-2.0`)**: Default OSS choice for clustered cron jobs, EF Core/ADO.NET stores, and permissive licensing.
  - **`Hangfire` (`LGPL-3.0` Core / Commercial Pro)**: Acceptable only if legal approves dynamic-linking `LGPL-3.0` (Core, SQL Server) or purchases Pro/Business/Enterprise (`$500`--`$4,500`/org/yr) for Redis & Batches.
  - **`TickerQ` (Commercial `5.x+` Agreement)**: Acceptable only when qualifying for the free Community threshold or holding a paid subscription key (`UseLicense(...)`) for source-generated AOT cron + built-in dashboard.
- **Do NOT Apply When**: Bundling `Hangfire` statically inside closed-source distributions or deploying `TickerQ` `5.x+` above Community limits without license review.
- **Why Conditional**: Licensing and storage-tier costs outweigh technical differences for commercial SaaS/enterprise products.

### `CP-04` `[ ]`: Graduating from Cron Schedulers to Durable Workflows

- **Evidence**: `INV-015/03` Sec 3.2 (cross-ref `INV-006/03`).
- **Apply Only When**: Orchestrating multi-hour/multi-day processes requiring deterministic replay, compensation/sagas, or human-approval pauses (`Temporal`, `DurableTask`, `Elsa`).
- **Do NOT Apply When**: Running simple periodic cache warmups, nightly exports, or stateless cleanup ticks (`BackgroundService` or `Quartz.NET`).
- **Why Conditional**: Durable workflow engines add operational history storage, replay versioning constraints, and cluster infrastructure cost.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Registering `EnvironmentVariablesDirective` or Passing Secrets on `argv`

- **What It Looks Like**: Enabling `new EnvironmentVariablesDirective()` (`[env:KEY=SECRET]`) in `System.CommandLine` or passing `--api-key mysecret` as a CLI option.
- **Why It Is a Bad Practice**: Verified in `dotnet/command-line-api @ 3e1964c` (`EnvironmentVariablesDirective.cs` L12--L35, `INV-015/03` P05). Command-line arguments appear verbatim in OS process listings (`ps`, Task Manager), shell history, and CI logs; `[env:...]` directives let untrusted callers override arbitrary process environment variables.
- **Replace With**: Read secrets from stdin pipes (zero-copy `ReadOnlySpan<byte>` / cleared buffer), OS key stores, or scoped environment variables injected by the orchestrator -- never `argv` or `[env:...]` directives.

### `AP-02` `[-]`: Raw `AnsiConsole.Markup($"...{untrusted}...")`

- **What It Looks Like**: Passing interpolated strings with filenames, user names, or exception messages into `AnsiConsole.Markup(string)`.
- **Why It Is a Bad Practice**: Verified in `spectreconsole/spectre.console @ 300c574` (`AnsiConsole.Markup.cs` L12--L15, `INV-015/03` P07). Any literal `[` or `]` crashes the markup parser at runtime or allows malicious log/terminal style spoofing.
- **Replace With**: Always use `AnsiConsole.MarkupInterpolated($"...")` (`BP-02`) or `Markup.Escape(value)`.

### `AP-03` `[-]`: `[PersistJobDataAfterExecution]` Without `[DisallowConcurrentExecution]`

- **What It Looks Like**: Annotating a stateful `Quartz.NET` `IJob` with `[PersistJobDataAfterExecution]` alone.
- **Why It Is a Bad Practice**: Verified in `quartznet/quartznet @ 9af388a` (`PersistJobDataAfterExecutionAttribute.cs` L31--L34, `INV-015/03` P14). Overlapping executions race to update `JobDataMap`, silently corrupting cursors, retries, or billing watermarks.
- **Replace With**: Pair both attributes (`BP-06`) or store checkpoints in an idempotent database table with optimistic concurrency.

### `AP-04` `[-]`: `Task.Delay` Polling Loops & Unaligned Shutdown Timeouts

- **What It Looks Like**: Polling with `await Task.Delay(...)` inside `while (true)` or running `QuartzHostedService` with `WaitForJobsToComplete = false` / `ShutdownTimeout` shorter than job execution.
- **Why It Is a Bad Practice**: `Task.Delay` drifts by execution duration and allocates timers per loop; unaligned shutdown timeouts cause orchestrators to send `SIGKILL` mid-transaction.
- **Replace With**: `PeriodicTimer(period, timeProvider)` (`BP-04`) and `WaitForJobsToComplete = true` aligned with `HostOptions.ShutdownTimeout` (`BP-05`).

### `AP-05` `[-]`: Global `Console.SetOut` Mutation & Swallowing `OperationCanceledException`

- **What It Looks Like**: Unit tests calling `Console.SetOut(new StringWriter())` without isolation, or worker `catch (Exception ex)` blocks logging `OperationCanceledException` as `LogError` on normal shutdown.
- **Why It Is a Bad Practice**: Global console mutation causes race flakes under parallel test runners; logging cancellation as error triggers false-positive pager alerts on every rolling deploy.
- **Replace With**: Inject `InvocationConfiguration.Output`/`Error` (`BP-01`) or `TestConsole` (`BP-02`), and filter `catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)` (`BP-04`).

---

## 5. Production Hardening & Review Checklist

- [ ] Target frameworks strictly `net8.0`, `net9.0`, or `net10.0` (zero post-.NET 10 targets).
- [ ] AOT single-file CLIs use `System.CommandLine` 2.0 GA with explicit `ProcessTerminationTimeout` and injected `TextWriter` outputs.
- [ ] `EnvironmentVariablesDirective` is NOT registered on public/untrusted CLIs; zero secrets accepted via `argv`.
- [ ] All dynamic terminal text uses `AnsiConsole.MarkupInterpolated(...)` or `Markup.Escape(...)`.
- [ ] Containers register `PosixSignalRegistration` for `SIGTERM`/`SIGINT` and return semantic exit codes (`0`/`1`/`2`/`130`).
- [ ] Periodic workers use `PeriodicTimer(period, timeProvider)` and filter `OperationCanceledException` cleanly on shutdown.
- [ ] `Quartz.NET` v4 hosts set `WaitForJobsToComplete = true`, align `HostOptions.ShutdownTimeout`, enable `Quartz.Analyzers`, and pair `[PersistJobDataAfterExecution]` with `[DisallowConcurrentExecution]`.
- [ ] Scheduler licensing (`Quartz` Apache-2.0 vs. `Hangfire` `LGPL-3.0`/Pro vs. `TickerQ` 5.x+ commercial) explicitly signed off before adoption.
- [ ] Recommended C# code has zero unflagged `null!`/`default!`/`!.`, uses immutable records/options, zero-copy spans/buffers where parsing, and `internal sealed` by default.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Primary Evidence: `INV-015/03` (`03-cli-apps-background-workers-and-schedulers.md`) (`P01`--`P16`)
