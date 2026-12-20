# Alternative Hosts, Graphics, Packaging, Auto-Updates & Local IPC

## Contents

- [1. `Photino.NET` Hardened WebView Host](#1-photinonet-hardened-webview-host)
- [2. `Terminal.Gui` v2 Console Desktop (`IApplication` and `ITimeProvider`)](#2-terminalgui-v2-console-desktop-iapplication-and-itimeprovider)
- [3. `ScottPlot` 5 High-Performance Plotting (`MinMaxCache`)](#3-scottplot-5-high-performance-plotting-minmaxcache)
- [4. `ComputeSharp` Cleanup, `SkiaSharp` Spans, and `ArrayPool`](#4-computesharp-cleanup-skiasharp-spans-and-arraypool)
- [5. `Velopack` Delta Updates (`SHA-256` Fail-Closed) and Cross-Platform Packaging](#5-velopack-delta-updates-sha-256-fail-closed-and-cross-platform-packaging)
- [6. Single-Instance Activation and Hardened Local IPC](#6-single-instance-activation-and-hardened-local-ipc)

## 1. `Photino.NET` Hardened WebView Host

`Photino.NET` (Apache-2.0) hosts a lightweight OS native WebView across
Windows, macOS, and Linux without bundling Chromium. Because upstream defaults
can expose permissive capabilities (`DevToolsEnabled`, `FileSystemAccessEnabled`,
`MediaStreamEnabled`), **explicitly lock down every unused permission** and
restrict loaded URIs to bundled `file://` or `https://` origins:

```csharp
using Photino.NET;

internal static class HardenedPhotinoHost
{
    internal static PhotinoWindow Create(string title, Uri localEntryPoint)
    {
        if (!string.Equals(localEntryPoint.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(localEntryPoint.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only local file or HTTPS origins are allowed.");
        }

        var window = new PhotinoWindow()
            .SetTitle(title)
            .SetUseOsDefaultSize(false)
            .SetSize(1280, 800)
            .SetWebSecurityEnabled(true)
            .SetContextMenuEnabled(false)
            .SetFileSystemAccessEnabled(false)
            .SetMediaStreamEnabled(false)
            .SetJavascriptClipboardAccessEnabled(false)
            .SetDevToolsEnabled(false);

        window.Load(localEntryPoint);
        return window;
    }

    internal static bool SupportsModernMacFeatures() =>
        OperatingSystem.IsMacOSVersionAtLeast(13, 0);
}
```

Enable DevTools strictly during local development builds via conditional
configuration (never ship DevTools enabled in production installers). Use
built-in **`OperatingSystem.IsMacOSVersionAtLeast`** /
`IsWindowsVersionAtLeast` instead of parsing `RuntimeInformation.OSDescription`
strings.

For `RegisterWebMessageReceivedHandler`:

- Cap UTF-8 message byte length before parsing.
- Deserialize with source-generated `JsonSerializerContext` and validate every
  command against an explicit allowlist.
- Reject path traversal (`..`) and verify resolved file paths remain inside the
  application's approved data directory.

## 2. `Terminal.Gui` v2 Console Desktop (`IApplication` and `ITimeProvider`)

`Terminal.Gui` v2 (MIT) replaces static global `Application.*` state with
disposable, instance-scoped **`IApplication`** hosts. That enables clean
shutdown, explicit DI, and parallel headless tests with zero global leakage:

```csharp
using Terminal.Gui.App;
using Terminal.Gui.Views;

internal sealed record StatusSnapshot(string Host, int QueueDepth);

internal static class ConsoleDashboardHost
{
    internal static void Run(StatusSnapshot initial)
    {
        using IApplication app = Application.Create().Init();
        using var window = new Window { Title = $"Monitor - {initial.Host}" };
        using var label = new Label { Text = $"Queue: {initial.QueueDepth}" };

        window.Add(label);
        app.Run(window);
    }
}

internal sealed class StatusUpdater(IApplication app, Label targetLabel)
{
    internal Task PublishAsync(StatusSnapshot snapshot, CancellationToken ct) =>
        app.InvokeAsync(() =>
        {
            targetLabel.Text = $"Queue: {snapshot.QueueDepth}";
        }, ct);
}
```

- Catch `OperationCanceledException` when background producers race against user
  exit (`Ctrl+Q`).
- Inject `ITimeProvider` (or BCL `TimeProvider`) for timers, debounce loops, and
  cursor blink so tests advance virtual time without `Thread.Sleep` or
  `Task.Delay`.

## 3. `ScottPlot` 5 High-Performance Plotting (`MinMaxCache`)

Plotting millions of evenly spaced telemetry samples across a desktop viewport
stalls the UI if rendered naively. `ScottPlot` 5's `FastSignalSourceDouble`
wraps an `IReadOnlyList<double>` with a **`MinMaxCache`**, reducing per-frame
draw cost to `O(viewport width)`:

```csharp
using ScottPlot;
using ScottPlot.DataSources;

internal sealed class TelemetryPlotModel
{
    private readonly double[] _samples;
    private readonly FastSignalSourceDouble _source;

    internal TelemetryPlotModel(int capacity, double samplePeriodSeconds)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _samples = new double[capacity];
        _source = new FastSignalSourceDouble(_samples, samplePeriodSeconds);
    }

    internal void Attach(Plot plot)
    {
        var signal = plot.Add.Signal(_source);
        signal.LegendText = "Channel A";
    }

    internal void WriteWindow(ReadOnlySpan<double> incoming, int startIndex)
    {
        if ((uint)startIndex >= (uint)_samples.Length)
        {
            return;
        }

        int count = Math.Min(incoming.Length, _samples.Length - startIndex);
        incoming[..count].CopyTo(_samples.AsSpan(startIndex, count));
        _source.MinRenderIndex = 0;
        _source.MaxRenderIndex = Math.Max(0, startIndex + count - 1);
    }
}
```

Performance guidelines:

- Pre-allocate backing buffers once and write slices via `ReadOnlySpan<double>.CopyTo`
  to avoid LOH allocations (`>= 85,000` bytes).
- Refresh plot controls on a fixed `16--33 ms` (`30--60 Hz`) UI tick fed by
  `R3` `.Chunk(...)` or a bounded `Channel<T>` -- never per incoming packet.
- Synchronize writer and render-pass reads (double-buffering or `.NET 9/10`
  `System.Threading.Lock`).

## 4. `ComputeSharp` Cleanup, `SkiaSharp` Spans, and `ArrayPool`

- **Track GPU shader panels with `ConditionalWeakTable`**: Storing strong
  `List<AnimatedComputeShaderPanel>` references leaks Direct3D / Direct2D swap
  chains after tabs close. Clear shader runners explicitly on shutdown:

```csharp
using System.Runtime.CompilerServices;

internal interface IShaderPanelHandle
{
    void ClearRunner();
}

internal sealed class ShaderPanelRegistry
{
    private readonly ConditionalWeakTable<object, IShaderPanelHandle> _panels = new();

    internal void Track(object owner, IShaderPanelHandle handle) =>
        _panels.AddOrUpdate(owner, handle);

    internal void ShutdownAll()
    {
        foreach (var (_, handle) in _panels)
        {
            handle.ClearRunner();
        }
    }
}
```

- **Zero-copy `SkiaSharp` / `WriteableBitmap` blitting**: Wrap locked
  framebuffer pointers directly with `using var surface = SKSurface.Create(info, ptr, rowBytes)`
  or write pixels straight into `Span<byte>` inside the lock scope.
- **Bounded `ArrayPool<byte>.Shared` rentals**: Validate requested tile/frame
  byte lengths before renting and always call `Return` inside `finally` (pass
  `clearArray: true` when buffers contain sensitive data):

```csharp
using System.Buffers;

internal static class TileStaging
{
    internal static int ProcessTile(int requiredBytes, Action<Span<byte>> fillAndUpload)
    {
        if (requiredBytes is <= 0 or > 16 * 1024 * 1024)
        {
            throw new InvalidDataException($"Tile size {requiredBytes} outside 1..16 MiB.");
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            fillAndUpload(rented.AsSpan(0, requiredBytes));
            return requiredBytes;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}
```

## 5. `Velopack` Delta Updates (`SHA-256` Fail-Closed) and Cross-Platform Packaging

`Velopack` (MIT) provides delta downloads, mutex-guarded update locks, and
`.partial` staging across Windows, macOS, and Linux. **Critical security note**:
upstream checksum verification can fall back to weak **`SHA-1`** when a release
manifest omits `SHA256`. Always fail closed in your updater wrapper if `SHA256`
is empty, enforce `https://`, and sign every artifact:

```csharp
using Velopack;

internal sealed record UpdateCheckOutcome(bool UpdateAvailable, string Version);

internal static class SafeUpdater
{
    internal static async Task<UpdateCheckOutcome> CheckAndStageAsync(
        Uri feedUri,
        Action<int> reportPercent,
        CancellationToken ct)
    {
        if (!string.Equals(feedUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Update feed MUST use HTTPS.");
        }

        var manager = new UpdateManager(feedUri.AbsoluteUri);
        if (!manager.IsInstalled)
        {
            return new UpdateCheckOutcome(false, "dev-uninstalled");
        }

        UpdateInfo? info = await manager.CheckForUpdatesAsync().WaitAsync(ct);
        if (info is null)
        {
            return new UpdateCheckOutcome(false, string.Empty);
        }

        if (string.IsNullOrWhiteSpace(info.TargetFullRelease.SHA256))
        {
            throw new InvalidOperationException("Refusing update package missing SHA256 digest.");
        }

        await manager.DownloadUpdatesAsync(info, reportPercent).WaitAsync(ct);
        return new UpdateCheckOutcome(true, info.TargetFullRelease.Version.ToString());
    }
}
```

### Cross-Platform Packaging & Signing Matrix

| Platform | Formats | Required Integrity / Signing Controls |
| --- | --- | --- |
| Windows | `Velopack` setup, **MSIX** | EV/OV **Authenticode** (Azure Trusted Signing / HSM) + timestamp server; `PerMonitorV2` DPI manifest |
| macOS | `Velopack`, **DMG** / `.pkg` | Developer ID Application signing + **Apple notarization** + stapling |
| Linux | `Velopack`, **AppImage**, `.deb` / Flatpak | Signed release checksums (`SHA-256`), HTTPS feed, reproducible build metadata |

Throttle progress UI updates (`>= 50 ms` or whole-percent steps) so download
callbacks never flood the UI dispatcher, and never auto-run updates during
headless CI test execution.

## 6. Single-Instance Activation and Hardened Local IPC

Never open an unauthenticated TCP `127.0.0.1:<port>` listener for desktop
single-instance activation or deep-link forwarding (vulnerable to other local
users and browser CSRF).

| Transport | OS Isolation | Risk | Recommendation |
| --- | --- | --- | --- |
| **Named Pipe (`PipeOptions.CurrentUserOnly`)** | Kernel ACL tied to current user SID | Low | `[+]` Default on Windows |
| **Unix Domain Socket (`chmod 0600`)** | POSIX owner-only file permission | Low | `[+]` Default on macOS / Linux |
| **TCP `127.0.0.1:<port>` (unauth)** | Any local process + CSRF | High | `[-]` Avoid for desktop IPC |

Use bounded 4-byte big-endian length-prefixed framing via `BinaryPrimitives`:

```csharp
using System.Buffers.Binary;
using System.IO.Pipes;

internal static class SingleInstancePipe
{
    private const int MaxPayloadBytes = 16 * 1024;

    internal static async Task<bool> TryForwardArgsAsync(
        string pipeName,
        ReadOnlyMemory<byte> utf8Payload,
        CancellationToken ct)
    {
        if (utf8Payload.Length > MaxPayloadBytes)
        {
            throw new InvalidDataException($"IPC payload exceeds {MaxPayloadBytes} bytes.");
        }

        await using var client = new NamedPipeClientStream(
            serverName: ".",
            pipeName,
            PipeDirection.Out,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        try
        {
            await client.ConnectAsync(timeout: 500, ct);
        }
        catch (TimeoutException)
        {
            return false;
        }

        byte[] header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(header, utf8Payload.Length);
        await client.WriteAsync(header, ct);
        await client.WriteAsync(utf8Payload, ct);
        return true;
    }
}
```

On the server side, reject lengths `< 0` or `> MaxPayloadBytes` prior to buffer
allocation, run the accept loop off the UI thread with the host
`CancellationToken`, place POSIX sockets in `$XDG_RUNTIME_DIR` (removing stale
socket files before binding), and treat forwarded CLI args / deep links as
untrusted input.
