# Cross-Platform .NET Desktop Baseline Matrix (.NET 8--10)

## Contents

- [1. Target Framework and Language Boundary](#1-target-framework-and-language-boundary)
- [2. Cross-Platform Host Comparison Matrix](#2-cross-platform-host-comparison-matrix)
- [3. Rendering Engine and Hardware Acceleration Notes](#3-rendering-engine-and-hardware-acceleration-notes)
- [4. MVVM, Reactive State, and Control Licensing Matrix](#4-mvvm-reactive-state-and-control-licensing-matrix)
- [5. Package Pinning and Native AOT Readiness Policy](#5-package-pinning-and-native-aot-readiness-policy)
- [6. Baseline C# Design Hygiene Rules](#6-baseline-c-design-hygiene-rules)
- [7. Framework Selection Quick Guide](#7-framework-selection-quick-guide)

## 1. Target Framework and Language Boundary

Standardize every cross-platform desktop solution on **`.NET 8`, `.NET 9`, or
`.NET 10`** (`C# 12--14`):

- **Allowed TFMs**: `net8.0`, `net9.0`, `net10.0`, `net8.0-desktop`,
  `net9.0-desktop`, `net10.0-desktop`, `net10.0-windows10.0.19041.0`,
  `net10.0-maccatalyst` (and matching `net8.0`/`net9.0` variants).
- **Excluded targets**: Reject post-`.NET 10` preview TFMs and post-`C# 14`
  previews until General Availability (GA). Some upstream sample repositories
  advance `main` branches to preview targets; pin strictly to `<= net10.0`.
- **Notable version gates**:
  - `.NET 8+`: Core cross-platform support, `TimeProvider`, `FrozenDictionary`,
    `LibraryImport`, `JsonSerializerContext`, `PipeOptions.CurrentUserOnly`.
  - `.NET 9+`: `C# 13` `partial` properties (ideal for `[ObservableProperty]`),
    `System.Threading.Lock`, improved Native AOT trimming diagnostics.
  - `.NET 10+`: `C# 14`, MAUI `CollectionView` replacing deprecated
    `ListView`/`TableView`, `ReactiveUI` `IsAotCompatible` package alignment,
    and `Ursa.Avalonia` `net8.0;net10.0` multi-targeting.

## 2. Cross-Platform Host Comparison Matrix

| Framework | TFMs (`.NET 8--10`) | OS Support | Rendering Engine | Native AOT / Trimming | License | Primary Strength |
| --- | --- | --- | --- | --- | --- | --- |
| **Avalonia UI** | `net8.0`--`net10.0` | Windows, macOS, Linux | Skia (OpenGL/Vulkan/Direct3D/Metal/software) | `[+]` Strong (compiled bindings + `Pure.DI` + `JsonSerializerContext`) | MIT (core); commercial tiers for Accelerate add-ons | Pixel-consistent XAML desktop apps with headless CI testing |
| **Uno Platform (Skia Desktop)** | `net8.0-desktop`--`net10.0-desktop` | Windows, macOS, Linux | Skia (plus WinUI XAML API surface) | `[+]` Strong (`x:Bind`, C# Markup, `JsonSerializerContext`) | Apache-2.0 (core + `uno.extensions`); proprietary Studio tooling | WinUI-compatible API surface, MVUX immutable feeds, mobile/web sharing |
| **.NET MAUI & Blazor Hybrid** | `net8.0`--`net10.0-windows*`, `-maccatalyst` | Windows (WinUI 3), macOS (Mac Catalyst); **no Linux** | Native OS controls + OS WebView (`WebView2` / `WKWebView`) | `[ ]` Opt-in on Mac Catalyst; verify `BlazorWebView` trimming | MIT | Sharing Razor Class Libraries with native Windows/macOS/mobile shells |
| **Photino.NET** | `net8.0`--`net10.0` | Windows, macOS, Linux | OS native WebView (`WebView2`, `WebKitGTK`, `WKWebView`) | `[+]` Small footprint; lock down WebView defaults | Apache-2.0 | Minimal-overhead local web UI shell without bundled Chromium |
| **Terminal.Gui v2** | `net8.0`--`net10.0` | Windows, macOS, Linux | Character-cell console / VT / ANSI drivers | `[+]` Strong; zero GPU requirement | MIT | SSH-friendly ops consoles, TUIs, and deterministic headless testing |

## 3. Rendering Engine and Hardware Acceleration Notes

- **Skia-backed hosts (Avalonia, Uno Skia Desktop)**: Deliver consistent visual
  fidelity across Windows, macOS, and Linux, support custom `SKSurface` drawing,
  and avoid native control styling drift. Always test high-DPI mixed-monitor
  scaling and GPU driver fallbacks (software rendering) on Linux VMs and CI.
- **Native WebView hosts (MAUI Blazor Hybrid, Photino.NET)**: Rely on the
  installed OS WebView runtime (`WebView2` Evergreen on Windows, `WKWebView` on
  macOS, `WebKitGTK` on Linux). Keep privileged hosts restricted to bundled
  local assets and enforce strict message validation at the JS-to-.NET boundary.
- **Specialized GPU/2D surfaces**: Pair `ScottPlot` 5 (`FastSignalSourceDouble`
  with `MinMaxCache`) for high-point-count plotting, `SkiaSharp` for zero-copy
  2D framebuffers, and `ComputeSharp` (Windows Direct2D/D3D) for swap-chain GPU
  compute shaders with explicit `ConditionalWeakTable` teardown.
- **Windows DPI manifest hygiene**: For Windows-hosted desktop shells, declare
  `PerMonitorV2` DPI awareness rather than legacy `SystemAware` or
  `SetProcessDPIAware()`, which blur text on mixed-DPI multi-monitor setups.

## 4. MVVM, Reactive State, and Control Licensing Matrix

| Library / Control | Category | License | Status & Notes |
| --- | --- | --- | --- |
| **`CommunityToolkit.Mvvm`** | Classic MVVM | MIT | `[+]` Default greenfield choice; source-gen `partial` properties & commands |
| **`ReactiveUI` + `SourceGenerators`** | Reactive MVVM | MIT | `[+]` Best for multi-stream interdependent forms; `IsAotCompatible` on `net10.0` |
| **`Cysharp/R3`** | Push Reactive | MIT | `[+]` Zero-alloc `SwapListCore` dispatcher batching; BCL `TimeProvider` |
| **`DynamicData`** | Reactive Collections | MIT | `[+]` Batched `SourceCache`/`SourceList` diffs for virtualized grids/lists |
| **`Uno.Extensions.Reactive` (MVUX)** | Unidirectional Reactive | Apache-2.0 | `[+]` Immutable `IFeed<T>`/`IState<T>`/`Message<T>` snapshots |
| **`Prism v9`** | Modular MVVM | **Dual (Commercial above thresholds)** | `[ ]` Requires legal check; commercial tiers apply above free community limits |
| **`FluentAvaloniaUI`** | Avalonia Fluent Controls | MIT | `[+]` Active WinUI-style controls & dialogs for Avalonia |
| **`Irihi.Ursa` (`Ursa.Avalonia`)** | Avalonia Enterprise Controls | MIT | `[+]` Active `net8.0;net10.0` overlays, dialogs, forms |
| **`Avalonia.Controls.TreeDataGrid` (legacy)** | Avalonia Grid | MIT (**Archived**) | `[-]` No ongoing upstream fixes; active successor is in commercial Accelerate |
| **`CommunityToolkit.WinUI.*`** | WinUI / Uno Controls | MIT | `[+]` Reusable `SettingsCard`, behaviors, and helpers across Uno Skia |
| **`ICSharpCode.AvalonEdit`** | Code / Disassembly Editor | MIT | `[+]` Custom `AbstractMargin`, `IBackgroundRenderer`, `.xshd` highlighting |
| **`Dirkster.AvalonDock` v5** | Docking IDE Shell | MS-PL / MIT ecosystem | `[+]` Deterministic `<LayoutRoot>` splits & `XmlLayoutSerializer` (verify pkg license) |
| **`Velopack`** | Installer & Auto-Updater | MIT | `[+]` Delta updates; enforce HTTPS + `SHA-256` + signing (avoid `SHA-1` fallback) |
| **`FlaUI.UIA3`** | Windows UI Automation | MIT | `[+]` Real-OS smoke testing with explicit `CloseTimeout` |

> **Zero proprietary copying**: Never copy code or templates from proprietary
> tooling (such as commercial Uno Studio assets or commercial Avalonia
> Accelerate packages) into MIT/Apache-2.0 projects. Verify package licenses
> inside lock files or SBOM checks prior to shipping.

## 5. Package Pinning and Native AOT Readiness Policy

- **Central Package Management (`Directory.Packages.props`)**: Pin exact minor
  lines compatible with the host TFM (`net8.0`, `net9.0`, or `net10.0`).
- **AOT smoke gate in CI**: Enable `<PublishAot>true</PublishAot>` (or
  `<PublishTrimmed>true</PublishTrimmed>` for hosts without full AOT) in a
  dedicated CI publish job early, with `<WarningsAsErrors>` covering `IL2026`
  and `IL3050`.
- **Replace reflection hotspots**:
  - Reflection DI namespace scans -> explicit `ServiceCollection` registrations
    or compile-time **`Pure.DI`**.
  - Reflection `JsonSerializer.Serialize(obj)` -> source-generated
    **`JsonSerializerContext`**.
  - Runtime binding paths -> compiled **`x:DataType`**, **`x:Bind`**, or fluent
    **C# Markup**.
  - Reflection DataAnnotations validation in AOT -> explicit pure validators
    returning immutable error arrays.
- **Keep DevTools out of Release**: Conditionally exclude diagnostics packages
  (e.g., `AvaloniaUI.DiagnosticsSupport`) outside `Debug` and wrap WebView
  DevTools calls strictly in `#if DEBUG`.

## 6. Baseline C# Design Hygiene Rules

Apply these conventions consistently across every framework in this skill:

1. **Visibility**: Default concrete application classes (`*ViewModel`,
   `*Service`, `*Helper`, `*Repository`, `*Client`, `*Handler`, `*Cache`) to
   `internal sealed`. Mark `public` only when XAML activation (`Application`,
   `Window`, `UserControl`, `Page`), `CsWinRT` projection, test runner entry
   attributes, or an exported library API explicitly requires it.
2. **Immutability**: Model domain rows, snapshots, dialog specs, route
   payloads, config records, and messenger contracts as `sealed record`,
   `readonly record struct`, or classes with `required init` properties and
   `IReadOnlyList<T>` / `ImmutableArray<T>`. Reserve mutable `{ get; set; }`
   strictly for observable ViewModel boundary properties.
3. **Null safety**: Enable `<Nullable>enable</Nullable>` solution-wide. Prohibit
   unflagged `null!`, `default!`, and `!.` operators. Use explicit defaults
   (`string.Empty`, `[]`), `Optional<T>`, typed outcome unions, or
   `required` members (`[Reactive(UseRequired = true)]` in ReactiveUI).
4. **Async & cancellation**: Return `Task` / `ValueTask` (never `async void`
   outside OS event handlers). Forward non-nullable `CancellationToken` through
   every I/O, feed, command, and IPC call. Never block UI threads with `.Result`
   or `.Wait()`.
5. **Memory & zero-copy**: Prefer `ReadOnlySpan<T>`, `Memory<T>`, and bounded
   `ArrayPool<T>.Shared` rentals (returned in `finally`) over per-frame array
   allocations or `.ToArray()` copies.

## 7. Framework Selection Quick Guide

| Requirement | Recommended Stack |
| --- | --- |
| Cross-platform (Win/macOS/Linux) rich native-feeling XAML + AOT | **Avalonia UI** + `CommunityToolkit.Mvvm` + `Pure.DI` + `Ursa.Avalonia` / `FluentAvalonia` |
| WinUI-familiar team targeting Win/macOS/Linux + mobile/web | **Uno Platform Skia Desktop** + **MVUX** + `Uno.Extensions` Navigation |
| Existing Blazor / Razor Class Library targeting Win/macOS (+ mobile) | **.NET MAUI Blazor Hybrid** (`BlazorWebView`, `#if DEBUG` DevTools, `ISecureStorage`) |
| Tiny local web-tech shell across Win/macOS/Linux | **Photino.NET** (locked-down defaults, allowlisted JS bridge) |
| Ops/admin TUI over SSH or low-resource environments | **Terminal.Gui v2** (`IApplication`, `InvokeAsync`, `ITimeProvider`) |
| Live high-rate telemetry dashboard | **Avalonia / Uno** + **R3** (`SwapListCore`) + **DynamicData** (`SourceCache`) + **ScottPlot 5** |
| IDE-style multi-pane code/debugger tool (Windows-heavy) | **AvalonEdit** (`AbstractMargin`) + **AvalonDock v5** MVVM + **CommunityToolkit.Mvvm** |
