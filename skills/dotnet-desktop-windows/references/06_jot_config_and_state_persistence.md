# Jot Desktop State Persistence & Hardening

Using **Jot** (`Tracker`, `JsonFileStore`, `TrackingConfiguration`) to persist
and restore window geometry, splitter offsets, and non-secret user preferences
across WPF and WinForms desktop applications on `.NET 8--10`, plus strict
secrets exclusion and crash-safe restoration rules.

## Contents

- [1. Overview & Compatibility Boundary](#1-overview--compatibility-boundary)
- [2. Singleton `Tracker` & DI Registration](#2-singleton-tracker--di-registration)
- [3. Tracking Window State in WPF (With Bounds Clamping)](#3-tracking-window-state-in-wpf-with-bounds-clamping)
- [4. Tracking User Preferences & Reset-to-Defaults](#4-tracking-user-preferences--reset-to-defaults)
- [5. Multi-Window Unique IDs & WinForms Controls](#5-multi-window-unique-ids--winforms-controls)
- [6. Persistence Approach Comparison](#6-persistence-approach-comparison)
- [7. Security & Secrets Exclusion (CRITICAL)](#7-security--secrets-exclusion-critical)

## 1. Overview & Compatibility Boundary

Jot tracks object properties automatically via a fluent configuration API,
writes changes to a pluggable store (`JsonFileStore` by default) when named
events fire (e.g., `Closing`, `FormClosing`, `SplitterMoved`), and restores
saved values when `Track(target)` is called.

- Works with WPF, WinForms, Avalonia, and MAUI via NuGet package `Jot`.
- **Non-AOT note**: Jot relies on reflection and expression inspection; it is
  well suited to **WPF** and **WinForms** (non-AOT targets), whereas Native AOT
  **WinUI 3** apps should prefer `System.Text.Json` source generation
  (`JsonSerializerContext`) over `ApplicationData` or `%LOCALAPPDATA%` JSON.
- **Immutability boundary**: Because Jot restores property values onto a live
  object via setters, keep the tracked preferences/state class minimal and
  separate from immutable domain DTOs (`sealed record` / `readonly record struct`).

## 2. Singleton `Tracker` & DI Registration

Always create **one** `Tracker` singleton across the entire application to
prevent conflicting concurrent writes to the same JSON store. Store state
under `Environment.SpecialFolder.ApplicationData` (per-user roaming/local app
data), never beside the executable inside `Program Files`.

```csharp
using System.IO;
using Jot;
using Jot.Storage;
using Microsoft.Extensions.DependencyInjection;

internal static class StateTrackingRegistration
{
    internal static IServiceCollection AddStateTracking(
        this IServiceCollection services,
        string appFolderName)
    {
        services.AddSingleton<Tracker>(_ =>
        {
            string storagePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                appFolderName,
                "state");

            var tracker = new Tracker(new JsonFileStore(storagePath));
            tracker.Configure<UserPreferences>()
                .Id(static _ => "UserPreferences")
                .Property(static p => p.Theme, "System")
                .Property(static p => p.Language, "en-US")
                .Property(static p => p.FontSize, 14)
                .Property(static p => p.ShowLineNumbers, true)
                .Property(static p => p.AutoSave, true);

            return tracker;
        });

        services.AddSingleton<PreferencesManager>();
        return services;
    }
}
```

## 3. Tracking Window State in WPF (With Bounds Clamping)

Always provide explicit default values as the second argument to `.Property`,
pair `.PersistOn(nameof(Closing))` with `.StopTrackingOn(nameof(Closing))`,
and clamp restored coordinates against the current virtual desktop bounds so a
disconnected secondary monitor never strands a window off-screen.

```csharp
using System.Windows;
using Jot;

public partial class MainWindow : Window
{
    public MainWindow(Tracker tracker)
    {
        InitializeComponent();

        tracker.Configure<MainWindow>()
            .Id(static _ => "MainWindow")
            .Property(static w => w.Top, 100.0)
            .Property(static w => w.Left, 100.0)
            .Property(static w => w.Width, 1024.0)
            .Property(static w => w.Height, 720.0)
            .Property(static w => w.WindowState, WindowState.Normal)
            .PersistOn(nameof(Closing))
            .StopTrackingOn(nameof(Closing));

        tracker.Track(this);
        ClampToVirtualScreen();
    }

    private void ClampToVirtualScreen()
    {
        double minLeft = SystemParameters.VirtualScreenLeft;
        double minTop = SystemParameters.VirtualScreenTop;
        double maxRight = minLeft + SystemParameters.VirtualScreenWidth;
        double maxBottom = minTop + SystemParameters.VirtualScreenHeight;

        Width = Math.Clamp(Width, 400.0, SystemParameters.VirtualScreenWidth);
        Height = Math.Clamp(Height, 300.0, SystemParameters.VirtualScreenHeight);
        Left = Math.Clamp(Left, minLeft, Math.Max(minLeft, maxRight - Width));
        Top = Math.Clamp(Top, minTop, Math.Max(minTop, maxBottom - Height));
    }
}
```

## 4. Tracking User Preferences & Reset-to-Defaults

Provide a "Reset to Defaults" action so users can recover from corrupted or
unexpected persisted state without manually deleting files.

```csharp
using Jot;

// Dedicated mutable surface strictly for Jot UI preference binding.
internal sealed class UserPreferences
{
    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "en-US";
    public int FontSize { get; set; } = 14;
    public bool ShowLineNumbers { get; set; } = true;
    public bool AutoSave { get; set; } = true;
    public string LastOpenedFile { get; set; } = string.Empty;
    public List<string> RecentFiles { get; set; } = [];
}

internal sealed class PreferencesManager
{
    private readonly Tracker _tracker;

    internal UserPreferences Current { get; } = new();

    public PreferencesManager(Tracker tracker)
    {
        _tracker = tracker;
        _tracker.Track(Current);
    }

    internal void Save() => _tracker.Persist(Current);

    internal void ResetToDefaults()
    {
        Current.Theme = "System";
        Current.Language = "en-US";
        Current.FontSize = 14;
        Current.ShowLineNumbers = true;
        Current.AutoSave = true;
        Current.LastOpenedFile = string.Empty;
        Current.RecentFiles.Clear();
        Save();
    }
}
```

## 5. Multi-Window Unique IDs & WinForms Controls

When tracking multiple instances of the same window class, supply a stable
unique key via `.Id(...)` (e.g., document slug or workspace ID).

### Multiple Document Windows (WPF)

```csharp
tracker.Configure<DocumentWindow>()
    .Id(static w => w.DocumentId)
    .Property(static w => w.Top, 120.0)
    .Property(static w => w.Left, 120.0)
    .Property(static w => w.Width, 640.0)
    .Property(static w => w.Height, 480.0)
    .PersistOn(nameof(Window.Closing))
    .StopTrackingOn(nameof(Window.Closing));
```

### WinForms Form & `SplitContainer`

```csharp
using System.Windows.Forms;
using Jot;

internal static class WinFormsStateBindings
{
    internal static void TrackShell(Tracker tracker, Form form, SplitContainer splitter)
    {
        tracker.Configure<Form>()
            .Id(static f => f.Name)
            .Property(static f => f.Top, 80)
            .Property(static f => f.Left, 80)
            .Property(static f => f.Width, 1024)
            .Property(static f => f.Height, 768)
            .Property(static f => f.WindowState, FormWindowState.Normal)
            .PersistOn(nameof(Form.FormClosing))
            .StopTrackingOn(nameof(Form.FormClosing));

        tracker.Configure<SplitContainer>()
            .Id(static s => s.Name)
            .Property(static s => s.SplitterDistance, 260)
            .PersistOn(nameof(SplitContainer.SplitterMoved));

        tracker.Track(form);
        tracker.Track(splitter);
    }
}
```

## 6. Persistence Approach Comparison

| Approach | Complexity | Scope | Automatic Event Persistence | Native AOT Friendly |
| --- | --- | --- | --- | --- |
| **Jot** (`JsonFileStore`) | Low | Any object property | Yes (`Closing`/`SplitterMoved`) | `[-]` Reflection |
| **Source-gen JSON (`System.Text.Json`)** | Low | Typed immutable record | Explicit save on change/close | `[+]` `JsonSerializerContext` |
| **`Settings.settings` (WinForms)** | Low | App/User settings | Manual `Save()` | `[-]` Legacy |
| **`ApplicationData.LocalSettings` (WinUI)** | Low | Key-value primitives | Manual | `[+]` WinRT |
| **SQLite (`SqliteConnectionStringBuilder`)** | High | Structured relational data | Explicit transactions | `[+]` With AOT wrappers |

## 7. Security & Secrets Exclusion (CRITICAL)

- **NEVER** track passwords, OAuth access/refresh tokens, API keys, private
  certificates, or connection strings with Jot. `JsonFileStore` writes
  **plaintext JSON** to disk.
- Store secrets exclusively in **Windows Credential Locker (`PasswordVault`)**,
  **DPAPI (`ProtectedData` / `DataProtectionProvider("LOCAL=user")`)**, or OS
  Credential Manager.
- Keep tracked property sets small (window geometry, splitter positions, recent
  non-secret paths, UI theme/font preferences). Store large collections or
  structured domain records in SQLite or dedicated files.
- Validate restored values (screen bounds, positive font size, valid enum
  values) before applying them to UI controls.
- Test round-trip persistence by creating a `Tracker` over a temporary folder,
  setting values, persisting, creating a second `Tracker` over the same folder,
  and asserting restored values match.
