---
name: dotnet-desktop-crossplatform
description: >-
  Build, architect, harden, package, and test cross-platform .NET desktop
  applications on .NET 8, .NET 9, and .NET 10 using Avalonia UI, Uno Platform
  Skia Desktop (MVUX), .NET MAUI Blazor Hybrid, Photino.NET, and Terminal.Gui v2.
  USE FOR: compiled AXAML bindings, Pure.DI, FluentAvalonia, Ursa.Avalonia
  overlays, Uno IFeed/IState/RouteMap, BlazorWebView JS interop,
  CommunityToolkit.Mvvm partial ObservableProperty, ReactiveUI SourceGenerators,
  R3 SwapListCore batching, DynamicData SourceCache, AvalonEdit custom margins,
  AvalonDock MVVM layouts, ScottPlot FastSignalSourceDouble, ComputeSharp
  cleanup, Velopack SHA-256 updates, CurrentUserOnly Named Pipe IPC, FlaUI UIA3,
  and Avalonia.Headless testing. DO NOT USE FOR: post-.NET 10 previews,
  Windows-only WPF/WinUI 3/WinForms host authoring, standalone ASP.NET Core web
  APIs, or non-.NET GUI toolkits.
license: MIT
compatibility: .NET 8, .NET 9, .NET 10 (C# 12-14)
metadata:
  style: tech
  domain: desktop-crossplatform
  target-tfm: net8.0-net10.0
---

# Cross-Platform .NET Desktop Engineering Reference (.NET 8--10)

This skill consolidates the framework, MVVM/reactive state, specialized editor
and docking controls, lightweight WebView/console hosts, high-performance
graphics, packaging, local IPC, security, and automated testing knowledge needed
to build, harden, and maintain cross-platform desktop applications on `.NET 8`,
`.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` (including
  `net8.0-desktop` / `net9.0-desktop` / `net10.0-desktop`,
  `net10.0-windows10.0.19041.0`, and `net10.0-maccatalyst`). Exclude all
  post-`.NET 10` preview TFMs and post-`C# 14` preview syntax.
- **Language versions**: `C# 12--14`. On `C# 13/14` (`.NET 9/10`), prefer
  `partial` properties for `[ObservableProperty]` declarations (aligning with
  modern source-generator and WinRT projection rules).
- **Platform matrix boundaries**:
  - **Avalonia UI** and **Uno Platform Skia Desktop**: Windows, macOS, and Linux
    with strong Native AOT readiness.
  - **.NET MAUI & Blazor Hybrid**: Windows (WinUI 3) and Mac Catalyst only; no
    official Linux desktop head in `.NET 8--10`.
  - **Terminal.Gui v2** and **Photino.NET**: Windows, macOS, and Linux
    lightweight non-XAML hosts.
- **Deprecated / archived APIs & licensing gates**:
  - On `.NET 10` MAUI, replace `ListView`/`TableView` with `CollectionView`.
  - Legacy open-source `Avalonia.Controls.TreeDataGrid` is archived; newer
    active development lives in paid commercial tiers. Prefer MIT
    `Ursa.Avalonia` or built-in virtualized `ItemsRepeater` / `ListBox`.
  - `Prism v9` uses a dual commercial/community license above revenue/seat
    thresholds. Default to MIT `CommunityToolkit.Mvvm`, `ReactiveUI`, `R3`, or
    Apache-2.0 `Uno.Extensions.Reactive` (MVUX) unless Prism licensing is approved.
- **C# design hygiene**: Default ViewModels, services, helpers, caches, and
  adapters to `internal sealed`; reserve `public` strictly for XAML/framework
  activation boundaries (`Application`, `Window`, `UserControl`, `Page`,
  exported converters, or test entry points). Use immutable DTOs/messages
  (`sealed record`, `readonly record struct`, `required init`), explicit
  `CancellationToken` propagation, zero unflagged `null!`/`default!`/`!.`, and
  zero-copy spans / `ArrayPool<T>` on hot rendering or IPC paths.

Read [00_baseline_crossplatform_matrix.md](references/00_baseline_crossplatform_matrix.md)
for the complete framework matrix, Native AOT status, OS coverage, and package
licensing comparison.

## How to Use This Skill

1. Confirm target OS matrix (especially Linux support), TFM (`net8.0`--`net10.0`),
   deployment mode (JIT vs. Native AOT/trimmed), and security boundary (local
   WebView, auto-updater, IPC, secret storage).
2. Open the **single most specific** reference file from the **Capability
   Index** below. Load a companion reference only when a task crosses framework,
   MVVM, control, or packaging boundaries.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before finishing any desktop UI, interop, updater, or packaging change,
   walk the **Pre-Flight Checklist** below.

## Mental Model (7 Invariants)

1. **Zero reflection on AOT and binding hot paths.** Enable compiled bindings
   (`AvaloniaUseCompiledBindingsByDefault` + `x:DataType`, Uno `x:Bind` / C#
   Markup, MAUI `x:DataType`), source-generated `JsonSerializerContext`,
   `[module: DapperAot]`, and explicit DI (or compile-time `Pure.DI`). Treat
   `IL2026` and `IL3050` warnings as build errors in AOT CI jobs.
2. **UI thread ownership is non-negotiable.** Never write `async void` outside
   event-handler signatures, never call `.Result` or `.Wait()` on the UI thread,
   and batch high-frequency background bursts via `R3` `ObserveOnDispatcher`
   (`SwapListCore`), `DynamicData` `Edit(...)` + `ObserveOn`, or throttled
   `16--33 ms` render ticks.
3. **Immutable domain state crosses boundaries; observable wrappers stay at
   the edge.** Keep DTOs, rows, route payloads, and messenger contracts
   immutable (`sealed record`, `readonly record struct`, `ImmutableArray<T>`).
   In MVUX, emit fresh snapshots on every `IFeed<T>` / `IState<T>` update.
4. **Symmetric lifecycle and handle disposal prevent silent leaks.** Detach
   template-part events in `OnApplyTemplate` and `OnDetachedFromVisualTree`,
   bind `ReactiveUI` streams inside `WhenActivated` + `.DisposeWith`, default to
   `WeakReferenceMessenger` (unregistering in `Dispose`), wrap Win32 `HICON` /
   handles in `SafeHandle`, resolve `HWND` per window instance, and track GPU
   shader panels via `ConditionalWeakTable`.
5. **Treat every WebView bridge and local IPC frame as untrusted input.** Disable
   DevTools outside `#if DEBUG`, restrict `PhotinoWindow` capabilities explicitly,
   validate `[JSInvokable]` paths and byte lengths, reject remote HTTP origins
   in privileged hosts, and use `NamedPipe*Stream` (`PipeOptions.CurrentUserOnly`)
   or owner-only Unix Domain Sockets (`0600`) instead of TCP localhost ports.
6. **Fail closed on updates and never embed client secrets.** Desktop binaries
   are trivially decompilable. Authenticate users as public clients with PKCE
   and persist tokens in OS vaults (DPAPI / Keychain / `libsecret` /
   `ISecureStorage`). Serve `Velopack` feeds strictly over HTTPS with code
   signing and reject manifests missing `SHA256` (avoiding upstream `SHA-1`
   fallback).
7. **Automate from the bottom of the testing pyramid upward.** Keep most tests
   in fast VM unit suites (`TUnit`/`xUnit v3` + `FakeTimeProvider`), verify
   layout/bindings/keys with headless UI runners (`Avalonia.Headless`,
   `Terminal.Gui` `ITimeProvider`), and reserve `FlaUI.UIA3` (with explicit
   `CloseTimeout` and `AutomationId`) for real-OS smoke coverage.

## Capability Index

References are organized by category prefix (`00_` baseline through `07_`
testing/security/diagnostics). Start with one file; load a companion only when
crossing boundaries.

### Baseline & Host Matrix (`00_`)
- [00_baseline_crossplatform_matrix.md](references/00_baseline_crossplatform_matrix.md):
  Avalonia vs. Uno Skia vs. MAUI Blazor Hybrid vs. Photino.NET vs. Terminal.Gui
  v2 matrix, TFMs, Native AOT/trimming status, rendering engines, licensing
  (MIT/Apache-2.0 vs. Prism v9 vs. archived TreeDataGrid), and C# hygiene rules.

### Cross-Platform UI Frameworks (`01_`--`03_`)
- [01_avalonia_ui_and_aot.md](references/01_avalonia_ui_and_aot.md):
  Synchronous DI/`Pure.DI` bootstrap, `AvaloniaUseCompiledBindingsByDefault` &
  `x:DataType`, `FluentAvalonia` `OnApplyTemplate` cleanup & `[GeneratedRegex]`,
  `Ursa.Avalonia` overlays & virtualization, tray `OnExplicitShutdown` &
  `StorageProvider`, Native AOT `JsonSerializerContext` + `DapperAot` SQLite, and
  `Avalonia.Headless.XUnit`.
- [02_uno_platform_and_mvux.md](references/02_uno_platform_and_mvux.md):
  Skia Desktop (`net10.0-desktop`) host & DI, MVUX `IFeed<T>` / `IState<T>` /
  `IListFeed<T>` / `Message<T>`, C# Markup vs. XAML `x:Bind`, `ViewMap` /
  `RouteMap` navigation & secret-free config, Native AOT trimming,
  `CommunityToolkit.WinUI` reuse, and `IIncrementalGenerator` vs. v1 diffs.
- [03_maui_and_blazor_hybrid.md](references/03_maui_and_blazor_hybrid.md):
  `ExtendsContentIntoTitleBar`, `#if WINDOWS`/`MACCATALYST` DI, `BlazorWebView`
  & RCL sharing, untrusted JS interop guards, `#if DEBUG` DevTools gating,
  single HTTPS `AddHttpClient`, `ISecureStorage`, per-window `HWND`, `SafeHandle`
  `DestroyIcon`, and `.NET 10` `CollectionView`.

### MVVM, Reactive State & Live Collections (`04_`)
- [04_mvvm_reactive_and_dynamicdata.md](references/04_mvvm_reactive_and_dynamicdata.md):
  `CommunityToolkit.Mvvm` (`partial` `[ObservableProperty]`, `WUI3xxx`,
  `[RelayCommand]`, `WeakReferenceMessenger` vs. `StrongReferenceMessenger`),
  `ReactiveUI.SourceGenerators` (`UseRequired`, `WhenActivated`, `WhenAnyValue`),
  `R3` `SwapListCore` batching & `TimeProvider`, `DynamicData` `SourceCache` /
  `SourceList` / `Optional<T>` / virtualization, and MVVM/Prism v9 comparison.

### Specialized Controls (`05_`)
- [05_specialized_desktop_controls.md](references/05_specialized_desktop_controls.md):
  `AvalonEdit` custom `AbstractMargin` (visual lines, `VerticalOffset`, frozen
  brushes, `IBackgroundRenderer`, `.xshd` syntax definitions) and `AvalonDock`
  v5 MVVM layouts (`DockingManager` vs. `ToggleDockingManager`, 6-zone splits,
  `ArcDarkTheme`/`ArcLightTheme`, `XmlLayoutSerializer` `ContentId` guards).

### Alternative Hosts, Graphics, Packaging & IPC (`06_`)
- [06_packaging_hosts_graphics_and_ipc.md](references/06_packaging_hosts_graphics_and_ipc.md):
  Hardened `Photino.NET`, `Terminal.Gui` v2 (`IApplication`, `InvokeAsync`),
  `ScottPlot` 5 (`FastSignalSourceDouble`, `MinMaxCache`), `ComputeSharp`
  `ConditionalWeakTable` & `SkiaSharp` zero-copy `ArrayPool`, `Velopack`
  HTTPS + `SHA-256` fail-closed updates & code signing (plus MSIX/AppImage/DMG
  notes), and single-instance Named Pipe `CurrentUserOnly` / UDS `0600` IPC.

### Testing, Security & Diagnostics (`07_`)
- [07_testing_security_and_diagnostics.md](references/07_testing_security_and_diagnostics.md):
  Testing pyramid (`TUnit`/`xUnit v3`, `Avalonia.Headless`, `FlaUI.UIA3`
  `CloseTimeout`), DPAPI / Keychain / `libsecret` secret hygiene, Win32 handle
  disposal & `JoinableTaskFactory`, and master symptom-to-fix anti-pattern table.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (no post-`.NET 10`
  previews); OS matrix matches framework support (no Linux target on MAUI).
- [ ] Compiled bindings (`x:DataType` / `x:Bind` / C# Markup) and
  `<Nullable>enable</Nullable>` are active across all UI projects.
- [ ] Zero `async void` outside event handlers, zero `.Result`/`.Wait()` on UI
  threads, and zero unflagged `null!`/`default!`/`!.` suppressions.
- [ ] DI composition is explicit (or compile-time `Pure.DI`), reflection
  namespace scans are absent, and `AddHttpClient<TIface, TImpl>` is not
  preceded by `AddSingleton`.
- [ ] Template parts detach in `OnApplyTemplate` / `OnDetachedFromVisualTree`;
  `ReactiveUI`, `R3`, `DynamicData`, and messenger subscriptions dispose
  deterministically; Win32 handles use `SafeHandle` / `DestroyIcon`.
- [ ] WebView DevTools (`AddBlazorWebViewDeveloperTools` / `PhotinoWindow`) are
  gated strictly behind `#if DEBUG`; JS interop validates origins, command
  allowlists, paths, and payload byte caps.
- [ ] Secrets live in DPAPI / Keychain / `libsecret` / `ISecureStorage` (zero
  hardcoded keys); `Velopack` feeds enforce HTTPS, `SHA-256`, and code signing.
- [ ] Single-instance IPC uses `PipeOptions.CurrentUserOnly` or UDS `0600` with
  bounded length-prefixed framing (no unauthenticated TCP localhost listeners).
- [ ] Concrete app types default to `internal sealed`; DTOs/messages are
  immutable (`sealed record` / `readonly record struct` / `required init`).
- [ ] Automated tests cover VM logic (`FakeTimeProvider`), headless UI behavior,
  and UIA3 smoke flows with explicit `CloseTimeout` and stable `AutomationId`.

## Where to Look Inside This Skill

- [references/](references/) -- category-prefixed deep dives (`00_`--`07_`).
- [examples/README.md](examples/README.md) -- index of original MIT `.NET 8--10`
  source skeletons:
  - `examples/avalonia_compiled_mvvm/` -- compiled AXAML bindings,
    `CommunityToolkit.Mvvm` `partial` properties, `WeakReferenceMessenger`,
    `DynamicData` `SourceCache`, synchronous DI, and `.csproj` hygiene.
  - `examples/uno_mvux_feed/` -- Skia desktop host & typed navigation,
    immutable MVUX `IState<T>` / `IFeed<T>`, `JsonSerializerContext`, and
    cancellation-safe HTTPS service.
  - `examples/maui_hybrid_bridge/` -- `#if DEBUG` DevTools gating, single
    HTTPS `AddHttpClient`, hardened `[JSInvokable]` interop with
    `ISecureStorage`, and per-window `HWND` + `SafeIconHandle` disposal.
