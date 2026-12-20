# .NET MAUI Desktop & Blazor Hybrid (.NET 8--10)

## Contents

- [1. Desktop Windowing and Platform-Scoped DI](#1-desktop-windowing-and-platform-scoped-di)
- [2. `BlazorWebView` Hybrid Hosting and Safe JS Interop](#2-blazorwebview-hybrid-hosting-and-safe-js-interop)
- [3. `#if DEBUG` DevTools Gating and Single `AddHttpClient`](#3-if-debug-devtools-gating-and-single-addhttpclient)
- [4. Local Secrets and `ISecureStorage`](#4-local-secrets-and-isecurestorage)
- [5. Native Interop, Per-Window `HWND`, and `DestroyIcon` Disposal](#5-native-interop-per-window-hwnd-and-destroyicon-disposal)
- [6. `.NET 10` Migration and Hardening Checklist](#6-net-10-migration-and-hardening-checklist)

## 1. Desktop Windowing and Platform-Scoped DI

Target `net8.0`/`net9.0`/`net10.0` Windows (`net10.0-windows10.0.19041.0`) and
Mac Catalyst (`net10.0-maccatalyst`). **`.NET MAUI` has no official Linux
desktop head in `.NET 8--10`**; choose Avalonia UI or Uno Platform Skia Desktop
when Linux is required.

Isolate OS-specific services (tray icons, native notifications, window chrome)
behind narrow interfaces registered strictly inside `#if WINDOWS` /
`#elif MACCATALYST` blocks with `internal sealed` implementations:

```csharp
using Microsoft.Maui.LifecycleEvents;

internal interface ITrayController
{
    void SetTooltip(string text);
}

internal static class DesktopHostConfig
{
    internal static MauiAppBuilder ConfigureDesktopPlatform(this MauiAppBuilder builder)
    {
        builder.ConfigureLifecycleEvents(events =>
        {
#if WINDOWS
            events.AddWindows(windows => windows
                .OnWindowCreated(window =>
                {
                    window.ExtendsContentIntoTitleBar = true;
                }));
#endif
        });

#if WINDOWS
        builder.Services.AddSingleton<ITrayController, WindowsTrayController>();
#elif MACCATALYST
        builder.Services.AddSingleton<ITrayController, MacTrayController>();
#endif
        return builder;
    }
}
```

Create secondary windows via `Application.Current?.OpenWindow(new Window(page))`
and never store a single global `static Window` or `static IntPtr Hwnd`. Avoid
injecting scoped services into singleton tray/notification controllers.

## 2. `BlazorWebView` Hybrid Hosting and Safe JS Interop

`BlazorWebView` runs Razor components directly inside the native `.NET` process
(no WebAssembly runtime) and talks to the OS WebView over a local bridge. Share
UI across Web and Desktop via a Razor Class Library (RCL) while keeping native
device integrations behind DI interfaces.

```csharp
internal static class HybridUiSetup
{
    internal static void Configure(IServiceCollection services)
    {
        services.AddMauiBlazorWebView();
#if DEBUG
        services.AddBlazorWebViewDeveloperTools();
#endif
    }
}
```

### Trust Boundary at JS <-> C# Interop

Treat **every** `[JSInvokable]` parameter arriving from the WebView as untrusted
input, even when loading bundled `wwwroot/index.html` assets (XSS or embedded
third-party scripts can invoke exposed callbacks):

- Validate requested file paths against an allowlisted app directory (reject
  `..` traversal segments, rooted escapes, and unexpected symlinks).
- Bound incoming string and byte payload sizes before copying or deserializing.
- Never expose arbitrary shell execution, raw SQL execution, or unrestricted
  HTTP proxy methods to JavaScript.
- Never load mutable remote HTTP origins inside a privileged `BlazorWebView`,
  and never pass untrusted HTML into `MarkupString`.
- On `.NET <= 10`, MAUI Mac Catalyst supports opt-in Native AOT, but
  `BlazorWebView` JS interop requires testing Release trimmed builds early for
  `IL2026` / `IL3050` regressions.

## 3. `#if DEBUG` DevTools Gating and Single `AddHttpClient`

Two common sample defects frequently slip into production apps:

1. Calling `AddBlazorWebViewDeveloperTools()` unconditionally outside `#if DEBUG`.
2. Calling `AddSingleton<IWeatherApi, WeatherApiClient>()` immediately before
   `AddHttpClient<IWeatherApi, WeatherApiClient>(...)`, creating conflicting
   service lifetimes. Typed `HttpClient` services must be registered **once**
   via `AddHttpClient`.
3. Permitting plaintext `http://` fallbacks (such as `https+http://` schemes) on
   production endpoints or swallowing HTTP exceptions into `Debug.WriteLine` and
   returning an empty list.

Return explicit typed outcomes (`ApiOutcome<T>`) and forward
`CancellationToken`:

```csharp
using System.Net.Http.Json;

internal sealed record ForecastItem(DateOnly Date, int TemperatureC, string Summary);

internal interface IWeatherApi
{
    Task<ApiOutcome<IReadOnlyList<ForecastItem>>> GetForecastAsync(CancellationToken ct);
}

internal abstract record ApiOutcome<T>
{
    internal sealed record Ok(T Value) : ApiOutcome<T>;
    internal sealed record Failed(int StatusCode, string Message) : ApiOutcome<T>;
}

internal sealed class WeatherApiClient(HttpClient http) : IWeatherApi
{
    public async Task<ApiOutcome<IReadOnlyList<ForecastItem>>> GetForecastAsync(CancellationToken ct)
    {
        try
        {
            using var resp = await http.GetAsync("/v1/forecast", ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new ApiOutcome<IReadOnlyList<ForecastItem>>.Failed(
                    (int)resp.StatusCode,
                    "Request failed.");
            }

            var items = await resp.Content
                .ReadFromJsonAsync<IReadOnlyList<ForecastItem>>(ct)
                .ConfigureAwait(false) ?? [];
            return new ApiOutcome<IReadOnlyList<ForecastItem>>.Ok(items);
        }
        catch (HttpRequestException)
        {
            return new ApiOutcome<IReadOnlyList<ForecastItem>>.Failed(0, "Network unavailable.");
        }
    }
}
```

## 4. Local Secrets and `ISecureStorage`

Never store bearer tokens, refresh tokens, or API secrets in plaintext
`Preferences`, SQLite tables, or embedded `appsettings.json`. Use MAUI's
`ISecureStorage` (backed by Windows DPAPI / Credential Locker and macOS
Keychain):

```csharp
using Microsoft.Maui.Storage;

internal sealed class TokenStore(ISecureStorage secureStorage)
{
    private const string RefreshTokenKey = "auth.refresh_token";

    internal Task SaveRefreshTokenAsync(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return secureStorage.SetAsync(RefreshTokenKey, token);
    }

    internal async Task<string> ReadRefreshTokenOrEmptyAsync() =>
        await secureStorage.GetAsync(RefreshTokenKey).ConfigureAwait(false) ?? string.Empty;

    internal void Clear() => secureStorage.Remove(RefreshTokenKey);
}
```

- Authenticate desktop users as public clients with **Authorization Code + PKCE**
  (zero embedded `ClientSecret`).
- Wipe temporary secret byte arrays via `CryptographicOperations.ZeroMemory`
  inside `finally` blocks.
- Keep tokens, cookies, and `Authorization` headers out of `ILogger` and crash
  reports.

## 5. Native Interop, Per-Window `HWND`, and `DestroyIcon` Disposal

Never cache a single `public static IntPtr Hwnd { get; set; }`; it silently
overwrites when a second window opens. Resolve handles per `Window` instance:

```csharp
#if WINDOWS
using Microsoft.Maui.Controls;
using WinRT.Interop;

internal static class WindowHandleHelper
{
    internal static bool TryGetHwnd(Window window, out nint hwnd)
    {
        if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
        {
            hwnd = WindowNative.GetWindowHandle(nativeWindow);
            return hwnd != 0;
        }

        hwnd = 0;
        return false;
    }
}
#endif
```

Wrap unmanaged Win32 `HICON` handles allocated via `LoadImage` in a
`SafeHandleZeroOrMinusOneIsInvalid` derivative using source-generated
`[LibraryImport]` so `DestroyIcon` executes deterministically even across
exceptions:

```csharp
#if WINDOWS
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed partial class SafeIconHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeIconHandle() : base(ownsHandle: true) { }

    protected override bool ReleaseHandle() => DestroyIcon(handle);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint hIcon);
}
#endif
```

Replace mutable `public Action ClickHandler { get; set; } = null!;` callback
fields on tray services with constructor-injected delegates or events paired
with `IDisposable` cleanup on shutdown.

## 6. `.NET 10` Migration and Hardening Checklist

| Issue (`[-]`) | Fix (`[+]`) |
| --- | --- |
| Legacy `ListView` / `TableView` on `.NET 10` | Replace with virtualized `CollectionView` + `x:DataType` |
| Unconditional `AddBlazorWebViewDeveloperTools()` | Wrap strictly in `#if DEBUG` |
| `AddSingleton` before `AddHttpClient` | Register typed client once via `AddHttpClient` with `https://` |
| Static global `Hwnd` + leaked `HICON` | Per-window `TryGetHwnd` + `SafeIconHandle` calling `DestroyIcon` |
| Swallowed HTTP exception returning empty array | Return typed `ApiOutcome<T>.Failed` so UI shows retry state |
| Post-`.NET 10` preview sample folders | Cap strictly to `net8.0`--`net10.0` TFMs |
