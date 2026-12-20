# .NET Slopwatch Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `SW001` | `ERROR` | Disabled tests (`Skip =` or `[Ignore]` in `.cs`) | Hides failing regressions while reporting green test runs | Fix the failing test or document a time-bounded issue ticket |
| `SW002` | `WARN` | `#pragma warning disable` without obvious justification | Silences compiler/analyzer warnings instead of fixing root causes | Fix the diagnostic or scope tightly with `#pragma warning restore` and rationale |
| `SW003` | `ERROR` | Empty `catch { }` / `catch (Exception) { }` block | Swallows runtime errors silently, breaking observability and state invariants | Handle specifically, log/rethrow, or return a typed `ErrorOr`/`Result` failure |
| `SW004` | `ERROR` | Global `<NoWarn>` in `.csproj` / `Directory.Build.props` | Masks warnings across an entire project or solution | Remove global `<NoWarn>` and resolve underlying diagnostics |
| `SW005` | `WARN` | `Task.Delay` or `Thread.Sleep` in `*Test*.cs` | Masks race conditions with arbitrary sleeps; causes flaky slow CI | Inject `TimeProvider` and advance `FakeTimeProvider` or use async signals |
| `SW006` | `WARN` | Inline `PackageReference... Version="..."` when `Directory.Packages.props` exists | Bypasses Central Package Management (CPM), causing version drift | Move version pin to `Directory.Packages.props` (`<PackageVersion>`) |
| `SW007` | `WARN` | Null-forgiving operator (`null!` / `!.`) in C# source | Silences nullable flow analysis and hides runtime `NullReferenceException` risks | Use `required init`, `Option<T>`, `Result<T, E>`, `ErrorOr<T>`, `Try*(out var...)`, or explicit guards |

## Baseline Ratchet (`assets/slopwatch-baseline.json`)

Use `--baseline <path>` on brownfield solutions to record pre-existing accepted
rule/file entries so CI fails **only** on newly introduced shortcuts. Periodically
shrink the baseline down to zero.

## Boundary Note

- For **prose/documentation** slop (fluff, filler, cliches), use `anti slop critic`.
- For **repository structure** (`AGENTS.md`, `.gitignore`, `.slnx`, `applyTo`), use `repo hygiene audit`.
