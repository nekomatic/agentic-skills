# Desktop UI Frameworks, MVVM/MVUX & Application Composition (.NET 8--10)

- **Domain**: `desktop-ui` (13th Stage 3 domain)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (`C# 12 / 13 / 14`) -- excludes post-.NET 10 previews and `C# 15`
- **Side**: Client / Desktop UI (WPF, WinUI 3, WinForms, Avalonia UI, Uno Platform, .NET MAUI Desktop, Blazor Hybrid, `Photino.NET`, `Terminal.Gui` v2)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-014`: INV-014/README.md, `INV-014/01`, `INV-014/02`, `INV-014/03`, `INV-014/04`
- **License Hygiene**: Zero verbatim text or snippets from proprietary `unoplatform/studio` (All Rights Reserved) or ShareAlike prose sources; `Prism v9` commercial dual-license explicitly gated.

---

## 1. Context & When to Apply

Apply this document when selecting a `.NET <= 10` desktop UI framework, state
management pattern (MVVM, MVUX, reactive), dependency-injection composition
root, window/dialog/tray service abstraction, or binding strategy. It does not
cover low-level UI dispatcher batching, virtualized charting, or GPU shaders
(companion doc 2) nor IPC/WebView hardening, packaging, and UIA3 testing
(companion doc 3).

### Desktop Framework Selection Matrix (`.NET <= 10`)

| Framework | OS Support | Rendering | State / Compiled Binding | Native AOT (`<= .NET 10`) | Core License | Best Fit |
| --- | --- | --- | --- | --- | --- | --- |
| **Avalonia UI** | Win / macOS / Linux | Skia | MVVM (`x:DataType`, `AvaloniaUseCompiledBindingsByDefault`) | `[+]` Strong | MIT *(paid Accelerate opt.)* | Cross-platform desktop apps needing pixel parity & AOT (`Ursa.Avalonia` MIT replaces archived `TreeDataGrid`) |
| **Uno Platform** | Win / macOS / Linux | Skia / Native WinUI | MVUX (`IFeed<T>`/`IState<T>`), `x:Bind`, C# Markup | `[+]` Strong (Skia heads) | Apache-2.0 *(paid Studio opt.)* | Cross-platform teams preferring WinUI XAML or immutable MVUX feeds |
| **.NET MAUI Desktop** | Win / macOS *(no Linux)* | Native (WinUI 3 / Catalyst) | MVVM (`x:DataType`) | `[ ]` Opt-in Catalyst | MIT | Mobile + Win/macOS single codebase (`CollectionView` replaces deprecated `ListView`/`TableView`) |
| **Blazor Hybrid** | Win / macOS *(no Linux)* | OS WebView (local interop) | Razor component state | `[-]` JS interop caveats | MIT | Sharing existing Razor Class Libraries across Web and desktop |
| **WPF (`.NET 8--10`)** | Windows | DirectX / MIL | MVVM + Fluent (`ThemeMode="System"`) / `wpfui` | `[-]` Not supported | MIT (`wpfui` MIT) | Mature Windows enterprise LOB apps with rich data grids |
| **WinUI 3 (Windows App SDK)** | Windows 10/11 | Windows Composition | MVVM (`x:Bind`, `WUI3xxx` partial props) | `[+]` SDK `1.6+` + `CsWinRT 2.1.1+` | MIT (`WinUIEx` MIT) | Modern native Windows 11 apps needing Mica/Acrylic and AOT |
| **WinForms (`.NET 8--10`)** | Windows | GDI+ / Win32 | `BindingSource`, `Control.InvokeAsync`, Dark Mode | `[-]` Not supported | MIT | Rapid internal Windows utilities & legacy modernization |
| **`Photino.NET`** | Win / macOS / Linux | OS WebView | HTML/JS or `Photino.Blazor` | `[ ]` Verify P/Invoke | Apache-2.0 | Tiny web-UI shell without Electron/Chromium bundling |
| **`Terminal.Gui` v2** | Win / macOS / Linux | ANSI/VT console grid | Instance `IApplication` + `ITimeProvider` | `[ ]` Improving | MIT | Keyboard-first SSH, headless, and CLI operational dashboards |

### MVVM / MVUX / Reactive Selection Matrix

| Option | License | Core Paradigm | Native AOT | Notes |
| --- | --- | --- | --- | --- |
| **`CommunityToolkit.Mvvm`** | MIT | Imperative MVVM + C# 13/14 `partial` props | `[+]` High | **Default choice** across Avalonia, WPF, WinUI 3, MAUI |
| **`Cysharp/R3` (`1.3.1`)** | MIT | Zero-alloc reactive (`BindableReactiveProperty<T>`, `TimeProvider`) | `[+]` High | Best for high-frequency telemetry, trading, plotting |
| **`ReactiveUI` + `SourceGenerators`** | MIT | Stream MVVM (`[Reactive(UseRequired=true)]`, `WhenActivated`) | `[+]` `IsAotCompatible` on `net10.0` | Complex multi-stream ViewModels with visual-tree activation |
| **`Uno MVUX`** | Apache-2.0 | Immutable `IFeed<T>` / `IState<T>` + `Message<T>` | `[+]` High | Eliminates mutable boolean loading/error soup |
| **`Prism v9`** | **Dual: Community / Commercial** | Region-based modular MVVM | `[ ]` Check container | Free *only* under `<$1M` rev, `<5` devs, `<$3M` funding; else `$299`/`$499`/dev/yr |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Select desktop framework by OS, rendering, and AOT constraints (`Ursa.Avalonia` over archived `TreeDataGrid`) | `[P4/P5]` Prevents mid-project rewrites, AOT dead-ends (WPF/WinForms), and abandoned dependencies |
| `BP-02` | `[+]` | Default to `CommunityToolkit.Mvvm` C# 13/14 `partial` `[ObservableProperty]` + `AsyncRelayCommand` | `[P1/P3/P4]` Source-gen removes backing-field drift, caches `PropertyChangedEventArgs`, passes `CancellationToken` |
| `BP-03` | `[+]` | Enforce compiled bindings (`x:DataType` / `x:Bind`) and immutable domain models separated from VMs | `[P1/P3/P4]` Build-time binding errors, zero reflection in hot lists, AOT-safe, eliminates `with` aliasing |
| `BP-04` | `[+]` | Explicit DI composition (`IHost` with `StopAsync()` shutdown, or compile-time `Pure.DI`) | `[P1/P3/P4]` Eliminates captive lifetimes, unstopped background sockets, and reflection scanning |
| `BP-05` | `[+]` | Decoupled multi-window, tray (`OnExplicitShutdown`), navigation, and overlay/dialog services | `[P1/P4]` Removes static `Hwnd`/single-window bugs, avoids allocating duplicate dialogs per click |
| `BP-06` | `[+]` | `WeakReferenceMessenger` + `internal sealed` defaults (documenting XAML/`CsWinRT` `public` boundaries) | `[P1/P2/P4]` Prevents closed-window leaks and minimizes exported assembly API surface |
| `CP-01` | `[ ]` | `Cysharp/R3` reactive MVVM for telemetry/charting streams | `[P1/P3/P4]` Zero-alloc `SwapListCore` dispatch & `TimeProvider`, but requires `.Synchronize()` on concurrent producers |
| `CP-02` | `[ ]` | `ReactiveUI` + `SourceGenerators` for multi-stream activation | `[P1/P4]` `ViewModelActivator` ties subscriptions to visual tree; higher learning curve than Toolkit MVVM |
| `CP-03` | `[ ]` | `Uno MVUX` (`IFeed<T>` / `IState<T>`) on Uno Skia Desktop | `[P1/P4]` Best immutable state ergonomics; watch legacy v1 `ISourceGenerator` overhead in older extensions |
| `CP-04` | `[ ]` | `Blazor Hybrid`, `Photino.NET`, or `Terminal.Gui` v2 lightweight hosts | `[P2/P4/P5]` Reuses web/Razor or console stacks; `Photino` requires explicit webview capability hardening |
| `AP-01` | `[-]` | Global mutable `IServiceProvider = null!` & `async void` startup | `[P1/P4]` Startup races, uncatchable crashes, untestable service locator (`Avalonia.Samples` `P02`) |
| `AP-02` | `[-]` | Reflection DI scanning (`AddTransientFromNamespace`) & unstopped `IHost` | `[P1/P3/P4]` Obscures lifetimes, breaks trimming, leaks hosted sockets (`wpfui` `P03`, `WPFGallery` `P02`) |
| `AP-03` | `[-]` | `StrongReferenceMessenger` / static theme events without cleanup | `[P1/P3]` Pins closed windows permanently in memory (`StrongReferenceMessenger` `P04`) |
| `AP-04` | `[-]` | Unchecked `Prism v9` dual-license or archived `Avalonia.Controls.TreeDataGrid` | `[P5]` Surprise commercial licensing fees or unmaintained packages |
| `AP-05` | `[-]` | Reflection bindings, `ISourceGenerator` v1, and `null!` defaults in VM APIs | `[P1/P3/P4]` Runtime binding typos, IDE stalls, hidden `NullReferenceException`s (`R3` `P08`, `WinUI-Gallery` `P08`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Choose Desktop Framework by OS, AOT & Maintenance Reality
- **Why Best Practice**: Matches rendering, OS reach, and Native AOT limits upfront (`WPF`/`WinForms` do not support Native AOT; `MAUI` has no official Linux target; `WinUI 3` requires SDK `1.6+` + `CsWinRT 2.1.1+` for AOT). Replace archived `AvaloniaUI/Avalonia.Controls.TreeDataGrid` (`914572f`) with active MIT `irihitech/Ursa.Avalonia` (`bb55b17`).
- **Why Not Alternatives**: Picking WPF when cross-platform Linux or AOT is needed triggers costly rewrites; picking Blazor Hybrid purely for native high-FPS grids introduces JS interop overhead.

### `[+] BP-02`: Default to `CommunityToolkit.Mvvm` C# 13/14 Partial Properties
- **Why Best Practice**: `[ObservableProperty]` on C# 13/14 `partial` properties (aligned with `microsoft/winappCli` `WUI3xxx` rules) eliminates field/property drift. `AsyncRelayCommand` caches static `PropertyChangedEventArgs` and passes `CancellationToken` (`CommunityToolkit/dotnet @ b135626`, `ObservablePropertyAttribute.cs` L19-L26, `AsyncRelayCommand.cs` L23-L64).
- **Why Not Alternatives**: Manual `INotifyPropertyChanged` adds boilerplate and typo bugs; `ObservableValidator` DataAnnotations reflection needs trim caution under AOT (prefer pure validation returning `ErrorOr<T>`).

```csharp
// Original minimal .NET 9/10 ViewModel: internal sealed partial, immutable domain DTO, zero null!
internal sealed record OrderSummary(Guid Id, string Customer, decimal TotalCents);

internal sealed partial class OrderDetailViewModel(
    IOrderReader orders,
    ILogger<OrderDetailViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    public partial string StatusText { get; set; } = "Ready";

    [ObservableProperty]
    public partial IReadOnlyList<OrderSummary> Items { get; set; } = [];

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken ct)
    {
        StatusText = "Loading...";
        ErrorOr<IReadOnlyList<OrderSummary>> result = await orders.ListAsync(ct);
        result.Switch(
            list => { Items = list; StatusText = $"Loaded {list.Count}"; },
            errors =>
            {
                logger.LogWarning("Order refresh failed: {Code}", errors[0].Code);
                StatusText = "Refresh failed.";
            });
    }
}
```

### `[+] BP-03`: Compiled Bindings & Immutable Domain/DTO Separation
- **Why Best Practice**: Enable `<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>` with `x:DataType` (Avalonia/MAUI) or `x:Bind` (WinUI 3/Uno) so binding typos fail at compile time with zero reflection overhead (`Avalonia.Samples @ 662a89f`, `CalendarDatePickerEx.csproj` L3-L8). Keep domain models, IPC payloads, and navigation DTOs as `sealed record` / `readonly record struct` / `ImmutableArray<T>`, confining mutability strictly to observable ViewModel properties. Parse text/JSON via `ReadOnlySpan<char>` / `Utf8JsonReader` + `JsonSerializerContext` without `.ToArray()` copies.
- **Why Not Alternatives**: Untyped reflection `{Binding Foo}` fails silently at runtime, breaks Native AOT trimming, and degrades virtualized scroll performance.

### `[+] BP-04`: Explicit Generic Host or Compile-Time `Pure.DI` Composition
- **Why Best Practice**: Register every window, ViewModel, and service explicitly (`microsoft/WPF-Samples @ 0cf3564`, `WPFGallery/App.xaml.cs` L18-L95) and always call `await _host.StopAsync(TimeSpan.FromSeconds(5))` plus `Dispose()` on exit. For Native AOT desktop apps (`Avalonia`, `WinUI 3`), prefer `DevTeam/Pure.DI` (`master @ 7fa38a3`, `samples/AvaloniaApp/Composition.cs` L8-L24) for zero-reflection compile-time graphs.
- **Why Not Alternatives**: Reflection container scanning obscures captive dependencies and defeats trimming.

```csharp
// Original composition root with explicit lifetime + graceful StopAsync shutdown
internal sealed class DesktopAppHost(IHost host) : IAsyncDisposable
{
    internal static DesktopAppHost Build(Action<IServiceCollection> configure)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(TimeProvider.System);
        configure(builder.Services);
        return new DesktopAppHost(builder.Build());
    }

    internal T Resolve<T>() where T : notnull => host.Services.GetRequiredService<T>();
    internal Task StartAsync(CancellationToken ct = default) => host.StartAsync(ct);

    public async ValueTask DisposeAsync()
    {
        await host.StopAsync(TimeSpan.FromSeconds(5));
        host.Dispose();
    }
}
```

### `[+] BP-05`: Decoupled Multi-Window, Tray, Navigation & Overlay Dialog Services
- **Why Best Practice**: Use `ShutdownMode.OnExplicitShutdown` + `TryShutdown()` for tray apps (`Avalonia.Samples @ 662a89f`, `TrayIcon/App.axaml.cs` L21-L63), resolve overlay dialog hosts per window rather than assuming one global window (`Ursa.Avalonia @ bb55b17`, `OverlayDialog.cs` L10-L25), use immutable `internal sealed record DialogOptions` with `init` defaults, and track Win32 `HWND` per `Window` instance via `WindowNative.GetWindowHandle(window)` with `SafeHandle`/`IDisposable` icon cleanup. Always detach events inside `OnApplyTemplate` (`FluentAvalonia @ e6def96`, `FAContentDialog.cs` L25-L42) and `OnClosed` (`lepoco/wpfui @ 35eae0e`, `FluentWindow.cs` L89-L125).
- **Why Not Alternatives**: Allocating duplicate windows on every tray click or storing a single `static IntPtr Hwnd` breaks multi-window apps and leaks unmanaged GDI handles.

### `[+] BP-06`: `WeakReferenceMessenger` & `internal sealed` Visibility Discipline
- **Why Best Practice**: `WeakReferenceMessenger` auto-prunes collected recipients (`CommunityToolkit/dotnet @ b135626`, `WeakReferenceMessenger.cs` L14-L34). Default app ViewModels, services, DI roots, helpers (`FileHelper`), converters, and DTOs to `internal sealed` (`internal static`); keep `public` strictly on exported library contracts (`IFeed<T>`) and documented XAML/`CsWinRT`-instantiated `Window`/`UserControl`/`Page` partial classes.
- **Why Not Alternatives**: Blanket `public` app types inflate coupling and accidentally leak internal ViewModels as public contract surface.

### `[ ] CP-01`: `Cysharp/R3` (`1.3.1`, MIT) Reactive MVVM
- **Apply Only When**: High-frequency telemetry, live plotting, or timer-heavy UIs benefiting from `ObserveOnDispatcher` (`SwapListCore` zero-alloc batching), `TimeProvider`/`FrameProvider`, `DisposableBag`, and `ObservableTracker` (`Cysharp/R3 @ a8d5fb3`, `src/R3.WPF/ObserveOnExtensions.cs` L29-L55).
- **Do NOT Apply When**: Simple CRUD forms where `CommunityToolkit.Mvvm` is cleaner.
- **Why Conditional**: Concurrent `OnNext` calls corrupt state unless serialized via `.Synchronize()`, and app code must pass `string propertyName = ""` instead of `R3`'s upstream `= null!` quirk (`BindableReactiveProperty.cs` L23, L41).

### `[ ] CP-02`: `ReactiveUI` + `ReactiveUI.SourceGenerators`
- **Apply Only When**: Complex multi-stream ViewModels needing `ViewModelActivator` visual-tree activation/disposal inside virtualized views (`reactiveui/ReactiveUI @ ca374aa`, `ViewModelActivator.cs` L15-L45) and `[Reactive(UseRequired = true)]` (`ReactiveUI.SourceGenerators @ b9753f2`).
- **Do NOT Apply When**: Teams unfamiliar with Rx pipelines or small single-screen utilities.
- **Why Conditional**: Higher conceptual overhead; verify `IsAotCompatible=true` on `net10.0` heads and exclude post-.NET 10 targets.

### `[ ] CP-03`: `Uno Platform MVUX` (`IFeed<T>` / `IState<T>`)
- **Apply Only When**: Building Uno Platform apps wanting immutable `Message<T>` snapshots with built-in Data/Progress/Error/Pagination axes (`unoplatform/uno.extensions @ c57c5c6`, `IFeed.cs`, `IState.T.cs`, `Message.cs`).
- **Do NOT Apply When**: Targeting WPF/WinForms or teams standardized strictly on imperative two-way MVVM.
- **Why Conditional**: Strongest immutable desktop state model, though legacy `FeedsGenerator` implements Roslyn `ISourceGenerator` v1 (watch IDE perf on huge solutions).

### `[ ] CP-04`: Lightweight Alternative Hosts (`Blazor Hybrid`, `Photino.NET`, `Terminal.Gui` v2)
- **Apply Only When**: Reusing Razor UI (`Blazor Hybrid` with `#if DEBUG` `AddBlazorWebViewDeveloperTools()`), shipping tiny cross-platform web shells (`Photino.NET` **with dangerous defaults explicitly disabled!**), or SSH/CLI dashboards (`Terminal.Gui` v2 instance `Application.Create(ITimeProvider?)`, `gui-cs/Terminal.Gui @ 7fae960`).
- **Do NOT Apply When**: Unhardened `Photino.NET` hosts rendering untrusted URLs (`PhotinoWindow.NET.cs` L23-L48 enables `DevTools`, `FileSystemAccess`, `GrantBrowserPermissions`, `JavascriptClipboardAccess`, and `MediaStream` by default!), or when MAUI `AddSingleton` + `AddHttpClient` conflict in DI (`SampleBlazorHybridApp/MauiProgram.cs` L26-L29).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Static Mutable `IServiceProvider = null!` & `async void` Startup
- **What It Looks Like**: `public static IServiceProvider Services { get; set; } = null!;` plus `public static async void RegisterAppServices(...)` inside `Initialize()` (`AvaloniaUI/Avalonia.Samples @ 662a89f`, `AdvancedToDoList/App.axaml.cs` L58, L83-L114).
- **Why Bad**: Creates global mutable service-locator coupling, races UI startup against async settings loads, and crashes the process on unawaited exceptions.
- **Replace With**: Synchronous `DesktopAppHost.Build(...)` in `OnFrameworkInitializationCompleted()` + constructor DI + cancellable `Task` loading with explicit error UI state.

### `[-] AP-02`: Reflection Namespace Scanning & Unstopped `IHost`
- **What It Looks Like**: `services.AddTransientFromNamespace("MyApp.Views", ...)` and synchronous `_host.Start()` without `StopAsync()` (`lepoco/wpfui @ 35eae0e`, `App.xaml.cs` L58-L62; `microsoft/WPF-Samples @ 0cf3564`, `WPFGallery/App.xaml.cs` L150-L161).
- **Why Bad**: Hides lifetime bugs, blocks Native AOT trimming, and leaks hosted background sockets/timers on app exit.
- **Replace With**: Explicit registrations or `Pure.DI`, plus `await _host.StopAsync(...)` and `Dispose()` inside `OnExit`.

### `[-] AP-03`: Uncleaned `StrongReferenceMessenger` & Static Theme Events
- **What It Looks Like**: Registering on `StrongReferenceMessenger.Default` or `ApplicationThemeManager.Changed += ...` inside transient windows/ViewModels without `UnregisterAll(this)` / `-=` on close (`CommunityToolkit/dotnet @ b135626`, `StrongReferenceMessenger.cs` L15-L22).
- **Why Bad**: Pins closed windows and entire visual trees in memory permanently (classic desktop leak).
- **Replace With**: `WeakReferenceMessenger.Default` or deterministic `UnregisterAll` / `-=` in `OnClosed`, `OnApplyTemplate`, and `ViewModelActivator`.

### `[-] AP-04`: Unchecked `Prism v9` Licensing or Archived `TreeDataGrid`
- **What It Looks Like**: Adding `Prism v9` without legal/threshold verification (`<$1M` rev, `<5` devs, `<$3M` funding else `$299`/`$499`/dev/yr) or depending on archived `AvaloniaUI/Avalonia.Controls.TreeDataGrid` (`914572f`).
- **Why Bad**: Creates unplanned commercial licensing exposure or unpatched maintenance debt.
- **Replace With**: MIT `CommunityToolkit.Mvvm` / Apache-2.0 `Uno MVUX` and active MIT `irihitech/Ursa.Avalonia`.

### `[-] AP-05`: Reflection Bindings, `ISourceGenerator` v1 & `null!` API Defaults
- **What It Looks Like**: Omitting `x:DataType`/`x:Bind`, shipping Roslyn `ISourceGenerator` v1 instead of `IIncrementalGenerator` (or combining raw `CompilationProvider` needlessly as in `microsoft/WinUI-Gallery @ 4b8855b`, `NavigationPageMapperGenerator.cs` L30-L33, L62 `root!.Groups`), or declaring `= null!` defaults (`Cysharp/R3 @ a8d5fb3`, `BindableReactiveProperty.cs` L23).
- **Why Bad**: Causes silent runtime binding bugs, IDE stalls, cache-busting rebuilds, and hidden null dereferences.
- **Replace With**: Compiled bindings, `IIncrementalGenerator` extracting pure value-equatable records without `root!`, and `string propertyName = ""` / `Option<T>` / `ErrorOr<T>`.

---

## 5. Production Hardening & Review Checklist

- `[ ]` Target frameworks pinned strictly to `net8.0`, `net9.0`, or `net10.0` (zero post-.NET 10 drift).
- `[ ]` Compiled bindings enabled (`x:DataType` / `AvaloniaUseCompiledBindingsByDefault=true` / `x:Bind`).
- `[ ]` Domain models, IPC payloads, and `DialogOptions` are immutable `sealed record` / `readonly record struct` / `ImmutableArray<T>`.
- `[ ]` Zero unflagged `null!`, `default!`, or `!.` in app ViewModels, services, or generators.
- `[ ]` ViewModels, DI roots, helpers, and DTOs default to `internal sealed` (`public` only on documented XAML/`CsWinRT`/contract boundaries).
- `[ ]` Composition root uses explicit DI (or `Pure.DI` for AOT) and awaits `StopAsync()` + `Dispose()` on shutdown.
- `[ ]` Every static event, template part, and `StrongReferenceMessenger` subscription unsubscribes symmetrically (or uses `WeakReferenceMessenger` / `ViewModelActivator`).
- `[ ]` `Photino.NET` disables `DevTools`, `FileSystemAccess`, `GrantBrowserPermissions`, `JavascriptClipboardAccess`, and `MediaAutoplay` in production; `Blazor Hybrid` gates DevTools behind `#if DEBUG`.
- `[ ]` Third-party licenses verified (no unchecked `Prism v9` commercial use; zero copy from proprietary `unoplatform/studio`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md)
- `INV-014` (`README.md`)
- `INV-014/01` (`01-cross-platform-desktop-frameworks.md`)
- `INV-014/02` (`02-windows-native-desktop-frameworks.md`)
- `INV-014/03` (`03-desktop-patterns-mvvm-reactive-and-libraries.md`)
- `INV-014/04` (`04-existing-desktop-skills-and-gap-blueprint.md`)
