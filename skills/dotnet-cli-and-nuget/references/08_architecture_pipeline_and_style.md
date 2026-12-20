# Architecture, Delivery Pipeline & RFC 2119 Style Rules (.NET 8--10)

## Contents

- [1. Artifact Selection Matrix](#1-artifact-selection-matrix)
- [2. Six-Phase Delivery Pipeline](#2-six-phase-delivery-pipeline)
- [3. Normative RFC 2119 Style Rules](#3-normative-rfc-2119-style-rules)
- [4. ADR Template](#4-adr-template)

## 1. Artifact Selection Matrix

| Workload | Recommended Stack | Rejected Anti-Pattern |
| --- | --- | --- |
| Native AOT CLI tool | `System.CommandLine` 2.0 GA + `Spectre.Console` | `EnvironmentVariablesDirective`, raw `Markup($"...")` |
| External process runner | `CliWrap` array args + `ListenAsync` | `Process.Start("cmd.exe /c ...")` |
| Single-node periodic worker | `BackgroundService` + `PeriodicTimer` + `NCrontab` | `while` + `Task.Delay` drift loop |
| Persistent clustered schedule | `Quartz.NET` v4 (`Apache-2.0`) | Unapproved `Hangfire`/`TickerQ` license |
| Multi-day saga / approval | `Temporal` / `DurableTask` / `Elsa` | Bare cron loop holding workflow state |
| Reusable NuGet library | Multi-target + `ApiCompat` + `SourceLink` + OIDC | `LangVersion=preview` + static API key |

## 2. Six-Phase Delivery Pipeline

1. **Frame**: Confirm artifact type, target TFMs (`net8.0`/`net9.0`/`net10.0`),
   and Native AOT requirement.
2. **Design & Licensing Gate (`GATE-1`)**: Verify scheduler/tool licenses,
   secret ingestion strategy (env/keystore/stdin), and `ShutdownTimeout` math.
3. **Implement**: Build `internal sealed` commands, workers, or tracked SDK
   contracts with explicit `CancellationToken` flow.
4. **Harden & Verify (`GATE-2`)**: Check zero `EnvironmentVariablesDirective`,
   zero raw `AnsiConsole.Markup($"...")`, `[DisallowConcurrentExecution]` paired
   with `[PersistJobDataAfterExecution]`, and zero `Console.SetOut` in tests.
5. **Package & Hygiene**: Run `PublicApiAnalyzers`, `EnablePackageValidation`,
   `IsTrimmable`, `IsAotCompatible`, CPM, `.slnx`, and tool manifest checks.
6. **Ship (`GATE-3`)**: Publish via NuGet OIDC Trusted Publishing with
   deterministic portable symbols (`.snupkg` + `SourceLink`).

## 3. Normative RFC 2119 Style Rules

- **MUST** use `AnsiConsole.MarkupInterpolated` / `MarkupLineInterpolated` or
  `Markup.Escape` for dynamic console text.
- **MUST** pair `[PersistJobDataAfterExecution]` with
  `[DisallowConcurrentExecution]`.
- **MUST** keep `PolySharp` polyfills `internal` and ban
  `<LangVersion>preview</LangVersion>` in shipped libraries.
- **MUST** pass external process arguments as arrays (`string[]`), never raw
  shell strings.
- **SHOULD** use `PeriodicTimer(period, timeProvider)` and inject
  `InvocationConfiguration.Output`/`Error` or `TestConsole` for testing.
- **SHOULD** default concrete `*Command`, `*Worker`, `*Job`, and `*Helper`
  types to `internal sealed` with zero unflagged `null!`, `default!`, or `!.`.

## 4. ADR Template

```markdown
# ADR: <CLI / Worker / Library Name>

- **Status**: Proposed | Accepted | Superseded
- **Artifact Type**: CLI | Worker | Scheduler | NuGet Library | Build Host
- **Target TFMs**: net8.0 | net9.0 | net10.0 (netstandard2.0 for analyzers)
- **Native AOT Required**: Yes | No
- **License Check**: MIT | Apache-2.0 | Approved Exception

## Decision & Trade-Offs
- Selected stack:
- Alternatives rejected:
- Shutdown/drain or binary-compatibility plan:

## Verification Gates
- `CWN001`--`CWN008` clean:
- `PublicApiAnalyzers` / `EnablePackageValidation` enabled (if NuGet lib):
- `TestConsole` / `FakeTimeProvider` unit tests planned:
```
