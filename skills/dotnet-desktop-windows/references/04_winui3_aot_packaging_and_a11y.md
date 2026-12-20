# WinUI 3 Native AOT, Secrets, Packaging, Backdrops & Accessibility

Production hardening for WinUI 3 / Windows App SDK apps: `CommunityToolkit.Windows`
controls, `PasswordVault` / `DataProtectionProvider` local secrets, Native AOT
(`SDK 1.6+`, `CsWinRT 2.1.1+`), `WUI0xxx`--`WUI4xxx` analyzers, MSIX vs.
unpackaged deployment, Mica/Acrylic fallback, UIA/`x:Uid`, and anti-pattern
diffs.

## Contents

- [1. `CommunityToolkit.Windows` & Local Secrets (`PasswordVault` / DPAPI)](#1-communitytoolkitwindows--local-secrets-passwordvault--dpapi)
- [2. Native AOT (`SDK 1.6+`, `CsWinRT 2.1.1+`) & `WUI0xxx`--`WUI4xxx`](#2-native-aot-sdk-16-cswinrt-211--wui0xxx--wui4xxx)
- [3. MSIX vs. Unpackaged Deployment](#3-msix-vs-unpackaged-deployment)
- [4. Graceful System Backdrop Fallback (`Mica` / `Acrylic`)](#4-graceful-system-backdrop-fallback-mica--acrylic)
- [5. Accessibility, Theming & Globalization (`x:Uid`)](#5-accessibility-theming--globalization-xuid)
- [6. Anti-Pattern Diffs & Quick Triage](#6-anti-pattern-diffs--quick-triage)

## 1. `CommunityToolkit.Windows` & Local Secrets (`PasswordVault` / DPAPI)

Reuse `CommunityToolkit.WinUI.Controls.SettingsControls`, `Behaviors`, and
`Animations` instead of hand-rolling settings chrome. For local credentials,
use Windows Credential Locker (`PasswordVault`); for larger encrypted blobs
(offline drafts, SQLite keys), use `DataProtectionProvider("LOCAL=user")` so
only the signed-in Windows user account can decrypt them.

```csharp
using Windows.Security.Credentials;

internal sealed class LocalCredentialStore(string resourceName)
{
    private readonly PasswordVault _vault = new();

    internal void SaveToken(string accountId, string secret) =>
        _vault.Add(new PasswordCredential(resourceName, accountId, secret));

    internal bool TryReadToken(string accountId, out string secret)
    {
        try
        {
            var cred = _vault.Retrieve(resourceName, accountId);
            cred.RetrievePassword();
            secret = cred.Password;
            return true;
        }
        catch (Exception ex) when (ex.HResult == unchecked((int)0x80070490)) // Element not found
        {
            secret = string.Empty;
            return false;
        }
    }

    internal void RemoveToken(string accountId)
    {
        if (TryReadToken(accountId, out _))
            _vault.Remove(_vault.Retrieve(resourceName, accountId));
    }
}
```

```csharp
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Security.Cryptography.DataProtection;

internal static class UserDataProtector
{
    internal static async Task<byte[]> ProtectAsync(ReadOnlyMemory<byte> plaintext)
    {
        var provider = new DataProtectionProvider("LOCAL=user");
        var protectedBuf = await provider.ProtectAsync(plaintext.ToArray().AsBuffer());
        return protectedBuf.ToArray();
    }
}
```

- Never store plaintext bearer tokens, OAuth refresh tokens, or API keys in
  `ApplicationData.Current.LocalSettings`, `appsettings.json`, or Jot JSON.
- Avoid logging decrypted secret payloads or keeping plaintext strings longer
  than necessary.

## 2. Native AOT (`SDK 1.6+`, `CsWinRT 2.1.1+`) & `WUI0xxx`--`WUI4xxx`

WinUI 3 supports **Native AOT** starting with **Windows App SDK `1.6+`** and
**`CsWinRT 2.1.1+`** source-generated WinRT projections.

```xml
<PropertyGroup>
  <TargetFramework>net10.0-windows10.0.22621.0</TargetFramework>
  <UseWinUI>true</UseWinUI>
  <Nullable>enable</Nullable>
  <PublishAot>true</PublishAot>
  <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
</PropertyGroup>
```

- **Mark ABI-crossing types `partial`**: Types implementing WinRT interfaces or
  exposed to XAML `{x:Bind}` / `CsWinRT` projections MUST be `partial` so
  source generators emit trim-safe CCW/RCW vtables.
- **Test the published native binary**: A Release JIT build does NOT verify
  Native AOT compatibility. Fix `IL2026`, `IL3050`, and `CsWinRT` trim warnings
  at the root -- never silence them with blanket `<NoWarn>` entries.
- **No WinUI `BlazorWebView` package**: Do not assume
  `Microsoft.AspNetCore.Components.WebView.WinUI` exists. Use MAUI Desktop on
  Windows (or WPF/WinForms) for `BlazorWebView` hybrid apps.

### `WUI0xxx`--`WUI4xxx` Analyzer Category Map

| Rule Range | Category | Key Checks |
| --- | --- | --- |
| **`WUI0xxx`** | UWP to WinUI 3 Compatibility | Flags `UwpXamlNamespace`, `Window.Current`, `CoreDispatcher`, `GetForCurrentView` |
| **`WUI1xxx`** | Migration Hints | Maps UWP APIs to Windows App SDK equivalents or documents missing ones |
| **`WUI2xxx`** | Runtime / Layout / XAML Pitfalls | Flags raw `TabView` content, nullable binding paths, ineffective modes, null `Converter`, missing `AutomationId` |
| **`WUI3xxx`** | Modern MVVM Patterns | Flags legacy field-based `[ObservableProperty]` -- migrate to C# 13/14 **`partial` properties** |
| **`WUI4xxx`** | Interop & AI API Hygiene | Flags uninitialized `WebView2` and removed ONNX Runtime GenAI APIs (`WUI4101`--`WUI4103`) |

### `WUI3xxx`-Compliant `partial` `[ObservableProperty]`

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

internal sealed partial class DashboardViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string StatusText { get; set; } = "Ready";

    [ObservableProperty]
    public partial int PendingCount { get; set; }
}
```

## 3. MSIX vs. Unpackaged Deployment

Choose packaging early because unpackaged apps lose Windows Package Identity.

| Dimension | MSIX (Default) | Unpackaged (`WindowsPackageType=None`) |
| --- | --- | --- |
| Package Identity | `[+]` Full (Store, manifest background tasks, push) | `[-]` None |
| Auto-Updates | Built-in App Installer / Microsoft Store | External signed updater (`Velopack` + HTTPS + `SHA-256`) |
| Install Footprint | Containerized virtual FS & clean uninstall | Standard `.exe` + DLLs or self-contained folder |
| `.csproj` Setting | Default MSIX target | `<WindowsPackageType>None</WindowsPackageType>` |

```xml
<PropertyGroup Condition="'$(PackagingMode)' == 'Unpackaged'">
  <WindowsPackageType>None</WindowsPackageType>
  <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
</PropertyGroup>
```

Sign both MSIX packages and unpackaged executables with Authenticode before
distribution.

## 4. Graceful System Backdrop Fallback (`Mica` / `Acrylic`)

Always check `IsSupported()` before assigning a system backdrop so the window
degrades cleanly on Windows 10, older SKUs, or Remote Desktop sessions. Guard
`window.Content` with pattern matching.

```csharp
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

internal static class BackdropSelector
{
    internal static void ApplyBestBackdrop(Window window)
    {
        if (MicaController.IsSupported())
        {
            window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
            return;
        }

        if (DesktopAcrylicController.IsSupported())
        {
            window.SystemBackdrop = new DesktopAcrylicBackdrop();
            return;
        }

        if (window.Content is FrameworkElement root)
            root.RequestedTheme = ElementTheme.Default;
    }
}
```

## 5. Accessibility, Theming & Globalization (`x:Uid`)

```xml
<Button x:Uid="SaveOrderButton"
        AutomationProperties.AutomationId="Orders_SaveButton"
        AutomationProperties.Name="Save order"
        Style="{StaticResource AccentButtonStyle}"
        Background="{ThemeResource AccentFillColorDefaultBrush}"
        Command="{x:Bind ViewModel.SaveCommand}" />
```

- Set `AutomationProperties.AutomationId` on every interactive control
  (`Button`, `TextBox`, `ComboBox`, `ToggleSwitch`, `ListView`,
  `NavigationViewItem`) and `AutomationProperties.Name` on icon-only buttons.
- Use semantic controls -- never wire click handlers onto plain `Border` or
  `TextBlock` elements.
- Use `{ThemeResource}` for brushes, `{StaticResource}` for styles
  (`TitleTextBlockStyle`, `BodyTextBlockStyle`), and a 4 px spacing grid
  (`4, 8, 12, 16, 24, 32`).
- Localize via `Strings/en-us/Resources.resw` with `x:Uid` in XAML and
  `ResourceLoader` in C# (not `.resx`).

## 6. Anti-Pattern Diffs & Quick Triage

```diff
- var groups = root!.Groups;
- var combined = context.CompilationProvider.Combine(additionalFiles);
+ if (root.TryGetProperty("groups", out var groups) && groups.ValueKind == JsonValueKind.Array)
+     count = groups.GetArrayLength();
+ // Use context.AdditionalTextsProvider only.
```

```diff
- private static uint classidcounter;
- nuint id = classidcounter++;
+ private static int s_classIdCounter;
+ nuint id = (nuint)Interlocked.Increment(ref s_classIdCounter);
```

| Symptom / Diagnostic | Root Cause | Fix |
| --- | --- | --- |
| `WUI0xxx` warning | Legacy UWP API (`Window.Current`, `CoreDispatcher`) | Use `DispatcherQueue` & `Window` instance |
| `WUI3xxx` warning | Legacy field `[ObservableProperty]` | Convert to C# 13/14 `partial` property |
| `WinUIEx1003` error | `Frame.Navigate(typeof(NonPage))` | Target a `Microsoft.UI.Xaml.Controls.Page` subclass |
| Invisible text in Dark/HighContrast | Hardcoded hex brush | Replace with `{ThemeResource ...Brush}` |
| Nested `{x:Bind}` crashes | Nullable path without `FallbackValue` | Flatten VM property or add `FallbackValue` |
| Generator runs on every keystroke | Combined `CompilationProvider` | Depend on `AdditionalTextsProvider` only |
| `Unsafe` cast crash on backdrop fallback | Direct `(FrameworkElement)window.Content` | Use `if (window.Content is FrameworkElement root)` |
