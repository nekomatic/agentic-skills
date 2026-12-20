---
name: dotnet-cli-and-nuget
description: >-
  Build, schedule, build-automate, package, and route .NET 8 to .NET 10 CLI
  applications, external process wrappers, hosted background workers, NuGet
  libraries, MSBuild solutions, and ecosystem technology choices. USE FOR:
  System.CommandLine 2.0 GA, Spectre.Console MarkupInterpolated and TestConsole,
  CliWrap pipelines, GenericHost, BackgroundService, PeriodicTimer, NCrontab,
  Quartz.NET v4, scheduler licensing, NuGet PublicApiAnalyzers,
  EnablePackageValidation, SourceLink, PolySharp, OIDC publishing,
  Directory.Packages.props CPM, .slnx, dotnet tool manifests, Cake Frosting,
  GitVersion, and .NET 8-10 capability routing. DO NOT USE FOR: native P/Invoke
  interop, ASP.NET Core web APIs, PDF/image/email libraries, game loops, or
  standalone read-only PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12/13/14). Passive engineering skill; no build, pack, or CLI execution required."
metadata:
  style: tech
---

# .NET CLI, Background Workers, Build Automation & NuGet (.NET 8--10)

This collective skill consolidates command-line tooling, external process
wrapping, hosted workers and cron/job schedulers, NuGet SDK authoring and
supply-chain hardening, MSBuild/CPM/`.slnx` project structure, SDK tool
manifests, `Cake` / `GitVersion` build automation, and a concise `.NET 8--10`
ecosystem capability atlas.

## Version & API Boundary

- **Target frameworks**: Target `net8.0`, `net9.0`, and `net10.0` exclusively
  (`C# 12`, `13`, `14`). Analyzer/source-generator/MSBuild task assemblies
  target `netstandard2.0`. Exclude post-`.NET 10` previews and TFMs.
- **CLI & process packages**: `System.CommandLine` `2.0 GA` (MIT,
  `IsAotCompatible=true`), `Spectre.Console` / `Spectre.Console.Testing` (MIT),
  `CliWrap` (MIT). Evaluate `Spectre.Console.Cli` reflection warnings
  (`IL2104`/`IL3053`) before Native AOT adoption.
- **Hosting & scheduling**: `Microsoft.Extensions.Hosting` (`Host.CreateApplicationBuilder`),
  `NCrontab`, and `Quartz.NET` v4 (`Apache-2.0`, `Quartz.Analyzers`). Treat
  `Hangfire` (`LGPL-3.0`/commercial Pro) and `TickerQ` (`5.x+` commercial EULA)
  as license-gated options requiring explicit legal approval.
- **Build & packaging**: SDK-style `.csproj`, `.slnx` (`.NET 9/10` SDK),
  Central Package Management (`Directory.Packages.props`), `dotnet` local tool
  manifests (`.config/dotnet-tools.json`), `PublicApiAnalyzers`,
  `EnablePackageValidation`, `SourceLink` + `.snupkg`, `PolySharp` (`internal`
  polyfills), `Cake.Frosting`, `GitVersion`. Never ship
  `<LangVersion>preview</LangVersion>` in published libraries.

## How to Use This Skill

1. Identify the artifact type (CLI executable, background worker, scheduled
   job, NuGet library, build pipeline, or cross-domain technology choice).
2. Read the **Mental Model** invariants below before editing `.csproj`,
   `.props`, `Program.cs`, or CI workflows.
3. Open only the single most specific file from the **Capability Index**.
4. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
5. Walk the **Pre-Flight Checklist** before finishing any CLI, worker, MSBuild,
   or NuGet packaging task.

## Mental Model -- Six Invariants

1. **Escape terminal output and keep secrets off `argv`.** Dynamic text passed
   to `Spectre.Console` must go through `MarkupInterpolated` or `Markup.Escape`.
   Never register `EnvironmentVariablesDirective` (`[env:k=v]`) on untrusted
   CLIs or accept secrets via command-line flags.
2. **Pass process arguments as arrays, never concatenated strings.** Use
   `CliWrap.WithArguments(string[])` with explicit working directory, timeout
   `CancellationToken`, and streaming (`ListenAsync`) for unbounded output.
3. **Workers drain cleanly and never drift.** Prefer `PeriodicTimer(period, timeProvider)`
   over `Task.Delay` loops, create a DI scope per tick via `IServiceScopeFactory`,
   filter `catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)`,
   and align `WaitForJobsToComplete` with `HostOptions.ShutdownTimeout`.
4. **Stateful jobs serialize by default.** Always pair Quartz
   `[PersistJobDataAfterExecution]` with `[DisallowConcurrentExecution]`, and
   evaluate scheduler licensing before adding third-party job packages.
5. **Library APIs are explicit, validated, and reproducible.** Track public
   members with `PublicApiAnalyzers`, validate packs with
   `EnablePackageValidation`, enable `IsTrimmable` + `IsAotCompatible`, emit
   deterministic portable PDBs (`.snupkg` + `SourceLink`), and publish with
   NuGet OIDC Trusted Publishing instead of static API keys.
6. **Centralize builds and pin tools.** Manage shared compiler settings in
   `Directory.Build.props`, versions in `Directory.Packages.props` (CPM),
   solutions in `.slnx`, and CLI tools in `.config/dotnet-tools.json`.

## Capability Index

- **Ecosystem Atlas & Routing (`00`)**
  - [00_baseline_and_ecosystem_routing.md](references/00_baseline_and_ecosystem_routing.md):
    Concise `.NET 8--10` capability atlas, competing-library matrices, AOT and
    license ledger, and cross-domain routing rules.
- **CLIs & Process Execution (`01`--`02`)**
  - [01_cli_system_commandline_and_spectre.md](references/01_cli_system_commandline_and_spectre.md):
    `System.CommandLine` 2.0 GA, `PosixSignalRegistration`, semantic exit
    codes (`0`/`1`/`2`/`130`), `Spectre.Console` `MarkupInterpolated`,
    `TestConsole`, injected `TextWriter`, and AOT trade-offs.
  - [02_cliwrap_and_process_execution.md](references/02_cliwrap_and_process_execution.md):
    `CliWrap` array args, buffered vs streaming `ListenAsync`, piping, stdin,
    graceful/forceful cancellation, env isolation, and `CommandExecutionException`.
- **Hosted Workers & Schedulers (`03`--`04`)**
  - [03_generic_host_and_background_workers.md](references/03_generic_host_and_background_workers.md):
    `Host.CreateApplicationBuilder`, `IHostedService`, `BackgroundService`,
    `IHostedLifecycleService`, `PeriodicTimer`, `IServiceScopeFactory`,
    `ShutdownTimeout`, `AddWindowsService`, and `AddSystemd`.
  - [04_schedulers_ncrontab_quartz_and_licenses.md](references/04_schedulers_ncrontab_quartz_and_licenses.md):
    `NCrontab` 5/6-field UTC cron parsing, `Quartz.NET` v4 hosting and
    stateful job safety, `Quartz.Analyzers`, and factual licensing matrix
    (`Quartz` vs `Hangfire` vs `TickerQ`).
- **NuGet Authoring, MSBuild & Build Automation (`05`--`07`)**
  - [05_nuget_authoring_apicompat_and_sourcelink.md](references/05_nuget_authoring_apicompat_and_sourcelink.md):
    Multi-targeting, `PublicApiAnalyzers` (`RS0016`/`RS0017`),
    `EnablePackageValidation`/`ApiCompat`, `SourceLink`/`.snupkg`, `PolySharp`,
    `IsTrimmable`/`IsAotCompatible`, SemVer, test-scoped IVT, and OIDC publishing.
  - [06_msbuild_csproj_cpm_slnx_and_tools.md](references/06_msbuild_csproj_cpm_slnx_and_tools.md):
    SDK-style `.csproj`, `Directory.Build.props`, CPM `Directory.Packages.props`,
    `.slnx`, static `.csproj` parsing rules, `.config/dotnet-tools.json`, and
    deterministic CI `dotnet tool restore`.
  - [07_cake_frosting_and_gitversion.md](references/07_cake_frosting_and_gitversion.md):
    `Cake.Frosting` C# build host, `.cake` DSL comparison, `GitVersion`
    SemVer branching (`GitVersion.yml`), and CI variable consumption.
- **Architecture, Pipeline & Style (`08`)**
  - [08_architecture_pipeline_and_style.md](references/08_architecture_pipeline_and_style.md):
    Artifact decision matrix, ADR template, six-phase delivery pipeline with
    gates, RFC 2119 style rules, and Bad-to-Good diffs.

## Common Task Playbooks

| Task | References to Open | Matching Example |
| --- | --- | --- |
| Build an AOT-ready CLI with rich console output | `01`, `08` | `examples/spectre_cli_host/` |
| Wrap external git/docker/CLI tools safely | `02`, `08` | `examples/cliwrap_bounded_process/` |
| Run a cron-driven or periodic background worker | `03`, `04` | `examples/background_worker_crontab/` |
| Configure a Quartz.NET v4 stateful job | `04`, `03` | -- |
| Harden and publish a multi-targeted NuGet library | `05`, `06`, `08` | `examples/nuget_packagereference_cpm/` |
| Set up `.slnx`, CPM, and local tool manifests | `06`, `07` | `examples/nuget_packagereference_cpm/` |
| Automate builds & SemVer in CI with Cake/GitVersion | `07`, `05` | -- |
| Pick compatible `.NET 8--10` libraries by domain | `00` | -- |

## Pre-Flight Checklist

- [ ] Target TFMs are strictly `net8.0`, `net9.0`, or `net10.0` (`netstandard2.0` for analyzers/MSBuild tasks).
- [ ] Zero `EnvironmentVariablesDirective` registrations or secret-bearing CLI options.
- [ ] All dynamic `Spectre.Console` text uses `MarkupInterpolated` / `MarkupLineInterpolated` or `Markup.Escape(...)`.
- [ ] CLI tests inject `InvocationConfiguration.Output`/`Error` or `TestConsole` (zero global `Console.SetOut` mutation).
- [ ] `CliWrap` commands pass argument arrays, enforce `CancellationToken` timeouts, and stream unbounded output via `ListenAsync`.
- [ ] Workers use `PeriodicTimer(period, timeProvider)`, resolve scoped dependencies via `IServiceScopeFactory`, and filter graceful `OperationCanceledException`.
- [ ] Every Quartz `[PersistJobDataAfterExecution]` job declares `[DisallowConcurrentExecution]`, and `WaitForJobsToComplete = true` matches `ShutdownTimeout`.
- [ ] Third-party schedulers (`Hangfire`, `TickerQ`) have documented license/legal approval before adoption.
- [ ] Published NuGet libraries pin GA `<LangVersion>`, enable `PublicApiAnalyzers`, `EnablePackageValidation`, `IsTrimmable`, `IsAotCompatible`, `Deterministic`, `SourceLink`, and `.snupkg`, and keep `PolySharp` polyfills `internal`.
- [ ] CI publishing uses NuGet OIDC Trusted Publishing instead of long-lived static API keys.
- [ ] Versions are pinned in `Directory.Packages.props` (CPM) and tools in `.config/dotnet-tools.json`.
- [ ] Concrete app classes (`*Command`, `*Worker`, `*Job`, `*Helper`) default to `internal sealed` with zero unflagged `null!`/`default!`/`!.`.

## Examples Index

See [examples/README.md](examples/README.md) for four standalone, original
MIT-licensed `.NET 8--10` skeletons:

- `examples/spectre_cli_host/` -- `System.CommandLine` 2.0 GA `RootCommand`,
  `PosixSignalRegistration`, semantic exit codes, `Spectre.Console`
  `MarkupInterpolated`, and injected `TextWriter`.
- `examples/cliwrap_bounded_process/` -- `CliWrap` array args, timeout
  `CancellationToken`, streaming `ListenAsync`, output cap, and
  `CommandExecutionException` handling.
- `examples/background_worker_crontab/` -- `BackgroundService`, `NCrontab` UTC
  schedule parsing, `PeriodicTimer`, `IServiceScopeFactory`, and graceful
  cancellation.
- `examples/nuget_packagereference_cpm/` -- `Directory.Build.props`, CPM
  `Directory.Packages.props`, AOT-ready packable `.csproj`, and
  `PublicAPI.Shipped.txt`.
