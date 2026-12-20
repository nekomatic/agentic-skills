# Visual Studio IDE C# Extensions Gate Rules

Static rule catalog for `scripts/audit_vs_ide_extensions.py`. Scope is strictly
**Visual Studio IDE (Community, Pro, Enterprise on Windows) C# extensions** --
zero VS Code. Covers out-of-proc `VisualStudio.Extensibility`
(`net8.0`/`net9.0`/`net10.0`) and classic in-proc `VSSDK` /
`Community.VisualStudio.Toolkit` (`net472`/`net48`).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `VSE001` | `ERROR` | Post-.NET 10 preview TFM (major >= 11) in `.csproj`/`.props` | Violates `.NET 8/9/10` support policy | Cap out-of-proc `VisualStudio.Extensibility` TFMs at `net8.0`/`net9.0`/`net10.0` |
| `VSE002` | `ERROR` | `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or `async void` inside VS IDE extension C# code | Freezes `devenv.exe` UI thread and causes `JTF` deadlocks (`VSTHRD002`/`VSTHRD100`) | Use `async Task` + `JoinableTaskFactory` (`RunAsync` + `FileAndForget`) |
| `VSE003` | `ERROR` | Classic synchronous `: Package` base class or `: AsyncPackage` omitting `AllowsBackgroundLoading = true` | Forces synchronous package load on VS UI thread (`VSSDK001`/`VSSDK002`/`VSSDK004`) | Derive from `AsyncPackage` or `ToolkitPackage` with `[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]` |
| `VSE004` | `ERROR` | Eager `[ProvideAutoLoad(...NoSolution_string...)]` registration | Slows Visual Studio startup globally for all users (`VSSDK004`/`VSSDK010`) | Load on demand or scope `[ProvideAutoLoad]` with `PackageAutoLoadFlags.BackgroundLoad` and narrow `UIContextRules` |
| `VSE005` | `ERROR` | `DialogPage` or `BaseOptionPage<T>` subclass missing `[ComVisible(true)]` | Breaks Tools -> Options page activation (`CVST002`) | Decorate `DialogPage` / `BaseOptionPage<T>` subclasses with `[ComVisible(true)]` |
| `VSE006` | `WARN` | `GetServiceAsync(` result used without null check (`is null`/`== null`/`Assumes.NotNull`) | Throws `NullReferenceException` when optional VS services are unavailable (`VSSDK006`) | Guard with `Assumes.NotNull` or explicit null check and pass `DisposalToken` |
| `VSE007` | `WARN` | Fire-and-forget `Task.Run` / `JoinableTaskFactory.RunAsync` missing `.FileAndForget(`, or `UpdateStatusBar`/`EnvDTE` call missing `SwitchToMainThreadAsync` | Swallows background exceptions or hits wrong-thread COM access (`VSTHRD010`, `VSSDK007`) | Route background faults to `.FileAndForget(...)` and call `SwitchToMainThreadAsync(ct)` before UI/COM |
| `VSE008` | `WARN` | `.csproj` missing `Microsoft.VisualStudio.Threading.Analyzers`, `Microsoft.VisualStudio.SDK.Analyzers`, or `Community.VisualStudio.Toolkit.Analyzers` | Drops compile-time threading, package, and `CVST` safety nets | Reference `VSTHRD`, `VSSDK` (`001`--`010`, `012`), and `CVST` (`001`--`010`) analyzers with warnings-as-errors in CI |

## Configuration Options

`assets/visualstudio-ide-csharp-extensions-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default). Never suppress
  `VSE001` or `VSE002`.

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for
  line-level checks.
- Note that `Microsoft.VisualStudio.SDK.Analyzers` defines `VSSDK001`--`VSSDK010`
  and `VSSDK012` (there is no `VSSDK011`).
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
