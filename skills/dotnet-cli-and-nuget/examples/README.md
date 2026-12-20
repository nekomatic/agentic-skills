# Examples

Original MIT-licensed `.NET 8--10` integration skeletons demonstrating how the
patterns from `references/` wire together. These folders are focused source
subsets (not buildable solutions) and contain zero binaries or build outputs.

| Folder | Pairs With Reference | Key Patterns |
| --- | --- | --- |
| `spectre_cli_host/` | `01`, `08` | `System.CommandLine` 2.0 GA `RootCommand`, `PosixSignalRegistration`, semantic exit codes, `Spectre.Console` `MarkupInterpolated`, injected `TextWriter` |
| `cliwrap_bounded_process/` | `02`, `08` | `CliWrap` array args, timeout `CancellationToken`, streaming `ListenAsync` with line cap, `CommandExecutionException` |
| `background_worker_crontab/` | `03`, `04` | `BackgroundService`, `NCrontab` UTC parsing, `PeriodicTimer(period, timeProvider)`, `IServiceScopeFactory`, graceful `OperationCanceledException` filter |
| `nuget_packagereference_cpm/` | `05`, `06`, `08` | `Directory.Build.props`, CPM `Directory.Packages.props`, AOT-ready packable `.csproj`, `PublicAPI.Shipped.txt` |

All examples use `internal sealed` defaults, explicit `CancellationToken` flow,
zero `null!`/`default!`/`!.` suppressions, and target `net8.0;net9.0;net10.0`.
