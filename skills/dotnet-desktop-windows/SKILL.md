---
name: dotnet-desktop-windows
description: >-
  Build, modernize, harden, and persist state in Windows-native .NET 8, .NET 9,
  and .NET 10 desktop clients spanning WPF, WinUI 3, WinForms, and Jot tracking.
  USE FOR: WPF Fluent ThemeMode and WPF-UI, Generic Host StopAsync shutdown,
  JoinableTaskFactory and Dispatcher throttling, VirtualizingStackPanel recycling,
  BlazorWebView WPF hosting, WinUI 3 x:Bind/x:Load/x:Phase, DispatcherQueue,
  WinUIEx subclassing, CsWinRT AOT and WUI0xxx-WUI4xxx diagnostics, Mica/Acrylic
  backdrops, PasswordVault DPAPI, WinForms SetColorMode, Control.InvokeAsync,
  ShowDialogAsync, PerMonitorV2 DPI, TaskDialog, and Jot Tracker geometry
  persistence. DO NOT USE FOR: cross-platform Linux/macOS desktop toolkits,
  ASP.NET Core web APIs, post-.NET 10 previews, standalone read-only PR audits,
  or Python CLI static gate scanning.
license: MIT
compatibility: .NET 8, .NET 9, .NET 10 (C# 12-14)
metadata:
  style: tech
  domain: desktop-windows
  target-tfm: net8.0-net10.0
---

# Windows Desktop Engineering Reference (.NET 8--10)

This skill consolidates the Windows-native `.NET 8`, `.NET 9`, and `.NET 10`
desktop engineering knowledge needed to select, build, modernize, harden, and
persist state across **WPF**, **WinUI 3 / Windows App SDK**, **WinForms**, and
**Jot** state tracking applications.

## Version & API Boundary

- **Target frameworks**: Strictly `net8.0-windows`, `net9.0-windows`, and
  `net10.0-windows` (plus `net8.0-windows10.0.19041.0` through
  `net10.0-windows10.0.22621.0` for WinUI 3). Reject post-`.NET 10` previews and
  C# 15 preview features.
- **Native AOT reality**:
  - **WinUI 3**: Supported starting Windows App SDK `1.6+` with
    `CsWinRT 2.1.1+` source-generated projections and `partial` ABI-crossing
    types. Always smoke-test the published native binary.
  - **WPF & WinForms**: **NOT supported** with Native AOT or aggressive IL
    trimming in `.NET 8--10`. Use `PublishReadyToRun` and `PublishSingleFile`
    instead, or choose WinUI 3 if AOT is required.
- **Experimental diagnostic boundaries**:
  - WPF `.NET 9` Fluent `ThemeMode` may emit `WPF0001`; scope suppression
    narrowly to the entry opt-in project.
  - WinForms `.NET 9` `Application.SetColorMode` (`WFO5001`) and
    `Form.ShowDialogAsync` (`WFO5002`) emit experimental warnings on `.NET 9`;
    check your `.NET 10` SDK status and never suppress globally in libraries.
- **Deprecated / disallowed APIs**: Replace UWP-only `Window.Current`,
  `CoreDispatcher`, and `GetForCurrentView` (`WUI0xxx`); replace WinForms
  `HighDpiMode.SystemAware` with `PerMonitorV2`; replace field-based
  `[ObservableProperty]` in WinUI 3 with C# 13/14 `partial` properties
  (`WUI3xxx`).
- **C# design hygiene**: Default ViewModels, services, DI roots, and helpers to
  `internal sealed` (`public` strictly for XAML/`CsWinRT`/Designer-instantiated
  types and exported contracts). Zero unflagged `null!`, `default!`, or `!.`.
  Keep domain DTOs immutable (`sealed record`, `readonly record struct`,
  `required init`, `IReadOnlyList<T>`), propagate explicit `CancellationToken`,
  and use zero-copy `Span<T>` / `ArrayPool<T>.Shared` on hot rendering and IPC
  paths.

Read [00_baseline_and_framework_selection.md](references/00_baseline_and_framework_selection.md)
for the complete Windows framework matrix, MVVM/reactive library selector, and
licensing boundaries.

## How to Use This Skill

1. Confirm target Windows OS floor, TFM (`net8.0`--`net10.0`), Native AOT
   requirement, packaging mode (MSIX vs. unpackaged), and UI framework before
   writing code.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before declaring any Windows desktop change complete, walk the
   **Pre-Flight Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **Framework choice locks AOT and packaging upfront.** WPF and WinForms cannot
   use Native AOT in `.NET <= 10`; WinUI 3 requires Windows App SDK `1.6+` and
   `CsWinRT 2.1.1+` with `partial` ABI types; unpackaged apps lose Windows
   Package Identity APIs and require an external signed updater.
2. **UI-thread affinity is non-negotiable.** Marshal asynchronously via
   `JoinableTaskFactory.SwitchToMainThreadAsync` / `Dispatcher.InvokeAsync`
   (WPF), `DispatcherQueue.TryEnqueue` with `bool` check (WinUI 3), or
   `Control.InvokeAsync` (WinForms `.NET 9/10`). Never block with `.Result`,
   `.Wait`, or sync `Dispatcher.Invoke`, and wrap framework `async void` event
   handlers in `try/catch/finally`.
3. **Coalesce bursty producers; virtualize large lists.** Drain high-frequency
   streams through bounded `Channel<T>` (`DropOldest`) or throttled `R3` /
   `DynamicData` batches. Enable `VirtualizingStackPanel` recycling or
   `ItemsRepeater` with `x:Phase`, and never wrap a `ListView`/`DataGrid`
   inside an outer `ScrollViewer`.
4. **Symmetric teardown prevents desktop RAM leaks.** Stop and dispose `IHost`
   with `await host.StopAsync(TimeSpan.FromSeconds(5))` on exit. Detach static
   theme/system events inside `OnClosed`, detach old template parts inside
   `OnApplyTemplate`, default to `WeakReferenceMessenger`, wrap Win32 `HICON` /
   subclass handles in `SafeHandle`/`IDisposable`, and use `GCHandleType.Weak`
   plus `Interlocked.Increment` for native callbacks.
5. **Typed bindings and compile-time composition win.** Prefer WinUI 3
   `{x:Bind}` (remembering its `OneTime` default), `x:Load`, and C# 13/14
   `partial` `[ObservableProperty]`. Register DI services explicitly (or via
   `Pure.DI` for AOT) -- never use reflection namespace scans like
   `AddTransientFromNamespace` or cache-busting `CompilationProvider` joins.
6. **Least-privilege boundaries for WebView, state, IPC, and updates.** Gate
   `BlazorWebView` DevTools strictly behind `#if DEBUG`, disable permissive
   `PhotinoWindow` defaults, never persist secrets in plaintext Jot JSON (use
   `PasswordVault` / DPAPI), use `PipeOptions.CurrentUserOnly` Named Pipes for
   single-instance IPC, and enforce HTTPS + mandatory `SHA-256` + Authenticode
   on external update feeds (zero `SHA-1` fallback).
7. **DPI, HighContrast, and UIA are first-class contracts.** Target
   `PerMonitorV2` everywhere (never `SystemAware`), use theme brushes instead of
   hardcoded hex colors, keep `HighContrast` deemphasized text at opacity `1.0`
   (`>= 4.5:1`), and assign stable `AutomationId` / `AccessibleName` values.

## Capability Index

References are grouped by category prefix (`00_` baseline through `08_`
security/accessibility/diagnostics). Load one file first; add a companion only
when a task crosses boundaries.

### Baseline & Framework Selection (`00_`)
- [00_baseline_and_framework_selection.md](references/00_baseline_and_framework_selection.md): Windows framework decision matrix (WPF vs. WinUI 3 vs. WinForms vs. hybrid WebView), `.NET 8--10` AOT readiness, MVVM/reactive library selector, `Prism v9` dual-license thresholds, and packaging trade-offs.

### Modern WPF (`01_`--`02_`)
- [01_wpf_modern_fluent_and_threading.md](references/01_wpf_modern_fluent_and_threading.md): `.NET 9/10` Fluent `ThemeMode="System"` (`WPF0001`), WPF-UI `FluentWindow` & `OnClosed` leak fix, Generic Host DI with `StopAsync`, `Dispatcher.InvokeAsync`, `JoinableTaskFactory`, `VSTHRD*`, and bounded `Channel<T>` / `R3` batching.
- [02_wpf_virtualization_dpi_and_interop.md](references/02_wpf_virtualization_dpi_and_interop.md): `VirtualizingStackPanel` recycling & `ObservableCollection` reuse, WCAG `4.5:1` `HighContrast` opacity, `PerMonitorV2` DPI & safe `BitmapImage` scaling, `BlazorWebView` (`WebView.Wpf`) interop, non-AOT reality, and WPF anti-pattern diffs.

### WinUI 3 / Windows App SDK (`03_`--`04_`)
- [03_winui3_xbind_dispatcher_and_nav.md](references/03_winui3_xbind_dispatcher_and_nav.md): `{x:Bind}` compiled bindings, `x:Load`, `x:Phase`, batched `DispatcherQueue.TryEnqueue`, `NavigationView` incremental generator route maps (zero `CompilationProvider` bust), `WinUIEx`, `[UnmanagedCallersOnly]` Win32 subclassing, and `WinUIEx1003`.
- [04_winui3_aot_packaging_and_a11y.md](references/04_winui3_aot_packaging_and_a11y.md): `CommunityToolkit.Windows`, `PasswordVault` & `DataProtectionProvider`, Native AOT (`SDK 1.6+`, `CsWinRT 2.1.1+`), `WUI0xxx`--`WUI4xxx` analyzer map, MSIX vs. unpackaged (`WindowsPackageType=None`), Mica/Acrylic fallback, UIA/`x:Uid`, and anti-pattern diffs.

### Modern WinForms (`05_`)
- [05_winforms_modern_dark_async_dpi.md](references/05_winforms_modern_dark_async_dpi.md): `.NET 9/10` Dark Mode (`Application.SetColorMode`, `WFO5001`), `Control.InvokeAsync` & `Form.ShowDialogAsync` (`WFO5002`), safe event wrappers, `PerMonitorV2` (`ApplicationHighDpiMode`, `LogicalToDeviceUnits`), `TaskDialog`, `WebView.WindowsForms` + Generic Host DI, non-AOT packaging, and diffs.

### State Persistence (`06_`)
- [06_jot_config_and_state_persistence.md](references/06_jot_config_and_state_persistence.md): Jot `Tracker`, `JsonFileStore`, WPF window geometry & WinForms `SplitContainer` tracking, multi-window unique IDs, DI singleton setup, screen-bounds clamping, reset-to-defaults, and strict secrets exclusion (DPAPI/Credential Manager instead of plaintext JSON).

### Architecture, Pipeline, Style, Security & Diagnostics (`07_`--`08_`)
- [07_architecture_pipeline_and_style.md](references/07_architecture_pipeline_and_style.md): Windows desktop Socratic question tree, 1-page ADR template with EARS/RFC 2119 clauses, 6-phase delivery pipeline with stop-gates and retry cap, normative C# hygiene style rules, zero-copy rendering/plotting patterns (`ArrayPool`, `MinMaxCache`, `ConditionalWeakTable`), and positive replacement table.
- [08_security_accessibility_and_diagnostics.md](references/08_security_accessibility_and_diagnostics.md): WebView/`PhotinoWindow` least-privilege hardening, DPAPI/Credential Manager, `SqliteConnectionStringBuilder`, `CurrentUserOnly` Named Pipe IPC, `Velopack` HTTPS + mandatory `SHA-256` + Authenticode, Win32 `SafeHandle`/`DestroyIcon`, `WCAG 4.5:1` `HighContrast`, testing pyramid (`TUnit`/`FakeTimeProvider`/`FlaUI` UIA3), and diagnostic quick-reference table.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `.NET 8`, `.NET 9`, or `.NET 10` (no post-`.NET 10` previews; no `PublishAot` on WPF or WinForms).
- [ ] DI registers every window, ViewModel, and service explicitly (zero reflection namespace scans) and awaits `IHost.StopAsync` + `Dispose` on exit.
- [ ] UI thread updates marshal asynchronously (`JoinableTaskFactory`, `Dispatcher.InvokeAsync`, `DispatcherQueue.TryEnqueue`, `Control.InvokeAsync`) with zero `.Result`/`.Wait` deadlocks and `try/catch` around `async void` event handlers.
- [ ] Large lists virtualize (`VirtualizingStackPanel` recycling or `ItemsRepeater` + `x:Phase`) without outer `ScrollViewer` wrappers; bursty producers batch via bounded `Channel<T>` or throttled streams.
- [ ] Static theme/system events detach in `OnClosed`, template parts detach in `OnApplyTemplate`, messaging defaults to `WeakReferenceMessenger`, and Win32 handles/callbacks use `SafeHandle`/`GCHandleType.Weak`/`Interlocked.Increment`.
- [ ] WinUI 3 views use `{x:Bind}` / `x:Load` / `partial` `[ObservableProperty]` (`WUI3xxx`), check `MicaController`/`DesktopAcrylicController.IsSupported`, and avoid UWP-only APIs (`WUI0xxx`).
- [ ] `ApplicationHighDpiMode` / manifest declares `PerMonitorV2` (never `SystemAware`), theme brushes replace hardcoded hex colors, `HighContrast` opacity hits `1.0` (`>= 4.5:1`), and interactive controls expose `AutomationId` / `AccessibleName`.
- [ ] `BlazorWebView` DevTools are gated inside `#if DEBUG`, external links allowlist `https://`, local IPC uses `PipeOptions.CurrentUserOnly` Named Pipes, and secrets stay in `PasswordVault`/DPAPI (never plaintext Jot JSON).
- [ ] Unpackaged external auto-updates enforce HTTPS + mandatory `SHA-256` (`FixedTimeEquals`, zero `SHA-1` fallback) + Authenticode signing.
- [ ] Code defaults concrete non-XAML/non-CsWinRT types to `internal sealed`, keeps DTOs immutable (`sealed record`/`readonly record struct`/`required init`), and contains zero unflagged `null!`/`default!`/`!.`.

## Where to Look Inside This Skill

- `references/` -- category-prefixed deep dives indexed above. Read only the one matching your task.
- [examples/README.md](examples/README.md) -- index of three original `.NET 8--10` Windows desktop skeletons:
  - `examples/wpf_fluent_virtualized/` -- Generic Host DI with `StopAsync`, `ThemeMode="System"`, `VirtualizingStackPanel` recycling, `AsyncRelayCommand`, `PerMonitorV2` manifest, and `internal sealed` services.
  - `examples/winui3_xbind_dispatcher/` -- `{x:Bind}` with `x:Load`/`x:Phase`, `DispatcherQueue.TryEnqueue` batching, CsWinRT-safe bindings, explicit `CancellationToken`, clean teardown, and validated state storage.
  - `examples/winforms_dpi_async/` -- `Application.SetColorMode(SystemColorMode.Dark)`, `PerMonitorV2` manifest, `Control.InvokeAsync`, `Form.ShowDialogAsync`, `TaskDialog`, and `internal sealed` service.
