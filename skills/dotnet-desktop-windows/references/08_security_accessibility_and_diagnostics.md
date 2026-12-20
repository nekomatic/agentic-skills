# Security, IPC, Updates, Accessibility, Testing & Diagnostics

Cross-cutting Windows desktop hardening reference for `.NET 8--10`: WebView and
`PhotinoWindow` least privilege, local secrets and SQLite safety,
`CurrentUserOnly` Named Pipe IPC, `Velopack` `SHA-256` integrity (blocking
`SHA-1` fallback), Win32 handle lifecycle, WCAG `4.5:1` HighContrast, desktop
testing pyramid, and diagnostic quick-reference table.

## Contents

- [1. WebView & `PhotinoWindow` Least-Privilege Hardening](#1-webview--photinowindow-least-privilege-hardening)
- [2. Local Secrets, `SqliteConnectionStringBuilder` & Typed `HttpClient`](#2-local-secrets-sqliteconnectionstringbuilder--typed-httpclient)
- [3. Single-Instance IPC (`PipeOptions.CurrentUserOnly`)](#3-single-instance-ipc-pipeoptionscurrentuseronly)
- [4. `Velopack` Auto-Updates & `SHA-1` Fallback Mitigation](#4-velopack-auto-updates--sha-1-fallback-mitigation)
- [5. Win32 Handle, Icon & Version-Check Safety](#5-win32-handle-icon--version-check-safety)
- [6. Accessibility, Testing Pyramid & Diagnostic Quick Reference](#6-accessibility-testing-pyramid--diagnostic-quick-reference)

## 1. WebView & `PhotinoWindow` Least-Privilege Hardening

- Gate `AddBlazorWebViewDeveloperTools` strictly inside `#if DEBUG` in both WPF
  and WinForms hybrid hosts.
- When embedding a lightweight `PhotinoWindow` shell, upstream defaults leave
  dangerous flags **enabled** (`DevToolsEnabled`, `GrantBrowserPermissions`,
  `FileSystemAccessEnabled`, `JavascriptClipboardAccessEnabled`,
  `MediaStreamEnabled`, `MediaAutoplayEnabled`). Explicitly disable all unused
  capabilities in release builds:

```csharp
internal static PhotinoWindow CreateHardenedShell(string title, string validatedLocalEntry) =>
    new PhotinoWindow()
        .SetTitle(title)
        .SetDevToolsEnabled(false)
        .SetGrantBrowserPermissions(false)
        .SetFileSystemAccessEnabled(false)
        .SetJavascriptClipboardAccessEnabled(false)
        .SetMediaAutoplayEnabled(false)
        .SetContextMenuEnabled(false)
        .Load(validatedLocalEntry);
```

- Validate every JS -> C# bridge message schema and origin strictly.
- Allowlist `https://` before invoking `Process.Start` with
  `UseShellExecute = true` (blocks `file://` and custom-scheme hijacks).

## 2. Local Secrets, `SqliteConnectionStringBuilder` & Typed `HttpClient`

- **Secrets**: Never hardcode API keys, OAuth client secrets, or database keys
  in binaries, `appsettings.json`, or Jot JSON. Store secrets in
  `PasswordVault`, `DataProtectionProvider("LOCAL=user")`, or Windows DPAPI
  (`ProtectedData`).
- **SQLite paths**: Build connection strings via `SqliteConnectionStringBuilder`
  -- never interpolate `$"Data Source='{path}'"`:

```csharp
using Microsoft.Data.Sqlite;

internal static string BuildSqliteConnectionString(string databasePath) =>
    new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Cache = SqliteCacheMode.Shared
    }.ToString();
```

- **Typed `HttpClient`**: Register each typed client **once** via
  `services.AddHttpClient<TInterface, TImpl>(...)` (never duplicate with a
  preceding `AddSingleton<TInterface, TImpl>`), and restrict outbound URLs to
  `https://` schemes.

## 3. Single-Instance IPC (`PipeOptions.CurrentUserOnly`)

Never open an unauthenticated `127.0.0.1` TCP listener for single-instance
activation or local IPC. Use Windows **Named Pipes** restricted with
`PipeOptions.CurrentUserOnly`, bounded frame sizes, and `ArrayPool<byte>.Shared`
for length headers:

```csharp
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipes;

internal sealed class ActivationPipeClient
{
    private const int MaxPayloadBytes = 64 * 1024;

    internal async Task<bool> TrySendAsync(
        string pipeName,
        ReadOnlyMemory<byte> payloadUtf8,
        CancellationToken ct)
    {
        if (payloadUtf8.Length > MaxPayloadBytes)
            throw new ArgumentOutOfRangeException(nameof(payloadUtf8), "Activation payload exceeds limit.");

        await using var client = new NamedPipeClientStream(
            ".",
            pipeName,
            PipeDirection.Out,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        try
        {
            await client.ConnectAsync(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return false;
        }

        byte[] header = ArrayPool<byte>.Shared.Rent(4);
        try
        {
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0, 4), payloadUtf8.Length);
            await client.WriteAsync(header.AsMemory(0, 4), ct).ConfigureAwait(false);
            await client.WriteAsync(payloadUtf8, ct).ConfigureAwait(false);
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(header);
        }
    }
}
```

## 4. `Velopack` Auto-Updates & `SHA-1` Fallback Mitigation

When shipping unpackaged Windows apps with `Velopack`, `UpdateManager` offers
a global update mutex (`AcquireUpdateLock`), `.partial` staging, and throttled
progress callbacks. However, legacy `VerifyPackageChecksumAsync` logic falls
back to **`SHA-1`** if `SHA256` is omitted from the release manifest.

Mandatory release rules:
1. Publish **SHA-256** checksums on every release manifest entry; reject
   manifests missing `SHA-256`.
2. Verify digests using constant-time comparison
   (`CryptographicOperations.FixedTimeEquals`).
3. Serve update feeds strictly over **HTTPS** with verified TLS certificates.
4. Code-sign every executable and installer with **Authenticode** (EV or
   Trusted Signing).

```csharp
using System.Security.Cryptography;

internal static class PackageIntegrityVerifier
{
    internal static bool VerifySha256(ReadOnlySpan<byte> packageBytes, ReadOnlySpan<byte> expectedSha256)
    {
        if (expectedSha256.Length != SHA256.HashSizeInBytes)
            return false;

        Span<byte> actual = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(packageBytes, actual);
        return CryptographicOperations.FixedTimeEquals(actual, expectedSha256);
    }
}
```

## 5. Win32 Handle, Icon & Version-Check Safety

- Never store a window handle in a global `static IntPtr Hwnd`. Fetch per
  instance via `WindowNative.GetWindowHandle(window)` (WinUI 3) or
  `new WindowInteropHelper(window).Handle` (WPF) or `form.Handle` (WinForms).
- Check `LoadImage` return values for `IntPtr.Zero`, wrap `HICON` / subclass
  handles in `SafeHandle` or `IDisposable`, and call `DestroyIcon` on teardown.
- Use `OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)` instead of
  splitting `RuntimeInformation.OSDescription`.
- Protect Win32 subclass ID counters with `Interlocked.Increment`.

## 6. Accessibility, Testing Pyramid & Diagnostic Quick Reference

### Accessibility & DPI

- Declare `PerMonitorV2` in `.csproj` or `app.manifest` (never `SystemAware`).
- Maintain WCAG `>= 4.5:1` contrast for normal text (`3:1` large text / UI
  components), raising dimmed opacity to `1.0` under `HighContrast`.
- Assign stable `AutomationProperties.AutomationId` (WPF/WinUI 3) or
  `AccessibleName` + `Name` (WinForms) on every interactive control.

### Desktop Testing Pyramid

| Layer | Tooling | Verification Focus |
| --- | --- | --- |
| **~80% Unit Tests** | `TUnit` / `xUnit v3` + `FakeTimeProvider` | ViewModel state, commands, validation, cancellation, zero UI thread |
| **~15% Persistence / Service** | Temp-dir `Tracker` / pipe integration | Jot round-trips, `SqliteConnectionStringBuilder`, `VerifySha256` |
| **~5% Windows UIA3 E2E** | `FlaUI` (`FlaUI.UIA3`) | `AutomationId` smoke journeys, DPI/HighContrast sanity, clean shutdown |

Always set bounded `app.CloseTimeout` and dispose `Application` and
`UIA3Automation` with `using` so failed CI runs never leave zombie windows:

```csharp
internal static class UiSmokeRunner
{
    internal static void WithLaunchedApp(string exePath, Action<Application, UIA3Automation> test)
    {
        using var app = Application.Launch(exePath);
        app.CloseTimeout = TimeSpan.FromSeconds(5);
        using var automation = new UIA3Automation();
        try
        {
            test(app, automation);
        }
        finally
        {
            app.Close();
        }
    }
}
```

### Diagnostic Quick-Reference Table

| ID | Stack | Meaning / Required Fix |
| --- | --- | --- |
| `WPF0001` | WPF (`.NET 9`) | Experimental Fluent `ThemeMode` API; scope suppression narrowly to entry project |
| `WFO5001` | WinForms (`.NET 9`) | Experimental `Application.SetColorMode`; scope narrowly to entry project |
| `WFO5002` | WinForms (`.NET 9`) | Experimental `Form.ShowDialogAsync`; gate `#if NET9_0_OR_GREATER` if multi-targeting |
| `WUI0xxx` | WinUI 3 | Legacy UWP API (`Window.Current`, `CoreDispatcher`, `GetForCurrentView`) |
| `WUI1xxx` | WinUI 3 | UWP to Windows App SDK migration mapping hint |
| `WUI2xxx` | WinUI 3 | XAML/layout/binding/missing `AutomationId` pitfall |
| `WUI3xxx` | WinUI 3 | Migrate field `[ObservableProperty]` to C# 13/14 `partial` property |
| `WUI4xxx` | WinUI 3 | Uninitialized `WebView2` or removed ONNX Runtime GenAI API |
| `WinUIEx1003` | WinUI 3 | `Frame.Navigate(typeof(...))` target is not a `Page` subclass |
| `VSTHRD002` | All | Avoid synchronous `.Result` / `.Wait` on UI thread |
| `VSTHRD100` | All | Avoid `async void` outside genuine UI event handlers |
| `VSTHRD110` | All | Observe returned `Task` results |
| `DUI001`--`DUI008` | Static gates | Threading, `null!`, `Photino`, `SHA-1`/DPI, leaks, reflection DI/cache bust, mutable DTO, `public` leakage |
