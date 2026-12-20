# WPF Virtualization, HighContrast, DPI, BlazorWebView & Interop

Performance, accessibility, mixed-DPI rendering, hybrid `BlazorWebView`
hosting, non-AOT constraints, and high-impact anti-pattern diffs for modern WPF
applications on `.NET 8`, `.NET 9`, and `.NET 10`.

## Contents

- [1. `VirtualizingStackPanel` Recycling & Data Binding](#1-virtualizingstackpanel-recycling--data-binding)
- [2. WCAG 4.5:1 `HighContrast` Dynamic Opacity](#2-wcag-451-highcontrast-dynamic-opacity)
- [3. `PerMonitorV2` DPI & Safe `BitmapImage` Scaling](#3-permonitorv2-dpi--safe-bitmapimage-scaling)
- [4. `BlazorWebView` (`WebView.Wpf`) & External Link Safety](#4-blazorwebview-webviewwpf--external-link-safety)
- [5. Non-AOT Reality & Hardening Diffs](#5-non-aot-reality--hardening-diffs)
- [6. Quick Triage & Verification Checklist](#6-quick-triage--verification-checklist)

## 1. `VirtualizingStackPanel` Recycling & Data Binding

Rendering thousands of rows inside a plain `StackPanel` or un-virtualized
`ItemsControl` stalls measure/arrange passes and consumes excessive memory.
Enable `VirtualizingStackPanel` with `Recycling` mode and reuse one
`ObservableCollection<T>` instance instead of replacing the reference wholesale.

```xml
<ListView ItemsSource="{Binding Orders}"
          VirtualizingPanel.IsVirtualizing="True"
          VirtualizingPanel.VirtualizationMode="Recycling"
          VirtualizingPanel.ScrollUnit="Pixel"
          ScrollViewer.CanContentScroll="True">
  <ListView.ItemTemplate>
    <DataTemplate>
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="*" />
          <ColumnDefinition Width="Auto" />
        </Grid.ColumnDefinitions>
        <TextBlock Text="{Binding OrderId, Mode=OneTime}" />
        <TextBlock Grid.Column="1" Text="{Binding Status, Mode=OneWay}" />
      </Grid>
    </DataTemplate>
  </ListView.ItemTemplate>
</ListView>
```

> **Virtualization trap**: Never wrap a `ListView` or `DataGrid` inside an
> outer `ScrollViewer` or auto-sized `StackPanel`. The outer container grants
> infinite height, silently disabling virtualization and forcing every row to
> materialize upfront.

### Immutable Row DTOs + Single-Instance Collection

```csharp
using System.Collections.ObjectModel;

internal sealed record OrderRow(string OrderId, string Status, decimal Total);

internal sealed class OrdersListViewModel
{
    public ObservableCollection<OrderRow> Orders { get; } = [];

    internal void ApplySnapshot(IReadOnlyList<OrderRow> snapshot)
    {
        Orders.Clear();
        foreach (var row in snapshot)
            Orders.Add(row);
    }
}
```

- Use `Mode=OneTime` on immutable display fields (`OrderId`) to eliminate
  unnecessary `PropertyChanged` subscriptions per visible cell.
- For high-churn live collections (>100 edits/sec), back the list with
  `DynamicData` `SourceCache<TObject, TKey>` (`notnull` keys, `Optional<T>`
  lookup) and batch diffs via `BatchIf` / `SuspendCount`.
- Detach previous template-part event handlers inside `OnApplyTemplate` before
  re-attaching new ones.

## 2. WCAG 4.5:1 `HighContrast` Dynamic Opacity

Attach `SystemParameters.StaticPropertyChanged` **only** on the application
singleton (never transient child windows) and unsubscribe on shutdown. Switch
deemphasized text opacity from `0.7` to `1.0` under `HighContrast` so text
maintains `>= 4.5:1` contrast.

```csharp
using System.ComponentModel;
using System.Windows;

internal sealed class HighContrastResourceSync(Application app) : IDisposable
{
    private const string OpacityKey = "DeemphasizedTextOpacity";

    internal void Start()
    {
        Apply(SystemParameters.HighContrast);
        SystemParameters.StaticPropertyChanged += OnStaticPropertyChanged;
    }

    private void OnStaticPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Apply(SystemParameters.HighContrast);
    }

    private void Apply(bool isHighContrast) =>
        app.Resources[OpacityKey] = isHighContrast ? 1.0 : 0.7;

    public void Dispose() =>
        SystemParameters.StaticPropertyChanged -= OnStaticPropertyChanged;
}
```

## 3. `PerMonitorV2` DPI & Safe `BitmapImage` Scaling

Declare `PerMonitorV2` in the WPF `app.manifest` (`dpiAwareness` set to
`PerMonitorV2`). Prefer vector `DrawingImage` icons over raster bitmaps so
graphics stay crisp across mixed-DPI monitors (e.g., 100% laptop + 175%
external display).

When scaling raster bitmaps inside `OnDpiChanged`, always pattern-guard casts
and protect against zero or negative divisors:

```csharp
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class DpiScaleMath
{
    internal static double ComputeSafePixelScale(DpiScale dpi, double sourceScale) =>
        sourceScale <= 0.0 || dpi.DpiScaleX <= 0.0
            ? 1.0
            : dpi.DpiScaleX / sourceScale;

    internal static bool TryGetVisualScale(object? sender, out DpiScale scale)
    {
        if (sender is Visual visual)
        {
            scale = VisualTreeHelper.GetDpi(visual);
            return true;
        }

        scale = default;
        return false;
    }

    internal static double SafeBitmapScale(object? sender, double dpiX, double bestScale) =>
        sender is not BitmapImage || bestScale <= 0.0
            ? 1.0
            : dpiX / bestScale;
}
```

## 4. `BlazorWebView` (`WebView.Wpf`) & External Link Safety

WPF hosts Razor components natively in-process via
`Microsoft.AspNetCore.Components.WebView.Wpf` (no WebAssembly runtime). Keep
DevTools strictly inside `#if DEBUG` and treat every JS-to-C# call as untrusted
input.

```csharp
using Microsoft.Extensions.DependencyInjection;

internal static class WpfBlazorRegistration
{
    internal static IServiceCollection AddDesktopBlazor(this IServiceCollection services)
    {
        services.AddWpfBlazorWebView();
#if DEBUG
        services.AddBlazorWebViewDeveloperTools();
#endif
        return services;
    }
}
```

- Serve UI assets from the embedded local `wwwroot/` directory -- never
  navigate `BlazorWebView` to untrusted remote URLs.
- Validate all `[JSInvokable]` parameters (paths, IDs, URLs) before touching
  `System.IO` or spawning processes; apply canonical path containment checks.
- Return `Task<T>` asynchronously from `[JSInvokable]` methods (never `.Result`).
- Handle `CoreWebView2.NavigationStarting` to route approved `https://` links
  out to the OS browser:

```csharp
using System.Diagnostics;

internal static class SafeExternalLink
{
    internal static bool TryOpenHttps(string rawUrl)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        return true;
    }
}
```

## 5. Non-AOT Reality & Hardening Diffs

WPF is **NOT supported with Native AOT or aggressive IL trimming** on `.NET 8`,
`.NET 9`, or `.NET 10` because BAML loading, dynamic `TypeConverter` resolution,
and XAML reflection require full CLR metadata. Use `PublishReadyToRun=true` +
`PublishSingleFile=true` for faster cold starts, or select WinUI 3 when Native
AOT is a hard requirement.

### Common Bad-to-Good Hardening Diffs

```diff
- services.AddTransientFromNamespace("OrdersWpf.Views", Assembly.GetExecutingAssembly());
- _host.Start(); // Sync startup; never stopped in OnExit!
+ services.AddSingleton<ShellWindow>();
+ services.AddSingleton<ShellViewModel>();
+ services.AddTransient<SettingsPage>();
+ // In OnStartup: await _host.StartAsync();
+ // In OnExit: await _host.StopAsync(TimeSpan.FromSeconds(5)); _host.Dispose();
```

```diff
- ApplicationThemeManager.Changed += (_, _) => ApplyAccent(); // Pins closed windows!
+ ApplicationThemeManager.Changed += OnThemeChanged;
+ // In OnClosed: ApplicationThemeManager.Changed -= OnThemeChanged;
```

```diff
- var img = sender as BitmapImage;
- var scale = dpiX / bestScale; // NullReference / NaN / Infinity!
+ var scale = DpiScaleMath.SafeBitmapScale(sender, dpiX, bestScale);
```

## 6. Quick Triage & Verification Checklist

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| App hangs silently on button click | `.Result`/`.Wait` or sync `Dispatcher.Invoke` | Use `async`/`await` + `JoinableTaskFactory` |
| Process stays alive after window closes | Un-stopped `IHost` or background timer | Call `StopAsync` + `Dispose` in `OnExit` |
| Memory climbs opening/closing dialogs | Static theme or messenger event leak | Detach in `OnClosed` or use `WeakReferenceMessenger` |
| Scrolling a 5,000-row list freezes | `ListView` inside outer `ScrollViewer` | Remove outer `ScrollViewer`; enable `Recycling` |
| Blurry icons on 150% secondary monitor | Missing `PerMonitorV2` or raster scaling | Vector `DrawingImage` + `PerMonitorV2` manifest |

- [ ] Every list >100 rows enables `VirtualizingPanel.VirtualizationMode="Recycling"` with no outer `ScrollViewer`.
- [ ] `HighContrast` opacity sync runs only on the `Application` singleton and unsubscribes on exit.
- [ ] `app.manifest` declares `PerMonitorV2`; raster scaling guards `bestScale > 0` and uses pattern matching.
- [ ] `AddBlazorWebViewDeveloperTools` is gated inside `#if DEBUG`; external links allowlist `https://`.
- [ ] Zero `PublishAot=true` flags on WPF `.NET 8--10` projects.
