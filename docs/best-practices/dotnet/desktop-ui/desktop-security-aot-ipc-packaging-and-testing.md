# Desktop Security, Native AOT, IPC, Packaging & Testing (.NET 8--10)

- **Domain**: `desktop-ui` (13th Stage 3 Domain)
- **Target Scope**: Strictly **`.NET 8`, `.NET 9`, and `.NET 10`** (C# `12 / 13 / 14`; post-.NET 10 previews explicitly excluded)
- **Side**: Desktop Client (Windows / macOS / Linux), Local IPC, Build/Packaging Tooling, Test Harnesses
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability/AOT, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-014/01`, `INV-014/02`, `INV-014/03`, `INV-014/04`
- **License Hygiene**: MIT/Apache-2.0 distilled patterns only; all C# snippets are original minimal illustrations. Zero verbatim copy from proprietary `unoplatform/studio`.

---

## 1. Context & When to Apply

Apply this document when shipping, hardening, packaging, auto-updating, or testing `.NET 8/9/10` desktop applications built with Avalonia UI, Uno Platform (Skia Desktop), .NET MAUI Desktop / Blazor Hybrid, WPF, WinUI 3 (Windows App SDK), WinForms, `Photino.NET`, or `Terminal.Gui` v2.

Key cross-cutting boundaries:
- **Native AOT & Trimming**: Supported today on Avalonia, Uno Skia Desktop, and WinUI 3 (`Windows App SDK 1.6+` + `CsWinRT 2.1.1+`); **NOT supported** on WPF or WinForms in `.NET <= 10`.
- **Mandatory C# Hygiene in Recommended Code**:
  1. Zero unflagged `null!`, `default!`, or `!.` (use `Result<T, E>`, `Option<T>`, `Try*`, `required init`, or `[]`).
  2. Immutable DTOs, messages, and options (`sealed record`, `readonly record struct`, `required init`, `IReadOnlyList<T>`).
  3. Zero-copy buffers (`ReadOnlySpan<byte>`, `Span<byte>`, `ArrayPool<byte>.Shared`, `PipeReader`) on IPC, hashing, and serialization paths.
  4. `internal sealed` by default for services, helpers, IPC hosts, DTOs, and test harnesses; reserve `public` strictly for exported contracts, XAML/`CsWinRT`-instantiated `Window`/`UserControl` types, and Roslyn `[DiagnosticAnalyzer]`/`[Generator]` entry classes.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Native AOT-first serialization, SQL & analyzer guardrails | Eliminates runtime reflection, speeds cold start, catches invalid `Frame.Navigate` at build time | `INV-014/01` P03, `INV-014/02` P11 |
| `BP-02` | `[+]` | Hardened WebView/Blazor Hybrid DI & OS-backed secret storage | Removes DevTools/scheme-downgrade exposure, duplicate DI lifetimes, and binary-embedded secrets | `INV-014/01` P12, `INV-014/02` P13 |
| `BP-03` | `[+]` | Single-instance activation & ACL-protected Named Pipe/UDS IPC | Prevents local privilege escalation, unauthenticated localhost TCP, and buffer-copy/OOM hazards | `INV-014/01` P04, `INV-014/02` P13 |
| `BP-04` | `[+]` | High-DPI `PerMonitorV2`, system theming & WCAG 4.5:1 HighContrast | Ensures crisp multi-monitor rendering, readable contrast, and deterministic UIA `AutomationId` hooks | `INV-014/02` P04, P05, P12 |
| `BP-05` | `[+]` | Signed auto-updates enforcing HTTPS + SHA-256 + Authenticode | Prevents MITM/tampering, partial-update corruption, and multi-process update races | `INV-014/03` P17 |
| `BP-06` | `[+]` | Layered desktop testing pyramid (`Headless`, `FlaUI`, `ITimeProvider`) | Fast deterministic CI tests without display servers plus bounded UIA3 smoke coverage | `INV-014/01` P05, `INV-014/02` P15, `INV-014/03` P18 |
| `CP-01` | `[ ]` | Source-generated navigation & AOT Win32 subclassing (`GCHandleType.Weak`) | Valid when needing zero-reflection WinUI navigation or Win32 message hooks without GC pinning | `INV-014/02` P08, P10 |
| `CP-02` | `[ ]` | Packaged MSIX vs. unpackaged single-file + external updater | Trade-off between Windows package identity/Store updates and portable cross-version `Velopack` rollout | `INV-014/02` P09 |
| `CP-03` | `[ ]` | Framework-scoped Native AOT boundaries (`.NET <= 10`) | Opt into AOT only on supported heads; avoid unsupported `<PublishAot>true</PublishAot>` on WPF/WinForms | `INV-014/01` P06, `INV-014/02` |
| `AP-01` | `[-]` | Permissive `PhotinoWindow` default WebView capabilities | Exposes DevTools, filesystem, clipboard, media, and browser permissions to WebView XSS/untrusted content | `INV-014/02` P13 |
| `AP-02` | `[-]` | `Velopack` `SHA1` checksum fallback & unsigned update feeds | Weak hash collision risk if feed omits `SHA256`; breaks supply-chain update integrity | `INV-014/03` P17 |
| `AP-03` | `[-]` | Static `Hwnd`, missing `DestroyIcon`/`IDisposable` & `OSDescription.Split` | Breaks multi-window apps, leaks GDI handles permanently, and crashes on OS string drift | `INV-014/01` P14, `INV-014/02` P14 |
| `AP-04` | `[-]` | Legacy `SystemAware` DPI & unauthenticated localhost TCP IPC | Produces blurry multi-monitor scaling and exposes local desktop commands to any local process | `INV-014/02` P12 |
| `AP-05` | `[-]` | Cache-busting `CompilationProvider` generators & `null!` in app/gen code | Re-runs generators on every unrelated keystroke and masks startup/null-reference bugs | `INV-014/01` P02, `INV-014/02` P08 |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Native AOT-First Serialization, SQL & Roslyn Guardrails

- **Evidence**: `AvaloniaUI/Avalonia.Samples @ 662a89f` (`Helper/JsonContextHelper.cs` L16--L61, `Helper/DatabaseHelper.cs` L17--L58); `dotMorten/WinUIEx @ 57fa4bc` (`WinUIExFrameNavigateAnalyzer.cs` L8--L78).
- **Why Best Practice**: Pairs `System.Text.Json` `JsonSerializerContext`, `[module: DapperAot]`, `SqliteConnectionStringBuilder`, and compile-time Roslyn navigation analyzers (`WinUIEx1003`) to remove reflection, prevent SQL connection-string injection, and catch invalid page navigation at build time rather than runtime.
- **Why Not Alternatives**: Runtime reflection serialization (`JsonSerializer.Deserialize<T>`) breaks trimming/AOT and inflates cold-start time; string-interpolated `$"Data Source='{path}'"` breaks on quotes/special characters.
- **Original Minimal Snippet**:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

internal sealed record AppSettings(string Theme, int MaxRecentFiles);

[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppJsonContext : JsonSerializerContext;

internal static class LocalStoreConfig
{
    internal static string BuildSqliteConnection(string dbPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dbPath);
        return new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(dbPath),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true
        }.ToString();
    }

    internal static AppSettings ParseSettings(ReadOnlySpan<byte> utf8Json) =>
        JsonSerializer.Deserialize(utf8Json, AppJsonContext.Default.AppSettings)
        ?? new AppSettings(Theme: "System", MaxRecentFiles: 10);
}
```

### `BP-02` `[+]`: Hardened WebView / Blazor Hybrid DI & OS-Backed Local Secrets

- **Evidence**: `dotnet/maui-samples @ a04fa61` (`SampleBlazorHybridApp/MauiProgram.cs` L9--L42, `Services/WeatherService.cs` L5--L29); `tryphotino/photino.NET @ 8ad4dd9` (`PhotinoWindow.NET.cs` L23--L48).
- **Why Best Practice**: Keeps `AddBlazorWebViewDeveloperTools()` strictly inside `#if DEBUG`, registers typed `HttpClient` services **once** (no redundant `AddSingleton`), enforces HTTPS-only endpoints (`AllowedSchemes = ["https"]`), validates JS-to-C# bridge message schemas/origins, and stores user tokens in OS key stores (Windows DPAPI / `ProtectedData`, macOS Keychain, Linux Secret Service / `IDataProtectionProvider`).
- **Why Not Alternatives**: Embedding API keys or OAuth client secrets inside desktop binaries is trivially reversible; registering both `AddSingleton` and `AddHttpClient` causes ambiguous lifetime behavior; `https+http://` permits unintended plaintext downgrade.
- **Original Minimal Snippet**:

```csharp
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;

internal sealed class LocalTokenVault
{
    internal byte[] ProtectForCurrentUser(ReadOnlySpan<byte> secretUtf8)
    {
        if (OperatingSystem.IsWindows())
        {
            return ProtectedData.Protect(
                secretUtf8.ToArray(),
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser);
        }

        // On macOS/Linux, delegate to Keychain / Secret Service adapter.
        throw new PlatformNotSupportedException("Configure OS keychain store for this platform.");
    }
}

internal static class HybridServiceRegistration
{
    internal static void RegisterApiClient(IServiceCollection services, Uri httpsBaseUri)
    {
        if (httpsBaseUri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Desktop API endpoint must use HTTPS.", nameof(httpsBaseUri));

        // Register ONCE via AddHttpClient (do not precede with AddSingleton).
        services.AddHttpClient<IWeatherApi, WeatherApiClient>(client =>
        {
            client.BaseAddress = httpsBaseUri;
            client.Timeout = TimeSpan.FromSeconds(15);
        });
    }
}
```

*(Note: `ProtectedData.Protect` takes `byte[]` on Windows; prefer clearing sensitive temporary buffers with `CryptographicOperations.ZeroMemory` immediately after use.)*

### `BP-03` `[+]`: Single-Instance Activation & ACL-Protected Local IPC

- **Evidence**: `AvaloniaUI/Avalonia.Samples @ 662a89f` (`TrayIcon/App.axaml.cs` L21--L63); `tryphotino/photino.NET @ 8ad4dd9` (trust-boundary hardening).
- **Why Best Practice**: Secondary launches forward activation arguments (e.g., deep links or file paths) to the running instance via a **Named Pipe** (Windows, `PipeOptions.CurrentUserOnly`) or **Unix Domain Socket** (macOS/Linux, `0600` permissions inside user runtime dir), using length-prefixed frames bounded by an explicit maximum byte count and `ArrayPool<byte>.Shared` buffers.
- **Why Not Alternatives**: Binding an unauthenticated `http://127.0.0.1:<port>` listener lets any local user or browser DNS-rebinding script invoke desktop commands.
- **Original Minimal Snippet**:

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
            throw new ArgumentOutOfRangeException(nameof(payloadUtf8), "Activation payload too large.");

        await using var client = new NamedPipeClientStream(
            serverName: ".",
            pipeName: pipeName,
            direction: PipeDirection.Out,
            options: PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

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

### `BP-04` `[+]`: High-DPI `PerMonitorV2`, Adaptive System Theming & WCAG 4.5:1 HighContrast

- **Evidence**: `microsoft/WPF-Samples @ 0cf3564` (`WPFGallery/App.xaml.cs` L165--L175); `lepoco/wpfui @ 35eae0e` (`FluentWindow.cs` L89--L92, L122--L125); `dotnet/samples @ 0548526` (`FlexGridShowcaseDemo/cs/Program.cs` L8--L15).
- **Why Best Practice**: Enables `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` (WinForms), `.NET 9/10` Fluent `ThemeMode="System"` (WPF) or `Application.SetColorMode(SystemColorMode.System)` (WinForms), deterministic `ApplicationThemeManager.Changed` unsubscription in `OnClosed`, dynamic `HighContrast` opacity (`1.0` vs `0.7`) to maintain WCAG `>= 4.5:1` legibility, and stable `AutomationId` values on interactive controls.
- **Why Not Alternatives**: Legacy `SystemAware` DPI blurs text/icons across mixed-DPI monitors; unsubscribed static theme events pin closed windows in memory permanently.
- **Original Minimal Snippet**:

```csharp
// WinForms (.NET 9/10) Program.cs entry:
// In .csproj: <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
internal static class DesktopBootstrap
{
    internal static double GetDeemphasizedOpacity(bool isHighContrast) =>
        isHighContrast ? 1.0 : 0.7; // Preserves >= 4.5:1 contrast in HighContrast mode.
}
```

### `BP-05` `[+]`: Signed Auto-Updates with Mandatory SHA-256 Over HTTPS & Authenticode

- **Evidence**: `velopack/velopack @ 4d64df3` (`src/lib-csharp/UpdateManager.cs` L231--L269, L494--L519).
- **Why Best Practice**: Leverages `Velopack`'s global update mutex (`AcquireUpdateLock()`), `.partial` staging, and throttled progress callbacks, while **requiring** HTTPS-only feeds, published `SHA256` checksums for every release artifact, and OS-level code signing (Windows Authenticode EV/Trusted Signing, macOS Developer ID + notarization).
- **Why Not Alternatives**: Unsigned binaries trigger OS SmartScreen/Gatekeeper warnings and permit silent binary tampering if a feed mirror is compromised.
- **Original Minimal Snippet**:

```csharp
using System.Security.Cryptography;

internal static class PackageIntegrityVerifier
{
    internal static bool VerifySha256(
        ReadOnlySpan<byte> packageBytes,
        ReadOnlySpan<byte> expectedSha256)
    {
        if (expectedSha256.Length != SHA256.HashSizeInBytes)
            return false;

        Span<byte> actual = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(packageBytes, actual);
        return CryptographicOperations.FixedTimeEquals(actual, expectedSha256);
    }
}
```

### `BP-06` `[+]`: Layered Desktop Testing Pyramid (`Headless`, `FlaUI`, `ITimeProvider`, `TUnit`)

- **Evidence**: `AvaloniaUI/Avalonia.Samples @ 662a89f` (`TestableApp.Headless.XUnit/TestAppBuilder.cs` L5--L11); `gui-cs/Terminal.Gui @ 7fae960` (`Application.cs` L54--L82); `FlaUI/FlaUI @ fd7cc64` (`src/FlaUI.Core/Application.cs` L17--L63).
- **Why Best Practice**: Keep ~80% of checks in fast ViewModel/domain unit tests (`TUnit` / `xUnit v3` + `TimeProvider`/`FakeTimeProvider` or `Terminal.Gui` v2 `ITimeProvider`), ~15% in headless visual/binding tests (`Avalonia.Headless`), and ~5% in real OS UIA3 smoke tests (`FlaUI` with explicit `CloseTimeout` inside `try/finally` disposal) to avoid slow, flaky CI pipelines.
- **Why Not Alternatives**: Driving every edge case through full GUI automation yields fragile, multi-minute CI suites and zombie processes on failure.
- **Original Minimal Snippet**:

```csharp
using FlaUI.Core;
using FlaUI.UIA3;

internal sealed class SmokeTestRunner
{
    internal static string ReadMainTitle(string exePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exePath);
        using var app = Application.Launch(exePath);
        app.CloseTimeout = TimeSpan.FromSeconds(5);

        using var automation = new UIA3Automation();
        var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(10));
        return window is null
            ? throw new InvalidOperationException("Main window did not appear before timeout.")
            : window.Title;
    }
}
```

### `CP-01` `[ ]`: Source-Generated Navigation & AOT Win32 Subclassing

- **Evidence**: `microsoft/WinUI-Gallery @ 4b8855b` (`NavigationPageMapperGenerator.cs` L10--L69); `dotMorten/WinUIEx @ 57fa4bc` (`WindowMessageMonitor.cs` L28--L32, L81--L105).
- **Apply Only When**: Targeting WinUI 3 with Native AOT (`SDK 1.6+`, `CsWinRT 2.1.1+`) where reflection-based page lookup or delegate-marshaled Win32 callbacks fail trimming.
- **Do NOT Apply When**: Simple single-view apps or non-Windows cross-platform controls without Win32 handles.
- **Why Conditional**: Requires strict incremental-generator discipline (parse JSON/metadata independently without joining raw `CompilationProvider`) and thread-safe unmanaged lifecycle management (`Interlocked.Increment` for subclass IDs, `[UnmanagedCallersOnly]`, `GCHandleType.Weak`, deterministic `RemoveWindowSubclass` + `Free()`).

### `CP-02` `[ ]`: Packaged MSIX vs. Unpackaged Single-File Distribution

- **Evidence**: `microsoft/WinUI-Gallery @ 4b8855b` / `dotMorten/WinUIEx @ 57fa4bc` (`INV-014/02` P09).
- **Apply Only When**: Choose **MSIX** for Microsoft Store distribution, declarative package identity, background tasks, and atomic OS uninstall. Choose **unpackaged** + `Velopack` for enterprise side-loading, cross-platform consistency, or custom install hooks.
- **Do NOT Apply When**: Requiring package-identity APIs inside an unpackaged binary without sparse-package registration.
- **Why Conditional**: Packaging model dictates auto-update ownership, filesystem virtualization, and enterprise IT deployment workflows.

### `CP-03` `[ ]`: Framework-Scoped Native AOT Boundaries (`.NET <= 10`)

- **Evidence**: `INV-014/01` P06, `INV-014/02` Section 2, `INV-014/03` Section 2.1.
- **Apply Only When**: Enabling `<PublishAot>true</PublishAot>` on **Avalonia UI**, **Uno Platform Skia Desktop**, **WinUI 3 (`SDK 1.6+` + `CsWinRT 2.1.1+`)**, or opt-in **MAUI Mac Catalyst** after verifying all dependencies (`ReactiveUI` `net10.0`, `JsonSerializerContext`, `DapperAot`).
- **Do NOT Apply When**: Targeting **WPF** or **WinForms** (no Native AOT support in `.NET <= 10`) or **Blazor Hybrid** components relying on un-trimmable JS interop.
- **Why Conditional**: Turning on Native AOT on unsupported heads either fails build immediately or breaks runtime rendering via trimmed metadata.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Permissive `PhotinoWindow` Default WebView Capabilities

- **What It Looks Like**: Constructing `new PhotinoWindow()` without explicitly disabling capabilities -- upstream `_startupParameters` enables `DevToolsEnabled`, `GrantBrowserPermissions`, `FileSystemAccessEnabled`, `JavascriptClipboardAccessEnabled`, `MediaStreamEnabled`, and `MediaAutoplayEnabled` by default.
- **Why It Is a Bad Practice**: Verified in `tryphotino/photino.NET @ 8ad4dd9` (`Photino.NET/PhotinoWindow.NET.cs` L23--L48, `INV-014/02` P13). Dramatically widens the blast radius of any WebView XSS or untrusted remote page interacting with JS <-> C# message handlers.
- **Replace With**: Explicitly call `.SetDevToolsEnabled(false)`, `.SetGrantBrowserPermissions(false)`, `.SetFileSystemAccessEnabled(false)`, `.SetJavascriptClipboardAccessEnabled(false)`, and `.SetMediaAutoplayEnabled(false)` in production, and validate every inbound web-message origin and payload schema.

### `AP-02` `[-]`: `Velopack` `SHA1` Checksum Fallback & Unsigned Feeds

- **What It Looks Like**: Publishing update feeds omitting `SHA256` fields, allowing `VerifyPackageChecksumAsync` to fall back to `SHA1`.
- **Why It Is a Bad Practice**: Verified in `velopack/velopack @ 4d64df3` (`src/lib-csharp/UpdateManager.cs` L506--L518, `INV-014/03` P17). SHA-1 is cryptographically broken for collision resistance; combined with unsigned binaries or HTTP feeds, attackers can substitute malicious updates.
- **Replace With**: Require HTTPS feeds, populate `SHA256` on every artifact, verify with `CryptographicOperations.FixedTimeEquals` (`BP-05`), and sign installers/executables with Authenticode or macOS notarization.

### `AP-03` `[-]`: Static `Hwnd`, Missing `DestroyIcon`/`IDisposable` & `OSDescription.Split`

- **What It Looks Like**: Storing one `public static IntPtr Hwnd { get; set; }`, calling Win32 `LoadImage(..., LR_LOADFROMFILE)` without checking `IntPtr.Zero` or calling `DestroyIcon`, or running `Version.Parse(RuntimeInformation.OSDescription.Split(' ')[1])`.
- **Why It Is a Bad Practice**: Verified in `dotnet/maui-samples @ a04fa61` (`MauiWinUIWindowExtensions.cs` L7--L35, `TrayService.cs` L7--L21, `INV-014/01` P14) and `tryphotino/photino.NET @ 8ad4dd9` (`PhotinoWindow.NET.cs` L78, L101--L116, `INV-014/02` P14). Causes multi-window handle overwrites, permanent GDI handle leaks, and runtime parse crashes across OS updates.
- **Replace With**: Resolve window handles per instance (`WindowNative.GetWindowHandle(window)`), wrap unmanaged `HICON`/tray resources in `SafeHandle` / `IDisposable`, and use built-in `OperatingSystem.IsMacOSVersionAtLeast(...)` / `IsWindowsVersionAtLeast(...)`.

### `AP-04` `[-]`: Legacy `SystemAware` DPI & Unauthenticated Localhost TCP IPC

- **What It Looks Like**: Manually calling `Application.SetHighDpiMode(HighDpiMode.SystemAware)` (`dotnet/samples @ 0548526`, `windowsforms/FlexGridShowcaseDemo/cs/Program.cs` L8--L15, `INV-014/02` P12) or spinning up an unauthenticated `TcpListener`/`HttpListener` on `127.0.0.1` for single-instance handoff.
- **Why It Is a Bad Practice**: `SystemAware` yields blurry UI on mixed-DPI multi-monitor setups; unauthenticated loopback TCP exposes privileged desktop actions to any local user or browser-based SSRF/DNS-rebinding request.
- **Replace With**: Configure `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` (`BP-04`) and use current-user ACL-protected Named Pipes / Unix Domain Sockets (`BP-03`).

### `AP-05` `[-]`: Cache-Busting `CompilationProvider` Generators & `null!` in App/Gen Code

- **What It Looks Like**: Combining raw `context.CompilationProvider` with `additionalFiles` in an `IIncrementalGenerator` or writing `root!.Groups` / `public static IServiceProvider Services { get; set; } = null!;`.
- **Why It Is a Bad Practice**: Verified in `microsoft/WinUI-Gallery @ 4b8855b` (`NavigationPageMapperGenerator.cs` L30--L33, L62, `INV-014/02` P08) and `AvaloniaUI/Avalonia.Samples @ 662a89f` (`App.axaml.cs` L58, `INV-014/01` P02). Causes IDE regeneration on unrelated C# edits, races startup initialization, and hides null-reference failures behind `!`.
- **Replace With**: Project `AdditionalTextsProvider` into value-equatable models without joining raw `CompilationProvider`, pattern-match `if (root is null) return;`, and pass dependencies via constructor DI inside an `internal sealed` composition root.

---

## 5. Production Hardening & Review Checklist

- [ ] Target frameworks pinned strictly to `net8.0`, `net9.0`, or `net10.0` (zero post-.NET 10 preview targets).
- [ ] Native AOT (`<PublishAot>true</PublishAot>`) enabled only on supported heads (Avalonia, Uno Skia, WinUI 3 `1.6+` + `CsWinRT 2.1.1+`, opt-in MAUI Catalyst) -- never WPF or WinForms.
- [ ] `JsonSerializerContext`, `[module: DapperAot]`, and `SqliteConnectionStringBuilder` used on AOT persistence paths.
- [ ] `PhotinoWindow` production flags explicitly disable DevTools, filesystem, clipboard, browser permissions, and autoplay; MAUI `AddBlazorWebViewDeveloperTools()` gated behind `#if DEBUG`.
- [ ] Typed `HttpClient` registrations appear once (no redundant `AddSingleton`) and enforce HTTPS-only schemes.
- [ ] Local secrets stored via OS key store (DPAPI / Keychain / Secret Service), zero hardcoded keys in binaries.
- [ ] Single-instance IPC uses `PipeOptions.CurrentUserOnly` Named Pipes or `0600` Unix Domain Sockets with bounded frame lengths and `ArrayPool<byte>.Shared`.
- [ ] `PerMonitorV2` DPI, adaptive theming, `HighContrast` opacity (`>= 4.5:1`), `AutomationId`, and static-event unsubscription verified.
- [ ] Auto-update feeds enforce HTTPS, mandatory `SHA256` checksums (no `SHA1` fallback), and Authenticode/notarization signing.
- [ ] Unmanaged `HICON`/Win32 subclass handles wrapped in `SafeHandle` / `IDisposable` with `Interlocked` IDs and `GCHandleType.Weak`.
- [ ] Desktop test pyramid covers pure ViewModel unit tests (`TimeProvider`/`ITimeProvider`), headless tests (`Avalonia.Headless`), and `FlaUI` UIA3 smoke tests with `CloseTimeout`.
- [ ] Recommended C# code has zero unflagged `null!`/`default!`/`!.`, uses immutable DTOs/options (`sealed record`/`required init`), zero-copy spans/buffers, and `internal sealed` by default (XAML/`CsWinRT` `public` exception documented).

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- `INV-014` Reports:
  - `INV-014` (`README.md`)
  - `INV-014/01` (`01-cross-platform-desktop-frameworks.md`) (`P02`, `P03`, `P04`, `P05`, `P06`, `P12`, `P14`)
  - `INV-014/02` (`02-windows-native-desktop-frameworks.md`) (`P04`, `P05`, `P08`, `P09`, `P10`, `P11`, `P12`, `P13`, `P14`, `P15`)
  - `INV-014/03` (`03-desktop-patterns-mvvm-reactive-and-libraries.md`) (`P17`, `P18`)
  - `INV-014/04` (`04-existing-desktop-skills-and-gap-blueprint.md`)
