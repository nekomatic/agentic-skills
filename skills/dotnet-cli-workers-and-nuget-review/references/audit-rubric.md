# CLI, Workers & NuGet Audit Rubric (`.NET 8--10`)

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs for `dotnet-cli-workers-and-nuget-review`.

## Contents

- [1. CLI Security & Terminal Output](#1-cli-security--terminal-output)
- [2. Workers, Schedulers & Licensing](#2-workers-schedulers--licensing)
- [3. NuGet Authoring, API Compat & Publishing](#3-nuget-authoring-api-compat--publishing)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. CLI Security & Terminal Output

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `EnvironmentVariablesDirective`, `Option<string>\("--(api-key|secret|password|token)` | Exempt flags that explicitly specify `--token-stdin` or file descriptors | Read secrets via stdin pipe, OS keystore, or orchestrator-injected env var |
| Anti-Pattern | `BLOCK` | `AnsiConsole\.Markup\(\$`, `\.Markup\(\$"` | Confirm every interpolated value is NOT already wrapped in `Markup.Escape(...)` | `AnsiConsole.MarkupInterpolated($"...")` or `Markup.Escape(value)` |
| Anti-Pattern | `CONCERNS` | `Console\.SetOut\(`, `catch\s*\(Exception` inside `ExecuteAsync` logging `LogError` without filtering cancellation | Exempt test fixtures with strict `[Collection("NonParallel")]` isolation | Inject `InvocationConfiguration.Output`/`Error` or `TestConsole`; filter `OperationCanceledException` |

### Minimal Bad -> Good Diff

```diff
- Console.SetOut(new StringWriter());
- AnsiConsole.Markup($"[red]Failed on {fileName}[/]");
+ testConsole.MarkupInterpolated($"[red]Failed on {fileName}[/]\n");
```

## 2. Workers, Schedulers & Licensing

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `\[PersistJobDataAfterExecution\]` without `\[DisallowConcurrentExecution\]` on same `IJob` | Check base class or DI registration attributes if applied indirectly | Add `[DisallowConcurrentExecution]` above `[PersistJobDataAfterExecution]` |
| Anti-Pattern | `BLOCK` | `PackageReference Include="Hangfire`, `PackageReference Include="TickerQ` | Verify written legal/commercial approval (`Hangfire` `LGPL-3.0`/Pro; `TickerQ` `5.x+` commercial) | Default to `Quartz .NET` v4 (`Apache-2.0`) unless license/SLA is approved |
| Anti-Pattern | `CONCERNS` | `await Task\.Delay\(` inside `while`, `WaitForJobsToComplete\s*=\s*false`, missing `ShutdownTimeout` | Allow `Task.Delay` only for one-shot backoff retries (with jitter/CT) | `PeriodicTimer(period, timeProvider)` + `WaitForJobsToComplete = true` + matching `ShutdownTimeout` |

### Minimal Bad -> Good Diff

```diff
- [PersistJobDataAfterExecution]
- public class CursorJob : IJob
+ [DisallowConcurrentExecution]
+ [PersistJobDataAfterExecution]
+ internal sealed class CursorJob : IJob
```

```diff
- while (!stoppingToken.IsCancellationRequested)
- {
-     await FlushAsync(stoppingToken);
-     await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
- }
+ using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), clock);
+ try
+ {
+     while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
+         await FlushAsync(stoppingToken).ConfigureAwait(false);
+ }
+ catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
+ {
+     logger.LogInformation("Worker drained cleanly.");
+ }
```

## 3. NuGet Authoring, API Compat & Publishing

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `NUGET_API_KEY`, `--api-key \$\{\{ secrets\.` in `.github/workflows/*.yml` | Exempt legacy internal feeds that lack OIDC support (note expiration rotation) | NuGet **OIDC Trusted Publishing** short-lived workload identity tokens |
| Anti-Pattern | `CONCERNS` | `<LangVersion>preview</LangVersion>` in `Directory.Build.props` or shipped `.csproj` | Exempt isolated experimental sample/spike branches not packed for NuGet | `<LangVersion>12.0</LangVersion>` / `13.0` / `14.0` or `latest` on GA SDK |
| Anti-Pattern | `CONCERNS` | Shipped library `.csproj` lacking `EnablePackageValidation` or `PublicApiAnalyzers` | Exempt internal executable apps (`OutputType=Exe`) | Add `PublicAPI.Shipped.txt`/`Unshipped.txt` + `EnablePackageValidation=true` |
| Anti-Pattern | `CONCERNS` | Missing `IsTrimmable`/`IsAotCompatible`, missing `PublishRepositoryUrl`/`snupkg`, `PublishWindowsPdb=true`, ref to archived `dotnet/roslyn-analyzers` | Exempt pure source/analyzer packages (`IncludeBuildOutput=false`) from `lib/` AOT checks | `IsTrimmable=true`, `IsAotCompatible=true`, `Deterministic=true`, `PublishWindowsPdb=false`, `.snupkg` |
| Anti-Pattern | `CONCERNS` | `<NoWarn>.*(NU5128|IL2026|RS0016|RS0017)`, non-test `InternalsVisibleTo`, `public` emitted polyfills | Allow `NU5128` strictly on a single tooling `.csproj` with no `lib/` DLL | Keep polyfills `internal`; scope `InternalsVisibleTo` strictly to test assemblies |
| Anti-Pattern | `CONCERNS` | `null!`/`default!`/`!\.`, mutable `{ get; set; }` on public SDK DTOs, gratuitous `public` app helpers | Keep `public` strictly on documented SDK contracts tracked in `PublicAPI.*.txt` | `public readonly record struct` / `public sealed record` contract + `internal sealed` engine |

### Minimal Bad -> Good Diff

```diff
- <LangVersion>preview</LangVersion>
- <PublishWindowsPdb>true</PublishWindowsPdb>
- <NoWarn>$(NoWarn);IL2026;RS0016</NoWarn>
+ <LangVersion>latest</LangVersion>
+ <EnablePackageValidation>true</EnablePackageValidation>
+ <IsTrimmable>true</IsTrimmable>
+ <IsAotCompatible>true</IsAotCompatible>
+ <Deterministic>true</Deterministic>
+ <PublishRepositoryUrl>true</PublishRepositoryUrl>
+ <PublishWindowsPdb>false</PublishWindowsPdb>
+ <IncludeSymbols>true</IncludeSymbols>
+ <SymbolPackageFormat>snupkg</SymbolPackageFormat>
```

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `Hangfire` / `TickerQ` packages do NOT already have documented legal/license approval before blocking.
- `[ ]` Confirm `public` classes in a published NuGet library are intentionally listed in `PublicAPI.Shipped.txt` before filing.
- `[ ]` Confirm `NU5128` suppression is scoped strictly to a single non-`lib/` tooling/analyzer `.csproj` with inline justification before filing.
- `[ ]` Do NOT flag `OutputType=Exe` apps for missing `PublicApiAnalyzers` or `EnablePackageValidation`.
- `[ ]` Confirm `Markup.Escape(arg)` is NOT already applied inside `AnsiConsole.Markup(...)` before filing.
