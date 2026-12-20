# Windows Desktop Baseline & Framework Selection (.NET 8--10)

Baseline version matrix, framework trade-offs, MVVM/reactive state selection,
licensing boundaries, and packaging overview for Windows-native `.NET 8`,
`.NET 9`, and `.NET 10` desktop applications.

## Contents

- [1. Target Framework & SDK Boundary](#1-target-framework--sdk-boundary)
- [2. Windows Desktop Framework Decision Matrix](#2-windows-desktop-framework-decision-matrix)
- [3. MVVM, Reactive & State Library Selector](#3-mvvm-reactive--state-library-selector)
- [4. Packaging & Distribution Selector](#4-packaging--distribution-selector)
- [5. C# Design Hygiene & XAML/CsWinRT Boundaries](#5-c-design-hygiene--xamlcswinrt-boundaries)
- [6. Quick Selection Checklist](#6-quick-selection-checklist)

## 1. Target Framework & SDK Boundary

| Framework / Stack | Supported TFMs (Strictly `<= .NET 10`) | Minimum Windows Target | Native AOT (`<= .NET 10`) |
| --- | --- | --- | --- |
| **WPF** | `net8.0-windows`, `net9.0-windows`, `net10.0-windows` | Windows 10/11 (supported OS list) | `[-]` **Not supported** |
| **WinUI 3 / Windows App SDK** | `net8.0-windows10.0.19041.0`, `net9.0-windows10.0.19041.0`, `net10.0-windows10.0.22621.0` | Windows 10 17763+ / Windows 11 | `[+]` SDK `1.6+` + `CsWinRT 2.1.1+` |
| **WinForms** | `net8.0-windows`, `net9.0-windows`, `net10.0-windows` | Windows 10/11 (supported OS list) | `[-]` **Not supported** |
| **Blazor Hybrid (WPF / WinForms / MAUI Win)** | `net8.0-windows`--`net10.0-windows` | Windows 10/11 + WebView2 Runtime | `[-]` JS interop caveats |
| **Jot State Persistence** | `net8.0-windows`--`net10.0-windows` | Any .NET desktop host | `[ ]` Reflection-based (non-AOT friendly) |

- Exclude all post-`.NET 10` previews and C# 15 preview features.
- Keep `WPF0001`, `WFO5001`, and `WFO5002` experimental opt-ins scoped strictly
  to the entry application project targeting `.NET 9` (verify stabilization on
  your exact `.NET 10` SDK before removing or adding suppressions).

## 2. Windows Desktop Framework Decision Matrix

| Decision Factor | WPF (`.NET 8--10`) | WinUI 3 / WASDK | WinForms (`.NET 8--10`) | Hybrid WebView (`BlazorWebView` / `Photino`) |
| --- | --- | --- | --- | --- |
| **Best Fit** | Mature Windows enterprise LOB apps needing Fluent `ThemeMode` or `WPF-UI` | Modern Windows 11-native apps needing Mica/Acrylic, `x:Bind`, and Native AOT | Rapid internal Windows tools, dense data entry, legacy WinForms modernization | Reusing existing Razor Class Libraries or web UI in a desktop shell |
| **Rendering Engine** | DirectX / MIL vector pipeline | Windows Composition / XAML Islands | GDI+ / Win32 native controls | OS WebView2 (Edge Chromium) |
| **Compiled Bindings** | Runtime `{Binding}` (fast with `OneTime` + recycling) | `{x:Bind}` compile-time generated C# | `BindingSource` / explicit event wiring | Razor compiled component templates |
| **Native AOT** | `[-]` Unsupported (`BAML`/`TypeConverter`) | `[+]` Supported (`SDK 1.6+`, `CsWinRT 2.1.1+`) | `[-]` Unsupported (COM/designer reflection) | `[-]` JS interop / reflection caveats |
| **Dark / Fluent Theme** | Native `ThemeMode="System"` (`.NET 9/10`) or `WPF-UI` | Native `{ThemeResource}`, Mica, Acrylic | Native `Application.SetColorMode` (`.NET 9/10`) | CSS variables + `prefers-color-scheme` |
| **Key Watch-Out** | Do not wrap `ListView` in `ScrollViewer`; detach `ApplicationThemeManager.Changed` | No `Microsoft.AspNetCore.Components.WebView.WinUI`; avoid UWP `Window.Current` (`WUI0xxx`) | Avoid legacy `HighDpiMode.SystemAware`; use `Control.InvokeAsync` | Gate DevTools to `#if DEBUG`; deny unused browser/file permissions |

### Decision Rule of Thumb

1. **Need Native AOT on Windows?** Choose **WinUI 3** (`Microsoft.WindowsAppSDK`
   `1.6+` + `CsWinRT 2.1.1+`). Never promise `<PublishAot>true</PublishAot>` on
   WPF or WinForms under `.NET <= 10`.
2. **Existing WPF codebase or rich enterprise grid/dialog ecosystem?** Stay on
   **WPF** with `.NET 9/10` Fluent `ThemeMode="System"` (or `WPF-UI` for
   `NavigationView`, `SnackbarService`, and `ContentDialogService`).
3. **Existing WinForms app or fast internal utility?** Modernize in place on
   **WinForms** `.NET 9/10` with `PerMonitorV2`, `SetColorMode`,
   `Control.InvokeAsync`, and `TaskDialog`.
4. **Existing Razor/web team and UI library?** Host **`BlazorWebView`** inside
   WPF, WinForms, or MAUI Desktop with strict origin and DevTools hardening.
5. **Need macOS or Linux desktop reach too?** Evaluate a cross-platform toolkit
   outside this Windows-only scope before committing.

## 3. MVVM, Reactive & State Library Selector

| Library | License | Recommended Role | Watch-Out / Constraint |
| --- | --- | --- | --- |
| `CommunityToolkit.Mvvm` | MIT | Default MVVM across WPF and WinUI 3 | Use C# 13/14 `partial` `[ObservableProperty]` (`WUI3xxx` compliant) |
| `Cysharp/R3` | MIT | High-frequency telemetry, live charts, throttled UI dispatch | Place `.Synchronize()` on concurrent producers; avoid `= null!` in custom helpers |
| `ReactiveUI` + `SourceGenerators` | MIT | Complex multi-stream VMs needing `ViewModelActivator` | Enable `[Reactive(UseRequired = true)]`; steeper learning curve |
| `DynamicData` | MIT | Virtualized collections backed by `SourceCache<TObject, TKey>` | Enforces `notnull` keys and returns `Optional<T>` from `Lookup` |
| `Prism v9` | **Dual: Community / Commercial** | Legacy teams already holding valid license terms | Free only below revenue/dev/funding caps (`<$1M` rev, `<5` devs, `<$3M` funding); commercial license required otherwise |
| `Jot` | MIT | Lightweight desktop window geometry & non-secret UI prefs | Stores plaintext JSON -- never track secrets; reflection-based (non-AOT) |

## 4. Packaging & Distribution Selector

| Distribution Mode | WPF | WinUI 3 | WinForms | Key Trade-Off |
| --- | --- | --- | --- | --- |
| **MSIX Packaged** | `[+]` | `[+]` (default) | `[+]` | Package Identity, clean uninstall, Store / App Installer updates; requires signing cert |
| **Unpackaged + `Velopack`** | `[+]` | `[+]` (`WindowsPackageType=None`) | `[+]` | Simple `.exe` + delta updates; no Package Identity APIs; **must** enforce HTTPS + `SHA-256` + Authenticode |
| **Single-File Self-Contained** | `[+]` | `[ ]` (check WASDK self-contained) | `[+]` | Zero runtime pre-install; pair with `PublishReadyToRun=true` on WPF/WinForms |
| **Native AOT (`PublishAot=true`)** | `[-]` | `[+]` (`SDK 1.6+` / `CsWinRT 2.1.1+`) | `[-]` | Smallest native startup footprint; requires full trim cleanliness |

## 5. C# Design Hygiene & XAML/CsWinRT Boundaries

1. **Visibility (`internal sealed` default)**: Mark ViewModels, services,
   repositories, DI factories, IPC clients, and state helpers `internal sealed`
   (or `internal static`). Reserve `public` strictly for:
   - XAML/BAML-instantiated `App`, `Window`, `Page`, `UserControl`, and
     `IValueConverter` classes.
   - WinUI 3 `CsWinRT` ABI-crossing `public partial` classes.
   - WinForms Designer root `Form` / `UserControl` types when external tooling
     requires `public`.
   - Exported library/SDK interfaces.
2. **Zero unflagged null-forgiving operators**: Ban `null!`, `default!`, and
   `!.`. Use `required init`, `string.Empty`, `[]`, `Try*` methods, pattern
   guards (`is { } value`), or explicit result/option unions.
3. **Immutability boundary**: Domain DTOs, list rows, IPC frames, navigation
   payloads, and dialog options MUST be immutable (`sealed record`,
   `readonly record struct`, `required init`, `IReadOnlyList<T>`). Confine
   mutability strictly to observable ViewModel properties, owned render
   buffers, and Jot-tracked UI settings classes.
4. **Zero-copy hot paths**: Use `ReadOnlySpan<T>`, `Span<T>`,
   `ReadOnlyMemory<T>`, `Utf8JsonReader`, and `ArrayPool<byte>.Shared` in frame
   blitting, IPC framing, and hashing paths.

## 6. Quick Selection Checklist

- [ ] Target TFM pinned strictly to `.NET 8`, `.NET 9`, or `.NET 10`.
- [ ] Windows-only requirement confirmed (no hidden macOS/Linux target).
- [ ] Native AOT demand matched to WinUI 3 (never promised on WPF/WinForms).
- [ ] Packaging mode (MSIX vs. unpackaged + signed `Velopack`) decided upfront.
- [ ] `Prism v9` commercial dual-license terms cleared before adding packages.
- [ ] Non-XAML/non-CsWinRT concrete types scoped to `internal sealed`.
