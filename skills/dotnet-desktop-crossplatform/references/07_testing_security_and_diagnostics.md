# Testing, Desktop Security, Threading & Master Diagnostics

## Contents

- [1. Layered Desktop Testing Pyramid](#1-layered-desktop-testing-pyramid)
- [2. `FlaUI.UIA3` Smoke Wrapper with `CloseTimeout`](#2-flauiuia3-smoke-wrapper-with-closetimeout)
- [3. Desktop Secret Hygiene (DPAPI, Keychain, `libsecret`)](#3-desktop-secret-hygiene-dpapi-keychain-libsecret)
- [4. Deadlock-Free Threading and Win32 Handle Hygiene](#4-deadlock-free-threading-and-win32-handle-hygiene)
- [5. Master Diagnostics and Anti-Pattern Triage Table](#5-master-diagnostics-and-anti-pattern-triage-table)

## 1. Layered Desktop Testing Pyramid

Keep 80%+ of desktop verification in fast, deterministic unit and headless UI
layers; reserve real-OS UI automation strictly for high-value smoke flows:

| Layer | Recommended Tooling | Speed | Coverage Focus |
| --- | --- | --- | --- |
| **Unit / ViewModel** | `TUnit` / `xUnit v3` + `FakeTimeProvider` + `AwesomeAssertions` | Milliseconds | Commands, validation, `R3` / `DynamicData` pipelines, state transitions |
| **Headless UI** | `Avalonia.Headless.XUnit` / `Terminal.Gui` `ITimeProvider` | Fast (no display) | AXAML compiled bindings, layout, keystrokes, focus, dialog flows |
| **End-to-End UIA3** | `FlaUI.UIA3` (Windows desktop runner) | Slow (real window) | Launch smoke flows, `AutomationId`, High Contrast, packaged installer |

General testing rules:

- Locate UI elements via stable **`AutomationId`** / accessible names -- never
  fragile pixel coordinates or localized display labels.
- Replace `Thread.Sleep` and `Task.Delay` with `FakeTimeProvider.Advance(...)`
  in VM/headless tests or bounded `Retry.WhileNull(...)` in `FlaUI`.
- Run `ObservableTracker.EnableTracking = true` (when using `R3`) and close all
  headless windows in `finally` blocks to verify zero lingering leaks or hung
  dispatchers.

## 2. `FlaUI.UIA3` Smoke Wrapper with `CloseTimeout`

Always assign an explicit **`CloseTimeout`** and dispose both `UIA3Automation`
and `Application` deterministically so failed assertions never leave zombie
desktop windows running on CI agents:

```csharp
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;

internal sealed class DesktopSmokeSession : IDisposable
{
    private readonly Application _app;
    private readonly UIA3Automation _automation;

    internal DesktopSmokeSession(string executablePath)
    {
        _app = Application.Launch(executablePath);
        _app.CloseTimeout = TimeSpan.FromSeconds(5);
        _automation = new UIA3Automation();
    }

    internal Window WaitMainWindow(TimeSpan timeout) =>
        _app.GetMainWindow(_automation, timeout)
            ?? throw new TimeoutException("Main window did not appear in time.");

    public void Dispose()
    {
        _automation.Dispose();
        _app.Dispose();
    }
}
```

## 3. Desktop Secret Hygiene (DPAPI, Keychain, `libsecret`)

Desktop installers and binaries are **publicly inspectable** via IL
decompilation, string scans, and memory dumps. Never embed OAuth `ClientSecret`
values, backend signing keys, or database passwords in client assemblies or
`appsettings.json`.

- **Authentication**: Use **Authorization Code + PKCE** as a public client.
- **Windows**: `ProtectedData.Protect(..., DataProtectionScope.CurrentUser)`
  (DPAPI) or Windows Credential Locker.
- **macOS**: Keychain Services (or MAUI `ISecureStorage`).
- **Linux**: Secret Service API (`libsecret`) / user keyring.
- **Memory scrubbing**: Wipe temporary plaintext secret byte arrays inside
  `finally` using `CryptographicOperations.ZeroMemory`.
- **Telemetry / logs**: Never log bearer tokens, refresh tokens, cookies, or
  `Authorization` headers.

```csharp
using System.Security.Cryptography;

internal static class WindowsUserSecretBox
{
    internal static byte[] ProtectForCurrentUser(ReadOnlySpan<byte> plaintext)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Use Keychain (macOS) or libsecret (Linux).");
        }

        byte[] copy = plaintext.ToArray();
        try
        {
            return ProtectedData.Protect(copy, optionalEntropy: null, DataProtectionScope.CurrentUser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(copy);
        }
    }
}
```

## 4. Deadlock-Free Threading and Win32 Handle Hygiene

- **No sync-over-async on UI threads**: Calling `.Result` or `.Wait()` on a
  `Task` whose continuation requires the captured UI `SynchronizationContext`
  causes an immediate deadlock. Use `async` / `await` end-to-end,
  `.ConfigureAwait(false)` in non-UI services, and
  `JoinableTaskFactory.SwitchToMainThreadAsync(ct)` in libraries shared between
  UI and background callers.
- **No non-event-handler `async void`**: Unhandled exceptions in `async void`
  crash the entire desktop process. Return `Task` / `ValueTask` or bind
  `IAsyncRelayCommand`.
- **Win32 handle ownership**: Wrap `HICON`, `HBITMAP`, and native handles in
  `SafeHandle` derivatives calling `DestroyIcon` / `DeleteObject` inside
  `ReleaseHandle()`. For Native AOT Win32 subclassing, prefer
  `[UnmanagedCallersOnly]` with explicitly tracked `GCHandle` cleanup rather
  than unrooted managed delegates.
- **DPI awareness**: On Windows manifests, declare `PerMonitorV2` rather than
  legacy `SystemAware` or `SetProcessDPIAware()`.

## 5. Master Diagnostics and Anti-Pattern Triage Table

| Category | Anti-Pattern / Symptom (`[-]`) | Root Cause / Risk | Verified Fix (`[+]`) |
| --- | --- | --- | --- |
| **Threading** | UI freeze / instant deadlock | `.Result` or `.Wait()` on UI thread | `async`/`await` + `ConfigureAwait(false)` + `SwitchToMainThreadAsync` |
| **Threading** | Uncatchable process crash | Non-event-handler `async void` | Return `Task` / `ValueTask` or `[RelayCommand] async Task` |
| **AOT / DI** | Blank bindings after AOT publish | Missing `x:DataType` / `x:Bind` / `JsonSerializerContext` | Enable compiled bindings, `JsonSerializerContext`, `Pure.DI`, CI `IL2026`/`IL3050` |
| **DI Lifetime** | Conflicting `HttpClient` lifetime | `AddSingleton` before `AddHttpClient` | Call `AddHttpClient<TIface, TImpl>` once with `https://` base address |
| **DI / AOT** | Trimmer warnings on startup | Reflection namespace DI scans | Register explicitly or use compile-time `Pure.DI` |
| **Avalonia** | Memory leak on theme switching | Missing event detach in `OnApplyTemplate` | Detach old template part + detach in `OnDetachedFromVisualTree` |
| **Avalonia** | Unmaintained grid dependency | Archived legacy `TreeDataGrid` | Use `Ursa.Avalonia` (MIT) or virtualized `ItemsRepeater` / `ListBox` |
| **Uno MVUX** | UI misses list updates / thread race | Mutating shared `List<T>` inside `IFeed<T>` | Emit fresh `ImmutableArray<T>` via `UpdateMessageAsync` |
| **MAUI** | DevTools exposed in Release | Unconditional `AddBlazorWebViewDeveloperTools()` | Gate strictly inside `#if DEBUG` |
| **MAUI** | Multi-window interop corruption / GDI leak | Global `static IntPtr Hwnd`, leaked `HICON` | Per-window `WindowNative.GetWindowHandle` + `SafeHandle` `DestroyIcon` |
| **MVVM / Rx** | ViewModel leaks after tab close | `StrongReferenceMessenger` / constructor `.Subscribe` | `WeakReferenceMessenger` + `UnregisterAll` / `WhenActivated` + `.DisposeWith` |
| **R3 / Null** | `null!` copied into ViewModel helpers | Upstream `[CallerMemberName] string? = null!` | Use non-null `[CallerMemberName] string name = ""` and `UseRequired = true` |
| **Collections** | UI stalls during burst updates | `ObservableCollection.Add` in tight loop | `DynamicData` `SourceCache.Edit(...)` + `ObserveOn` + virtualization |
| **AvalonEdit** | Scroll GC spikes / UI freeze | Unfrozen `Brush`/`Pen`, looping `Document.Lines` | Freeze brushes/pens, iterate `TextView.VisualLines`, subtract `VerticalOffset` |
| **AvalonDock** | Orphaned blank tabs on restart | Random `ContentId` or missing callback cancel | Stable `ContentId` strings + `args.Cancel = true` for unknown panes |
| **WebView** | Exposed file/media/DevTools surface | Default permissive `PhotinoWindow` flags | Explicitly disable unused flags, allowlist origins, cap JS payloads |
| **Updates** | Weak checksum downgrade | Missing `SHA256` in `Velopack` manifest (`SHA-1` fallback) | Fail closed if `SHA256` empty + HTTPS + Authenticode / notarization |
| **IPC** | Local privilege / CSRF exposure | Unauthenticated TCP `127.0.0.1:<port>` | `NamedPipe*Stream` (`CurrentUserOnly`) or UDS `0600` + bounded frames |
| **Secrets** | Extracted API keys via decompilation | Hardcoded `ClientSecret` / plaintext `Preferences` | PKCE public client + DPAPI / Keychain / `libsecret` / `ISecureStorage` |
| **UI Tests** | Zombie CI windows / flaky delays | Missing `CloseTimeout` / `Thread.Sleep` | Set `CloseTimeout`, dispose `UIA3Automation`, use `AutomationId` + `FakeTimeProvider` |
