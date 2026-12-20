# .NET CLI, Workers, Schedulers & NuGet Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `CWN001` | `ERROR` | `EnvironmentVariablesDirective` registered in `System.CommandLine` CLI | Lets `[env:key=value]` override env vars and encourages secrets in `argv` | Remove directive or strictly allowlist non-secret keys; load secrets via vault/env |
| `CWN002` | `ERROR` | Raw `AnsiConsole.Markup($"...")` / `MarkupLine($"...")` | Untrusted `[` / `]` chars crash the markup parser or spoof styling | Use `AnsiConsole.MarkupInterpolated($"...")` / `MarkupLineInterpolated($"...")` |
| `CWN003` | `ERROR` | `[PersistJobDataAfterExecution]` without `[DisallowConcurrentExecution]` | Concurrent Quartz job executions overwrite `JobDataMap` state | Pair `[DisallowConcurrentExecution]` with `[PersistJobDataAfterExecution]` |
| `CWN004` | `ERROR` | `<LangVersion>preview</LangVersion>` in library `.csproj` | Couples shipped NuGet builds to unstable compiler behavior | Pin a released C# language version (`12`, `13`, `14`, or `latest`) |
| `CWN005` | `WARN` | Packable library `.csproj` missing `IsTrimmable` or `EnablePackageValidation` | Ships untrimmed/breaking binary API updates undetected | Enable `<IsTrimmable>true</IsTrimmable>` and `<EnablePackageValidation>true</EnablePackageValidation>` |
| `CWN006` | `WARN` | `Console.SetOut(` / `Console.SetError(` global stream mutation | Breaks parallel test suites and leaks output across async tests | Inject `InvocationConfiguration.Output`/`Error` or `TestConsole` |
| `CWN007` | `WARN` | `Hangfire` or `TickerQ` package reference in `.csproj`/`.props` | `Hangfire` is `LGPL-3.0`/commercial Pro; `TickerQ` 5.x+ is commercial EULA | Confirm legal/license approval or use Apache-2.0 `Quartz .NET` / BCL `PeriodicTimer` |
| `CWN008` | `WARN` | `public [sealed] class *Helper/*Worker/*Job/*Command` in app projects | Over-exposes internal CLI/worker implementations as public API | Default concrete app helpers/workers/jobs/commands to `internal sealed` |

## Notes

- `CWN005` inspects `.csproj` files containing `<GeneratePackageOnBuild>true</GeneratePackageOnBuild>` or `<PackageId>`.
- `CWN008` does not apply to intentionally exported public SDK libraries.
