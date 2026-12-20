# Windows Desktop Architecture, Delivery Pipeline & Style Rules

Consolidated Socratic intake tree, 1-page ADR template, 6-phase gated delivery
and modernization pipeline, normative C# desktop hygiene rules, zero-copy
rendering patterns, and positive replacement table for `.NET 8--10` Windows
desktop apps.

## Contents

- [1. Pre-Coding Socratic Question Tree](#1-pre-coding-socratic-question-tree)
- [2. 1-Page ADR Template (EARS + RFC 2119)](#2-1-page-adr-template-ears--rfc-2119)
- [3. Six-Phase Delivery & Modernization Pipeline](#3-six-phase-delivery--modernization-pipeline)
- [4. Normative C# Desktop Hygiene Rules (RFC 2119)](#4-normative-c-desktop-hygiene-rules-rfc-2119)
- [5. Zero-Copy Rendering, Pooling & Weak GPU Registry](#5-zero-copy-rendering-pooling--weak-gpu-registry)
- [6. Positive Replacement Table](#6-positive-replacement-table)

## 1. Pre-Coding Socratic Question Tree

Answer Questions 1--8 before scaffolding a Windows desktop project or migrating
an existing shell:

1. **OS & Reach**: Is this strictly Windows 10/11 (WPF, WinUI 3, WinForms, or
   hybrid WebView), or is macOS/Linux desktop reach planned?
2. **Native AOT & Trimming**: Is `<PublishAot>true</PublishAot>` required? (If
   yes, select WinUI 3 `SDK 1.6+` + `CsWinRT 2.1.1+`; WPF and WinForms do not
   support Native AOT in `.NET <= 10`.)
3. **MVVM, Reactive & Licensing**: `CommunityToolkit.Mvvm` (`partial`
   properties), `Cysharp/R3`, `ReactiveUI`, or legacy `Prism v9` (have the
   dual-license revenue/headcount/funding caps or commercial license been
   verified)?
4. **Threading & High-Density Lists**: Which lists exceed 100 rows (requiring
   virtualization recycling or `ItemsRepeater` + `x:Phase`), and which streams
   exceed 10 Hz (requiring bounded `Channel<T>` or `R3` throttling)?
5. **State Persistence**: Are you persisting only non-secret UI layout/prefs
   (Jot on WPF/WinForms, `JsonSerializerContext` on WinUI 3 AOT), and where do
   secrets live (`PasswordVault` / DPAPI)?
6. **Zero-Copy Graphics & GPU**: Do charts, video, bitmaps, or WinUI shaders
   need `ArrayPool<byte>.Shared`, `Span<byte>` locked buffers, `ScottPlot`
   `MinMaxCache`, or `ComputeSharp` `ConditionalWeakTable` cleanup?
7. **WebView, IPC & Packaging**: MSIX or unpackaged + `Velopack` (mandatory
   HTTPS + `SHA-256` + Authenticode, zero `SHA-1` fallback)? Named Pipe IPC
   with `PipeOptions.CurrentUserOnly`? DevTools gated inside `#if DEBUG`?
8. **Testing Pyramid**: How will you pair `TUnit` / `xUnit v3` +
   `FakeTimeProvider` unit tests with bounded `FlaUI` UIA3 smoke tests?

### Mandatory Red-Flag Rejections

- `[-]` `<PublishAot>true</PublishAot>` planned on WPF or WinForms (`.NET <= 10`).
- `[-]` `async void` outside genuine UI event handlers, or `.Result`/`.Wait` on UI thread.
- `[-]` Unapproved `Prism v9` commercial usage.
- `[-]` `Velopack` feed missing `SHA-256` checksums or unsigned update binaries.
- `[-]` Static `Hwnd` retention, missing `DestroyIcon`, or unsubscribed static events.
- `[-]` `AddTransientFromNamespace` reflection DI or `CompilationProvider` cache-busting generators.

## 2. 1-Page ADR Template (EARS + RFC 2119)

```markdown
# ADR-NNN: Windows Desktop Architecture & Hardening

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: `net8.0-windows` | `net9.0-windows` | `net10.0-windows`
- **Packaging**: MSIX | Unpackaged (`WindowsPackageType=None`) + `Velopack` SHA-256

## Context & Drivers
- Windows OS floor and DPI requirements: `<fill>`
- Native AOT requirement (Yes / No): `<fill>`
- Rendering workload (CRUD / 10k+ live grid / plots / GPU shaders / WebView): `<fill>`
- Licensing constraints (`Prism v9` approved?): `<fill>`

## Decision & Trade-Offs
- **Chosen Framework**: `<WPF | WinUI 3 | WinForms | Blazor Hybrid>`
- **Chosen State / MVVM**: `<CommunityToolkit.Mvvm | R3 | ReactiveUI>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)
- **REQ-01 (Ubiquitous)**: Non-XAML/non-CsWinRT services, ViewModels, DI roots, and helpers MUST be `internal sealed`.
- **REQ-02 (Ubiquitous)**: Domain DTOs and IPC payloads MUST be immutable `sealed record` / `readonly record struct` types with zero unflagged `null!`, `default!`, or `!.`.
- **REQ-03 (Event-Driven)**: WHEN background producers push >10 Hz updates, the app MUST batch via bounded `Channel<T>`, `R3`, or `DynamicData` and marshal asynchronously.
- **REQ-04 (Unwanted Behavior)**: IF an update feed omits `SHA-256` digests or valid Authenticode signatures, THEN the updater MUST abort (zero `SHA-1` fallback).
- **REQ-05 (Where)**: WHERE WebView2 or `BlazorWebView` hosts web UI, DevTools and unused permissions MUST default off outside `#if DEBUG`.
- **REQ-06 (Ubiquitous)**: Interactive controls MUST expose `AutomationId` / `AccessibleName` and meet `PerMonitorV2` DPI and WCAG `4.5:1` `HighContrast`.
```

## 3. Six-Phase Delivery & Modernization Pipeline

```text
1. Discover/Frame -> 2. Architecture & Licensing Gate -> 3. MVVM/UI Build
  -> 4. Hardening/AOT/Security -> 5. Hygiene + UIA Verify Gate -> 6. Signed Release
```

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Discover/Frame | Record Windows floor, TFM (`8`/`9`/`10`), AOT need, list density, WebView/IPC/state surfaces, existing packages. | Scope card complete. |
| 2. Architecture & Licensing Gate | Pick framework (WPF/WinForms cannot AOT), MVVM library, packaging mode, and verify `Prism v9` terms. | **GATE-1** signed off before scaffolding. |
| 3. MVVM/UI Build | Wire explicit `IHost` (`StopAsync`) or `Pure.DI`, `{x:Bind}` / `OneTime` recycling, `partial` `[ObservableProperty]`, async UI marshaling, bounded `Channel<T>`, and `WeakReferenceMessenger`. | Clean build; zero `async void` startup or reflection DI. |
| 4. Hardening/AOT/Security | Enable AOT on WinUI 3 only, harden WebView/secrets (`PasswordVault`/DPAPI), `CurrentUserOnly` Named Pipes, `PerMonitorV2` DPI, `HighContrast` `1.0`, `AutomationId`. | **GATE-2** cleared before exposing IPC/WebView/AOT. |
| 5. Hygiene + UIA Verify Gate | Zero `null!`/`default!`/`!.`, immutable DTOs, zero-copy buffers, `internal sealed` defaults; run `TUnit` + `FakeTimeProvider` + `FlaUI` UIA3 smoke tests. | All tests green; zero suppressions/shortcuts. |
| 6. Signed Release | Package MSIX or unpackaged + `Velopack` (HTTPS + `SHA-256` + Authenticode); verify `SafeHandle`/`DestroyIcon`/`StopAsync`; pin rollback artifact. | **GATE-3** approved before signing/publishing. |

- **Retry cap**: Stop and escalate after **3** failed fix cycles in Phase 4
  (AOT/trim/WebView) or Phase 5 (UIA3/DPI). Never add `null!`, `[Skip]`,
  `#pragma warning disable`, empty `catch {}`, or `SHA-1` fallbacks to force a
  green run.
- **Rollback**: Keep the previous signed MSIX or `Velopack` release pinned on
  the feed for immediate downgrade.

## 4. Normative C# Desktop Hygiene Rules (RFC 2119)

1. Views **MUST** use compiled bindings (`{x:Bind}` on WinUI 3) or `Mode=OneTime`
   on immutable cells in virtualized WPF lists.
2. ViewModels **SHOULD** use `CommunityToolkit.Mvvm` C# 13/14 `partial`
   `[ObservableProperty]` (`WUI3xxx` compliant) and `AsyncRelayCommand` with
   `CancellationToken`.
3. Background threads **MUST** marshal asynchronously via
   `JoinableTaskFactory.SwitchToMainThreadAsync`, `Dispatcher.InvokeAsync`,
   `DispatcherQueue.TryEnqueue` (checking `bool`), or `Control.InvokeAsync`.
4. Production code **MUST NOT** use `async void` outside event handlers or
   block the UI thread with `.Result` / `.Wait`.
5. Bursty producer streams **MUST** coalesce via bounded `Channel<T>`, `R3`
   `ThrottleLast`, or `DynamicData` `BatchIf`.
6. Transient windows and VMs **MUST** use `WeakReferenceMessenger` (or pair
   every `StrongReferenceMessenger`, static event, and template hook with
   deterministic `UnregisterAll` / `-=` inside `OnClosed` / `OnApplyTemplate` /
   `Dispose`).
7. Non-XAML/non-CsWinRT concrete types **MUST** default to `internal sealed`
   (`internal static` / `file`).
8. Domain DTOs, rows, IPC messages, and dialog options **MUST** stay immutable
   (`sealed record`, `readonly record struct`, `required init`,
   `IReadOnlyList<T>`), confining mutability strictly to observable VMs, owned
   render buffers, and Jot-tracked preference classes.
9. Code **MUST** avoid `null!`, `default!`, and `!.` suppressions.
10. Local secrets **MUST** use `PasswordVault` / DPAPI; single-instance IPC
    **MUST** use `PipeOptions.CurrentUserOnly` Named Pipes.

## 5. Zero-Copy Rendering, Pooling & Weak GPU Registry

For custom pixel frames, real-time plots, and WinUI GPU shaders, avoid LOH
allocations (`new byte[width * height * 4]`) and `.ToArray()` copies per tick:

```csharp
using System.Buffers;
using System.Runtime.CompilerServices;

internal static class FrameBufferBlitter
{
    internal static void ProcessAndCopy(
        ReadOnlySpan<byte> sourceBgra,
        Span<byte> targetBgra,
        int width,
        int height)
    {
        int expectedBytes = checked(width * height * 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceBgra.Length, expectedBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetBgra.Length, expectedBytes);

        byte[] rented = ArrayPool<byte>.Shared.Rent(expectedBytes);
        try
        {
            Span<byte> scratch = rented.AsSpan(0, expectedBytes);
            sourceBgra[..expectedBytes].CopyTo(scratch);
            scratch.CopyTo(targetBgra);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, clearArray: false);
        }
    }
}

internal sealed class ShaderPanelRegistry<TPanel> where TPanel : class
{
    private readonly ConditionalWeakTable<TPanel, object> _livePanels = [];

    internal void Track(TPanel panel) => _livePanels.AddOrUpdate(panel, new object());

    internal void ForEachLive(Action<TPanel> detach)
    {
        foreach (var pair in _livePanels)
            detach(pair.Key);
    }
}
```

- **Time-series plotting**: Wrap large series in `ScottPlot` 5
  `FastSignalSourceDouble` (`MinMaxCache`) for O(width pixels) rendering and
  throttle refreshes to 15--60 Hz.
- **WinUI GPU shaders (`ComputeSharp`)**: Track `AnimatedComputeShaderPanel`
  instances via `ConditionalWeakTable` and clear `ShaderRunner` on shutdown to
  release DXGI/Direct2D swap chains cleanly.
- **Regex parsing**: Use `[GeneratedRegex(..., RegexOptions.NonBacktracking)]`
  over `ReadOnlySpan<char>` instead of allocating `new Regex(...)` per tick.
- **Pool clearing**: Pass `clearArray: true` to `ArrayPool<byte>.Shared.Return`
  whenever buffers held sensitive data.

## 6. Positive Replacement Table

| Use This (Preferred) | Instead Of (Risky / Deprecated) |
| --- | --- |
| `{x:Bind}` / `Mode=OneTime` virtualized bindings | Reflection `{Binding}` on hot rows |
| `[ObservableProperty] public partial string Status { get; set; }` | Legacy field syntax (`WUI3xxx`) or `= null!` |
| `JoinableTaskFactory` / `DispatcherQueue.TryEnqueue` / `Control.InvokeAsync` | `.Result` / `.Wait` / `async void` helpers |
| Bounded `Channel<T>` / `R3` `ThrottleLast` | Per-packet `BeginInvoke` flood |
| `WeakReferenceMessenger` + `OnClosed` detach | `StrongReferenceMessenger` / leaked static `+=` |
| Explicit DI or `Pure.DI` + `IHost.StopAsync` | `AddTransientFromNamespace` / unstopped host |
| `PipeOptions.CurrentUserOnly` Named Pipe | Unauthenticated `127.0.0.1` TCP listener |
| `PerMonitorV2` DPI + `HighContrast` opacity `1.0` | `HighDpiMode.SystemAware` |
| `Velopack` HTTPS + `SHA-256` (`FixedTimeEquals`) + Authenticode | Missing `SHA-256` (`SHA-1` fallback) / unsigned feed |
| `OperatingSystem.IsWindowsVersionAtLeast(...)` | `Version.Parse(OSDescription.Split(' ')[1])` |
