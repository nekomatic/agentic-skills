# Visual Studio IDE C# Extensions Two-Pass Audit Rubric

## Contents

- [Severity Rules](#severity-rules)
- [Rule Catalog](#rule-catalog)
- [Pass 2 False-Positive Filters](#pass-2-false-positive-filters)

## Severity Rules

- **`BLOCK`**: UI-thread deadlocks or freezes, synchronous package startup
  regressions, or post-.NET 10 target moniker violations.
- **`CONCERNS`**: Startup bloat (`NoSolution` auto-load), broken `DialogPage`
  COM visibility, uninitialized commands, leaked event handlers or brokered
  proxies, hardcoded WPF theme colors, or missing/suppressed analyzer checks.
- **`INFO`**: Out-of-proc `VisualStudio.Extensibility`, background async tool
  windows, `IServiceCollection` DI, `RemoteUserControl`, and justified hybrid
  shims.

## Rule Catalog

### 1. Blocking the Visual Studio UI Thread (`BLOCK`)

- **Look for**: `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, `async void`
  methods or lambdas (`VSTHRD002`/`100`/`101`), unobserved task calls
  (`VSTHRD110`), missing `ConfigureAwait(false)` in non-UI helpers
  (`VSTHRD111`), or blocking I/O / UI service calls inside MEF
  `[ImportingConstructor]` methods (`VSSDK008`).
- **Fix**: Return `Task`, hop off the UI thread with `TaskScheduler.Default`,
  marshal back with `JoinableTaskFactory.SwitchToMainThreadAsync(ct)`
  (`VSTHRD010`), and route fire-and-forget work to `.FileAndForget(...)`.

### 2. Sync `Package` or Missing `AllowsBackgroundLoading = true` (`BLOCK`)

- **Look for**: Classic extensions inheriting synchronous `Package` (`VSSDK001`)
  or using `AsyncPackage`/`ToolkitPackage` without
  `AllowsBackgroundLoading = true` on `[PackageRegistration]` (`VSSDK002`).
- **Fix**: Prefer out-of-proc `VisualStudio.Extensibility` (`Extension`) or
  migrate to `AsyncPackage` / `ToolkitPackage` with
  `AllowsBackgroundLoading = true`.

### 3. Post-.NET 10 Target Moniker (`BLOCK`)

- **Look for**: Post-.NET 10 preview target monikers in out-of-proc extension
  `.csproj` or `Directory.Build.props` files.
- **Fix**: Pin `net8.0`, `net9.0`, or `net10.0` (or `net472`/`net48` for classic
  in-proc VSSDK).

### 4. Eager Startup `[ProvideAutoLoad]` (`CONCERNS`)

- **Look for**: Auto-loading on `NoSolution`, `SolutionExists`, or
  `ShellInitialized` when functionality is only needed for a specific file or
  project type, or omitting `PackageAutoLoadFlags.BackgroundLoad` (`VSSDK004`,
  `VSSDK010`).
- **Fix**: Remove auto-load in favor of on-demand commands/tool windows, or
  scope `[ProvideAutoLoad]` with `BackgroundLoad` and narrow
  `[ProvideUIContextRule]` expressions.

### 5. Options, Profiles, Fonts/Colors & Command Wiring (`CONCERNS`)

- **Look for**: `DialogPage` or `BaseOptionPage<T>` missing `[ComVisible(true)]`
  (`CVST002`), wrong attribute types in `[ProvideOptionPage]` /
  `[ProvideProfile]` (`CVST003`/`004`), uninitialized `[Command]` classes
  missing `RegisterCommandsAsync()` (`CVST005`), or missing font/color GUIDs
  and registration (`CVST006`--`010`). Also flag secrets stored in `.vssettings`.
- **Fix**: Add `[ComVisible(true)]`, align registration attributes, initialize
  commands and font/color providers in `InitializeAsync`, and move secrets to
  OS credential storage.

### 6. Unguarded `GetServiceAsync`, Event Leaks & Brokered Proxies (`CONCERNS`)

- **Look for**: Assuming `GetServiceAsync` / `GetProxyAsync` never returns
  `null` (`VSSDK006`), missing `finally`/`using` disposal on brokered proxies,
  `VS.Events` / `IWpfTextView` / `ITextBuffer` `+=` handlers without matching
  `-=` unsubscribe, or static collections holding `IWpfTextView` or
  `ITextSnapshot`.
- **Fix**: Guard service lookups against `null`, dispose proxies
  deterministically, and unsubscribe events in `Dispose()` or `Closed`.

### 7. Hardcoded WPF Tool Window Colors (`CONCERNS`)

- **Look for**: Literal colors (`White`, `Black`, `#FFFFFF`, `#1E1E1E`) or
  `StaticResource` theme brushes inside tool window or dialog XAML.
- **Fix**: Use `toolkit:Themes.UseVsTheme="True"` or `DynamicResource`
  references to `VsBrushes` / `VsColors` / `EnvironmentColors`.

### 8. Missing or Suppressed `VSTHRD` / `VSSDK` / `CVST` Analyzer Triad (`CONCERNS`)

- **Look for**: Extension projects missing
  `Microsoft.VisualStudio.Threading.Analyzers`,
  `Microsoft.VisualStudio.SDK.Analyzers` (`VSSDK001`--`010`, `VSSDK012`), or
  `Community.VisualStudio.Toolkit.Analyzers` (`CVST001`--`010`), or
  unjustified `#pragma warning disable` / `<NoWarn>` suppressions.
- **Fix**: Enable all applicable analyzers with warnings-as-errors in CI and
  require explicit owner justification for any suppression.

## Pass 2 False-Positive Filters

- Hybrid `RequiresInProcessHosting = true` + `[ProvideBrokeredServiceHubService]`
  documented for legacy `IVs*`/COM/`EnvDTE` access is **CLEAN**.
- Classic WPF `ToolWindowPane` / `BaseToolWindow<T>` maintained for existing
  in-proc UI when `RemoteUserControl` is insufficient is **INFO**.
- Scoped `[ProvideUIContextRule]` matching a custom file extension with
  `PackageAutoLoadFlags.BackgroundLoad` is **CLEAN**.
- `public` visibility on VS-activated `AsyncPackage`, `DialogPage`,
  `BaseOptionPage<T>`, `ToolWindowPane`, or `Extension` entrypoints is
  **CLEAN** (required for COM/pkgdef/SDK discovery).
- `JTF.Run(...)` inside a mandatory synchronous COM interface override with a
  comment explaining why async is unavailable is **INFO**.
