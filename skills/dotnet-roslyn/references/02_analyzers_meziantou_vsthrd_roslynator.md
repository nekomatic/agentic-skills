# 02. Meziantou, VisualStudio.Threading & Roslynator Suites

Combine the built-in .NET SDK analyzers (`EnableNETAnalyzers`) with three
well-maintained, permissively licensed third-party suites to cover deadlocks,
ReDoS, culture bugs, cancellation propagation, and headless CLI refactoring.

## Suite Overview

| Suite | License | Prefix | Primary Strength |
| --- | --- | --- | --- |
| `Microsoft.VisualStudio.Threading.Analyzers` | MIT | `VSTHRD*` | Deadlocks, `async void`, sync-over-async, unobserved tasks |
| `Meziantou.Analyzer` | MIT | `MA*` | ReDoS regex timeouts, `CancellationToken` forwarding, culture safety |
| `Roslynator.Analyzers` | Apache-2.0 | `RCS*` | C# correctness, simplification, headless CLI `analyze`/`fix` |
| `Roslynator.CodeAnalysis.Analyzers` | Apache-2.0 | `RCS90xx` | Meta-analyzers catching bugs in custom Roslyn analyzers/generators |

Avoid deprecated `Microsoft.CodeAnalysis.FxCopAnalyzers` and archived
`dotnet/roslyn-analyzers` references; use built-in SDK analyzers plus the
maintained packages above.

## `vs-threading` Project-Type Presets

`Microsoft.VisualStudio.Threading.Analyzers` ships five `.editorconfig` presets.
Choosing the wrong preset causes noisy false positives (such as demanding
`ConfigureAwait(false)` inside ASP.NET Core apps that lack a
`SynchronizationContext`).

| Project Kind | Upstream Preset | `ConfigureAwait(false)` Policy |
| --- | --- | --- |
| Shared NuGet library | `SharedLibrary.editorconfig` | Required (`VSTHRD111`) to avoid deadlocks under sync callers |
| `JoinableTaskFactory` library | `JTFFocusedLibrary.editorconfig` | Omit `ConfigureAwait(false)` to stay on tracked context |
| GUI app (WPF/WinForms/MAUI/Avalonia) | `AppWithMainThread.editorconfig` | Enforce UI-thread rules |
| ASP.NET Core / console service | `AppWithoutMainThread.editorconfig` | Relax UI-thread rules; keep `VSTHRD002`/`100`/`110` active |
| Unit/integration tests | `Tests.editorconfig` | Relax `VSTHRD200` (`Async` suffix on test methods) |

### High-Signal `VSTHRD*` Rules

- `VSTHRD002`: Synchronous blocking (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`)
  causing thread-pool starvation or deadlocks. Fix by making callers `async`.
- `VSTHRD003`: Awaiting a foreign `Task` across `JoinableTaskFactory`
  transitions.
- `VSTHRD100`: `async void` methods outside UI event handlers. Unhandled
  exceptions crash the host process.
- `VSTHRD103`: Calling a synchronous method when an async overload exists in an
  async method.
- `VSTHRD110`: Unobserved `Task` return value (fire-and-forget silently drops
  exceptions).
- `VSTHRD200`: Missing `Async` suffix on `Task`-returning methods.

In `JoinableTaskFactory` hosts, wrap intentionally detached background work in
`using (jtf.Context.SuppressRelevance())` so it does not inherit main-thread
reentrancy dependencies.

## High-Signal `Meziantou.Analyzer` (`MA*`) Rules

Turning on all `250+` `MA*` rules in a legacy repo creates alert fatigue. Phase
in high-value security and correctness rules first:

| Rule ID | Category | Enforcement |
| --- | --- | --- |
| `MA0009` | Security / DoS | Regex must specify an explicit timeout or `RegexOptions.NonBacktracking` |
| `MA0040` | Reliability | Forward available `CancellationToken` to async overloads |
| `MA0074` | Correctness | Require explicit `StringComparison` (prevents Turkish-I bugs) |
| `MA0011` | Culture | Pass `IFormatProvider` (`CultureInfo.InvariantCulture`) to `Parse`/`ToString` |
| `MA0004` | Library Perf | Use `ConfigureAwait(false)` in class libraries (disable in ASP.NET Core apps) |
| `MA0025` | Design | Flag leftover `NotImplementedException` stubs |
| `MA0048` | Maintainability | Keep file name matching primary type name |

```csharp
// Good: compile-time generated non-backtracking regex with bounded timeout (MA0009)
[GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.NonBacktracking, matchTimeoutMilliseconds: 250)]
private static partial Regex EmailRegex();
```

```ini
[*.cs]
# Phase 1: high-signal security and reliability rules
dotnet_diagnostic.MA0009.severity = error
dotnet_diagnostic.MA0074.severity = error
dotnet_diagnostic.MA0040.severity = warning
dotnet_diagnostic.MA0011.severity = warning
dotnet_diagnostic.VSTHRD002.severity = error
dotnet_diagnostic.VSTHRD100.severity = error
dotnet_diagnostic.VSTHRD110.severity = error
```

## Roslynator Packages & Headless CLI

Roslynator separates code quality rules, formatting rules, and analyzer
meta-analyzers so you only load what you need:

- `Roslynator.Analyzers`: `RCS*` correctness and simplification rules.
- `Roslynator.Formatting.Analyzers`: Whitespace/blank-line rules (skip if they
  conflict with `dotnet format` settings).
- `Roslynator.CodeAnalysis.Analyzers`: Add to custom Roslyn analyzer and
  generator projects.
- `Roslynator.DotNet.Cli`: Headless `analyze`, `fix`, and `find-symbol` commands.

Pin the CLI locally in `.config/dotnet-tools.json` instead of installing
globally, and run targeted `fix` commands on dedicated refactoring commits:

```text
dotnet new tool-manifest
dotnet tool install Roslynator.DotNet.Cli --version 4.12.9
dotnet roslynator analyze MySolution.sln --severity-level warning --ignore-compiler-diagnostics
dotnet roslynator fix MySolution.sln --supported-diagnostics RCS1075 RCS1155 RCS1194
```

Sample high-signal rules: `RCS1075` (empty catch clause), `RCS1155` (missing
`StringComparison`), `RCS1163` (unused parameter), `RCS1194` (exception
constructors).
