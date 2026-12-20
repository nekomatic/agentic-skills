# Avalonia UI: Cross-Platform Desktop, Native AOT & Headless Testing

## Contents

- [1. Synchronous DI Bootstrap and Pure.DI Composition](#1-synchronous-di-bootstrap-and-puredi-composition)
- [2. Compiled Bindings and `.csproj` Hygiene](#2-compiled-bindings-and-csproj-hygiene)
- [3. FluentAvalonia Template Cleanup and Theme Parsing](#3-fluentavalonia-template-cleanup-and-theme-parsing)
- [4. Ursa.Avalonia Overlays and Virtualization](#4-ursaavalonia-overlays-and-virtualization)
- [5. Tray Icons, Multi-Window Lifetime, and File Pickers](#5-tray-icons-multi-window-lifetime-and-file-pickers)
- [6. Native AOT Persistence: `JsonSerializerContext` and `DapperAot`](#6-native-aot-persistence-jsonserializercontext-and-dapperaot)
- [7. `Avalonia.Headless.XUnit` Testing and Triage Table](#7-avaloniaheadlessxunit-testing-and-triage-table)

## 1. Synchronous DI Bootstrap and Pure.DI Composition

Construct the composition root synchronously inside
`OnFrameworkInitializationCompleted` using either
`Microsoft.Extensions.DependencyInjection` or compile-time **`Pure.DI`** (zero
reflection, ideal for Native AOT). Keep ViewModels, services, and composition
roots `internal sealed`; reserve `public` for XAML-instantiated `Application`,
`Window`, and `UserControl` partial classes.

```csharp
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Pure.DI;
using static Pure.DI.Lifetime;

internal interface IGreetingService
{
    string FormatGreeting(string user);
}

internal sealed class GreetingService : IGreetingService
{
    public string FormatGreeting(string user) => $"Welcome, {user}";
}

internal sealed class MainViewModel(IGreetingService greetings)
{
    public string Title { get; } = greetings.FormatGreeting("Desktop");
}

internal partial class AppComposition
{
    [Conditional("DI")]
    private static void Setup() =>
        DI.Setup(nameof(AppComposition))
            .Bind<IGreetingService>().As(Singleton).To<GreetingService>()
            .Bind<MainViewModel>().To<MainViewModel>()
            .Root<MainViewModel>(nameof(MainViewModel));
}

public sealed partial class App : Application
{
    private AppComposition? _composition;

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _composition = new AppComposition();
            desktop.MainWindow = new Window
            {
                Title = "Workspace",
                DataContext = _composition.MainViewModel
            };
            desktop.ShutdownRequested += OnShutdownRequested;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        _composition?.Dispose();
        if (sender is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownRequested -= OnShutdownRequested;
        }
    }
}
```

### Deferring Async Startup Safely

Never declare `async void` initialization routines or a mutable
`public static IServiceProvider Services { get; set; } = null!;` locator. Show
the shell window synchronously, then trigger cancellable `Task`-based loading
whose progress and errors surface in explicit ViewModel state:

```csharp
internal sealed record AppSettings(string Theme, int PollSeconds);

internal sealed class StartupLoader(Func<CancellationToken, Task<AppSettings>> loadSettings)
{
    internal async Task<AppSettings> LoadOrDefaultAsync(CancellationToken ct)
    {
        try
        {
            return await loadSettings(ct).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return new AppSettings("System", 30);
        }
    }
}
```

## 2. Compiled Bindings and `.csproj` Hygiene

Runtime reflection bindings hide typoed property paths until runtime and break
under Native AOT trimming. Enable compiled bindings and nullable reference types
globally across every `net8.0`--`net10.0` project, and exclude diagnostics
tooling from non-Debug configurations.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>
    <BuiltInComInteropSupport>false</BuiltInComInteropSupport>
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>false</InvariantGlobalization>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Avalonia" />
    <PackageReference Include="Avalonia.Desktop" />
    <PackageReference Include="AvaloniaUI.DiagnosticsSupport">
      <IncludeAssets Condition="'$(Configuration)' != 'Debug'">None</IncludeAssets>
      <PrivateAssets Condition="'$(Configuration)' != 'Debug'">All</PrivateAssets>
    </PackageReference>
  </ItemGroup>
</Project>
```

### Explicit `x:DataType` in Views and `DataTemplate`

Annotate every `Window`, `UserControl`, and `DataTemplate` with `x:DataType` so
the XAML compiler emits direct typed property accesses and Native AOT keeps row
metadata intact:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:OrdersDesktop.ViewModels"
             x:Class="OrdersDesktop.Views.OrdersView"
             x:DataType="vm:OrdersViewModel">
  <ListBox ItemsSource="{Binding Rows}">
    <ListBox.ItemTemplate>
      <DataTemplate x:DataType="vm:OrderRow">
        <Grid ColumnDefinitions="*,Auto">
          <TextBlock Text="{Binding OrderId}" />
          <TextBlock Grid.Column="1" Text="{Binding Status}" />
        </Grid>
      </DataTemplate>
    </ListBox.ItemTemplate>
  </ListBox>
</UserControl>
```

### Safe `IValueConverter` Contract

Return `string.Empty` or `BindingOperations.DoNothing` instead of `null` or
unchecked casts inside converters:

```csharp
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

public sealed class CurrencyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal amount ? amount.ToString("C", culture) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string text && decimal.TryParse(text, NumberStyles.Currency, culture, out var parsed)
            ? parsed
            : BindingOperations.DoNothing;
}
```

Do not disable `AvaloniaUseCompiledBindingsByDefault` globally to silence a
single template error; annotate the missing `x:DataType` directly.

## 3. FluentAvalonia Template Cleanup and Theme Parsing

`FluentAvaloniaUI` (MIT) adds WinUI-inspired controls, navigation frames, and
`FAContentDialog` to Avalonia. Two recurring failure modes must be hardened:

1. **Template-part event leaks**: Control templates re-apply during theme or
   visual-state changes. Always detach handlers from the previous named control
   before attaching to the new one, and detach again in
   `OnDetachedFromVisualTree`.
2. **Theme parsing and dictionary access**: Avoid uncompiled `new Regex(...)`
   on every call, culture-sensitive `byte.Parse`, unchecked `as` casts, and bare
   `catch { }` blocks.

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

internal sealed class ConfirmBannerControl : TemplatedControl
{
    private Button? _primaryButton;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_primaryButton is not null)
        {
            _primaryButton.Click -= OnPrimaryClick;
        }

        base.OnApplyTemplate(e);

        _primaryButton = e.NameScope.Find<Button>("PART_PrimaryButton");
        if (_primaryButton is not null)
        {
            _primaryButton.Click += OnPrimaryClick;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_primaryButton is not null)
        {
            _primaryButton.Click -= OnPrimaryClick;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnPrimaryClick(object? sender, RoutedEventArgs e)
    {
        // Dispatch command or routed event.
    }
}
```

```csharp
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Media;

internal static partial class HexColorParser
{
    [GeneratedRegex("^#(?<r>[0-9a-fA-F]{2})(?<g>[0-9a-fA-F]{2})(?<b>[0-9a-fA-F]{2})$",
        RegexOptions.NonBacktracking)]
    private static partial Regex RgbHexRegex();

    internal static bool TryParseRgb(ReadOnlySpan<char> text, out (byte R, byte G, byte B) rgb)
    {
        rgb = default;
        if (text.Length != 7 || !RgbHexRegex().IsMatch(text))
        {
            return false;
        }

        if (byte.TryParse(text.Slice(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(text.Slice(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(text.Slice(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            rgb = (r, g, b);
            return true;
        }

        return false;
    }

    internal static void ApplyHighContrastColor(
        ResourceDictionary resources,
        object themeKey,
        object brushKey,
        Color color)
    {
        if (resources.ThemeDictionaries.TryGetValue(themeKey, out var entry) &&
            entry is ResourceDictionary dict)
        {
            dict[brushKey] = color;
        }
    }
}
```

## 4. Ursa.Avalonia Overlays and Virtualization

Legacy open-source `Avalonia.Controls.TreeDataGrid` is **archived**; ongoing
development moved to commercial Avalonia Accelerate tiers. Use MIT
**`Irihi.Ursa` (`Ursa.Avalonia`, `net8.0;net10.0`)** for enterprise overlays,
dialogs, and forms, or built-in virtualized **`ItemsRepeater` / `ListBox`**.

Scope overlays per `TopLevel` window host so multi-window apps open dialogs on
the active window rather than assuming one global window. Model dialog options
as immutable `sealed record` types and return typed enums rather than `bool?`.

```csharp
using Ursa.Controls;

internal sealed record ConfirmDialogSpec(
    string Title,
    string Body,
    bool CanDragMove = false,
    bool IsLightDismissEnabled = false);

internal enum ConfirmOutcome { Confirmed, Cancelled }

internal sealed class AppDialogService
{
    internal async Task<ConfirmOutcome> ConfirmAsync(ConfirmDialogSpec spec, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var options = new OverlayDialogOptions
        {
            Title = spec.Title,
            CanDragMove = spec.CanDragMove,
            CanLightDismiss = spec.IsLightDismissEnabled,
            Buttons = DialogButton.OKCancel
        };

        var result = await OverlayDialog.ShowStandardAsync<object>(
            spec.Body,
            options: options,
            cancellationToken: ct);

        return result == DialogResult.OK ? ConfirmOutcome.Confirmed : ConfirmOutcome.Cancelled;
    }
}
```

Enable UI virtualization whenever collections exceed ~100 rows:

```xml
<ScrollViewer>
  <ItemsRepeater ItemsSource="{Binding Rows}">
    <ItemsRepeater.Layout>
      <StackLayout Spacing="4" />
    </ItemsRepeater.Layout>
    <ItemsRepeater.ItemTemplate>
      <DataTemplate x:DataType="vm:OrderRow">
        <TextBlock Text="{Binding OrderId}" />
      </DataTemplate>
    </ItemsRepeater.ItemTemplate>
  </ItemsRepeater>
</ScrollViewer>
```

| Grid / List Option | Status & License | Guidance |
| --- | --- | --- |
| Built-in `ListBox` / `ItemsRepeater` | Active, MIT | Fastest baseline, zero extra package weight |
| `Ursa.Avalonia` | Active (`net8.0;net10.0`), MIT | Enterprise overlays, forms, dialogs |
| Legacy `TreeDataGrid` | Archived, MIT | Avoid for greenfield unless commercial Accelerate approved |

## 5. Tray Icons, Multi-Window Lifetime, and File Pickers

For tray-resident apps, set `ShutdownMode.OnExplicitShutdown`, reuse/activate
singleton secondary windows (detaching `.Closed`), and exit via
`desktop.TryShutdown()` so `ShutdownRequested` disposes hosts cleanly. Never call
`Environment.Exit(0)` from a tray menu.

```csharp
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

internal sealed class TrayWindowCoordinator
{
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private Window? _aboutWindow;

    internal TrayWindowCoordinator(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _desktop = desktop;
        _desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
    }

    internal void ShowOrFocusAbout()
    {
        if (_aboutWindow is { IsVisible: true } existing)
        {
            existing.Activate();
            return;
        }

        _aboutWindow = new Window { Title = "About", Width = 360, Height = 220 };
        _aboutWindow.Closed += OnAboutClosed;
        _aboutWindow.Show();
    }

    internal void ExitApplication() => _desktop.TryShutdown();

    private void OnAboutClosed(object? sender, EventArgs e)
    {
        if (sender is Window win)
        {
            win.Closed -= OnAboutClosed;
        }

        _aboutWindow = null;
    }
}
```

Use `TopLevel.StorageProvider` with cross-platform `Patterns` (Windows),
`AppleUniformTypeIdentifiers` (macOS), and `MimeTypes` (Linux/Web):

```csharp
using Avalonia.Controls;
using Avalonia.Platform.Storage;

internal static class StoragePickerHelper
{
    internal static FilePickerFileType JsonFileType { get; } = new("JSON document")
    {
        Patterns = ["*.json"],
        AppleUniformTypeIdentifiers = ["public.json"],
        MimeTypes = ["application/json"],
    };

    internal static async Task<IReadOnlyList<IStorageFile>> PickJsonAsync(TopLevel topLevel) =>
        await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open JSON File",
            AllowMultiple = false,
            FileTypeFilter = [JsonFileType]
        });
}
```

## 6. Native AOT Persistence: `JsonSerializerContext` and `DapperAot`

Pair `internal sealed partial class *JsonContext : JsonSerializerContext` with
`[module: DapperAot]` for reflection-free local persistence. Build SQLite
connection strings strictly via `SqliteConnectionStringBuilder` (never string
interpolation), guard one-time schema initialization with `SemaphoreSlim`, and
forward `CancellationToken`.

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media;
using Dapper;
using Microsoft.Data.Sqlite;

[module: DapperAot]

internal sealed record SavedLayout(string Name, Color Accent, int ZoomPercent);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SavedLayout))]
internal sealed partial class LayoutJsonContext : JsonSerializerContext;

internal sealed class SafeColorConverter : JsonConverter<Color>
{
    public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String &&
            Color.TryParse(reader.GetString() ?? string.Empty, out var parsed))
        {
            return parsed;
        }

        return Colors.Transparent;
    }

    public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

internal sealed class LocalDatabase(string dbPath)
{
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private bool _initialized;

    private string ConnectionString { get; } = new SqliteConnectionStringBuilder
    {
        DataSource = dbPath,
        Mode = SqliteOpenMode.ReadWriteCreate
    }.ToString();

    internal async Task EnsureCreatedAsync(CancellationToken ct)
    {
        if (_initialized)
        {
            return;
        }

        await _initGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return;
            }

            await using var conn = new SqliteConnection(ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            await conn.ExecuteAsync(new CommandDefinition(
                "CREATE TABLE IF NOT EXISTS layouts (name TEXT PRIMARY KEY, payload TEXT NOT NULL);",
                cancellationToken: ct)).ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }
}
```

Stream UTF-8 payloads directly into `JsonSerializer.DeserializeAsync` rather
than buffering via `.ToArray()`.

## 7. `Avalonia.Headless.XUnit` Testing and Triage Table

Execute real AXAML bindings, layout, and keyboard/pointer input in headless CI
with zero display server. Always close created windows inside `finally`:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(OrdersDesktop.Tests.HeadlessAppBuilder))]

namespace OrdersDesktop.Tests;

public static class HeadlessAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Application>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = true
            });
}

public sealed class SearchBoxHeadlessTests
{
    [AvaloniaFact]
    public void Typing_updates_bound_text()
    {
        var box = new TextBox();
        var window = new Window { Content = box };
        try
        {
            window.Show();
            box.Focus();
            window.KeyTextInput("dotnet");
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

            Assert.Equal("dotnet", box.Text);
        }
        finally
        {
            window.Close();
        }
    }
}
```

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| Binding fails silently after AOT publish | Missing `x:DataType` or compiled bindings disabled | Enable `AvaloniaUseCompiledBindingsByDefault` and annotate `DataTemplate` |
| Overlay dialog opens on wrong window | Global single-window overlay host assumption | Scope `Ursa.Avalonia` overlays per `TopLevel` |
| Memory grows on repeated theme switches | Missing event detach in `OnApplyTemplate` | Detach old part before subscribing new + detach in `OnDetachedFromVisualTree` |
| Startup intermittently reads empty config | Unawaited `async void` startup method | Build DI synchronously; load async via cancellable `Task` + UI state |
| SQLite open fails on paths with apostrophes | Interpolated connection string | Use `SqliteConnectionStringBuilder` |
| Headless CI test hangs on teardown | Unclosed `Window` or running `DispatcherTimer` | Close windows in `finally`; dispose timers |
