# Modern WPF: Fluent Theme, WPF-UI, Generic Host & Threading

Modern WPF guidance for `net8.0-windows`, `net9.0-windows`, and
`net10.0-windows` covering `.NET 9/10` native Fluent theming, `WPF-UI`
`FluentWindow` leak safety, explicit Generic Host DI with graceful `StopAsync`
shutdown, deadlock-free `Dispatcher` / `JoinableTaskFactory` marshaling, and
bounded producer-to-UI batching.

## Contents

- [1. Native .NET 9/10 Fluent Theme (`ThemeMode`)](#1-native-net-910-fluent-theme-thememode)
- [2. WPF-UI `FluentWindow` & Static Theme Event Detach](#2-wpf-ui-fluentwindow--static-theme-event-detach)
- [3. Generic Host DI & Graceful `StopAsync` Shutdown](#3-generic-host-di--graceful-stopasync-shutdown)
- [4. `Dispatcher.InvokeAsync` & `JoinableTaskFactory`](#4-dispatcherinvokeasync--joinabletaskfactory)
- [5. Bounded `Channel<T>` & `R3` UI Batching](#5-bounded-channelt--r3-ui-batching)
- [6. WPF Threading & Host Checklist](#6-wpf-threading--host-checklist)

## 1. Native .NET 9/10 Fluent Theme (`ThemeMode`)

`.NET 9` introduced native Windows 11 Fluent theming (`PresentationFramework.Fluent`
via `ThemeMode="System"`) and `.NET 10` refined control styling.

```xml
<!-- App.xaml: follow Windows light/dark theme automatically -->
<Application x:Class="OrdersWpf.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             ThemeMode="System">
  <Application.Resources>
  </Application.Resources>
</Application>
```

- On early `.NET 9` SDKs, `ThemeMode` emits experimental warning `WPF0001`.
  Suppress **narrowly** on the single WPF entry project only -- never globally
  across libraries or alongside unrelated diagnostic IDs:

```xml
<PropertyGroup Condition="'$(TargetFramework)' == 'net9.0-windows'">
  <NoWarn>$(NoWarn);WPF0001</NoWarn>
</PropertyGroup>
```

- Avoid hardcoding `#FFFFFF` or `#000000` in XAML styles and control templates;
  use dynamic theme resource brushes so Light, Dark, and High Contrast adapt
  automatically.

## 2. WPF-UI `FluentWindow` & Static Theme Event Detach

For `.NET 8--10` apps needing `NavigationView`, `SnackbarService`, or
`ContentDialogService`, pair WPF with MIT `WPF-UI` (`Wpf.Ui`). Every window
that subscribes to a static theme manager **MUST** detach inside `OnClosed` so
the static event never pins closed windows in memory.

```csharp
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

// XAML-instantiated Window remains public partial for BAML compatibility.
public partial class ShellWindow : FluentWindow
{
    public ShellWindow()
    {
        InitializeComponent();
        ApplicationThemeManager.Changed += OnThemeChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        ApplicationThemeManager.Changed -= OnThemeChanged;
        base.OnClosed(e);
    }

    private void OnThemeChanged(ApplicationTheme currentTheme, Color systemAccent)
    {
        // Update window-scoped visual state only; never retain closed child views.
    }
}
```

Choose native `ThemeMode="System"` on `.NET 9/10` when built-in Fluent controls
suffice; choose `WPF-UI` when you need its navigation, snackbar, or dialog
services across `.NET 8--10`.

## 3. Generic Host DI & Graceful `StopAsync` Shutdown

Register every window, page, ViewModel, and service explicitly inside
`ConfigureServices`. Never use reflection assembly/namespace scans (such as
`AddTransientFromNamespace`), which obscure lifetime bugs.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal interface IOrderFeed
{
    Task<IReadOnlyList<string>> LoadAsync(CancellationToken ct);
}

internal sealed class LocalOrderFeed : IOrderFeed
{
    public Task<IReadOnlyList<string>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<string>>(["ORD-101", "ORD-102"]);
    }
}

internal sealed class ShellViewModel(IOrderFeed feed)
{
    internal Task<IReadOnlyList<string>> RefreshAsync(CancellationToken ct) =>
        feed.LoadAsync(ct);
}

internal static class WpfHostFactory
{
    internal static IHost BuildHost(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureServices(services =>
            {
                services.AddSingleton(TimeProvider.System);
                services.AddSingleton<IOrderFeed, LocalOrderFeed>();
                services.AddSingleton<ShellViewModel>();
                services.AddSingleton<ShellWindow>();
            })
            .Build();
}
```

In `App.xaml.cs`, start asynchronously and always call `StopAsync` with a
bounded timeout plus `Dispose()` inside `OnExit` so background timers, pipes,
and sockets never keep the process alive after the window closes:

```csharp
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

public partial class App : Application
{
    private readonly IHost _host = WpfHostFactory.BuildHost([]);

    protected override async void OnStartup(StartupEventArgs e)
    {
        try
        {
            await _host.StartAsync();
            var mainWindow = _host.Services.GetRequiredService<ShellWindow>();
            mainWindow.DataContext = _host.Services.GetRequiredService<ShellViewModel>();
            mainWindow.Show();
            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Startup failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _host.Dispose();
            base.OnExit(e);
        }
    }
}
```

> `OnStartup` and `OnExit` are framework overrides returning `void`. Wrapping
> their bodies in `try/catch/finally` ensures unhandled startup errors do not
> crash silently and `_host.Dispose()` always runs.

## 4. `Dispatcher.InvokeAsync` & `JoinableTaskFactory`

WPF enforces UI-thread affinity on `DependencyObject` instances. Blocking the
UI thread with `.Result`, `.Wait`, or synchronous `Dispatcher.Invoke` deadlocks
whenever an awaited continuation tries to marshal back to the UI
`SynchronizationContext`.

### Safe Switching with `JoinableTaskFactory`

```csharp
using Microsoft.VisualStudio.Threading;

internal sealed class ReportRefreshCoordinator(JoinableTaskFactory jtf)
{
    internal async Task RefreshAsync(
        Func<CancellationToken, Task<IReadOnlyList<string>>> fetchRows,
        Action<IReadOnlyList<string>> bindToUi,
        CancellationToken ct)
    {
        var rows = await Task.Run(() => fetchRows(ct), ct).ConfigureAwait(false);
        await jtf.SwitchToMainThreadAsync(alwaysYield: true, ct);
        bindToUi(rows);
    }
}
```

### Guarded `Dispatcher.InvokeAsync`

Always check `HasShutdownStarted` and `IsCancellationRequested` before queuing
background updates onto the WPF `Dispatcher`:

```csharp
using System.Windows.Threading;

internal static class WpfDispatchHelper
{
    internal static Task ApplyBatchAsync(
        Dispatcher dispatcher,
        IReadOnlyList<string> batch,
        Action<IReadOnlyList<string>> apply,
        CancellationToken ct)
    {
        if (dispatcher.HasShutdownStarted || ct.IsCancellationRequested)
            return Task.CompletedTask;

        return dispatcher.InvokeAsync(
            () => apply(batch),
            DispatcherPriority.Background,
            ct).Task;
    }
}
```

Enable Visual Studio Threading analyzers in CI:
- `VSTHRD002`: Avoid problematic synchronous waits (`.Result`, `.Wait`).
- `VSTHRD100`: Avoid `async void` methods outside UI event handlers.
- `VSTHRD110`: Observe the result of async calls.

## 5. Bounded `Channel<T>` & `R3` UI Batching

Never enqueue one `Dispatcher.BeginInvoke` per incoming socket/sensor packet.
Coalesce rapid updates with a bounded `Channel<T>` (`FullMode = DropOldest`)
drained at 16--100 ms intervals, or use `R3` `ThrottleLast` +
`ObserveOnCurrentSynchronizationContext`:

```csharp
using System.Threading.Channels;

internal sealed record TelemetrySample(long Sequence, double Value);

internal static class TelemetryChannelFactory
{
    internal static Channel<TelemetrySample> CreateUiFeed(int capacity) =>
        Channel.CreateBounded<TelemetrySample>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
}
```

When using `R3` (`BindableReactiveProperty<T>` / `ObserveOnDispatcher`), place
`.Synchronize()` immediately after concurrent producers, pass `propertyName = ""`
in custom helpers (do not copy upstream `= null!` defaults), and dispose
`DisposableBag` inside `Dispose()`.

## 6. WPF Threading & Host Checklist

- [ ] Native `ThemeMode="System"` used on `.NET 9/10` (with narrow `WPF0001` scoping if needed) or `WPF-UI` for `.NET 8--10`.
- [ ] Every static event (`ApplicationThemeManager.Changed`, `SystemParameters.StaticPropertyChanged`) detaches deterministically in `OnClosed` / `Dispose`.
- [ ] Generic Host registers every dependency explicitly (no `AddTransientFromNamespace`) and calls `await _host.StopAsync(TimeSpan.FromSeconds(5))` + `_host.Dispose()`.
- [ ] Zero `.Result`, `.Wait`, sync `Dispatcher.Invoke`, or unguarded `async void` helpers (`VSTHRD002`/`100`/`110`).
- [ ] `Dispatcher.HasShutdownStarted` checked before dispatching background callbacks.
- [ ] High-rate producers coalesce via bounded `Channel<T>` or `R3` `ThrottleLast`.
