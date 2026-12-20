# Modern Windows Forms: Dark Mode, Async, PerMonitorV2 & TaskDialog

Modern WinForms engineering guidance for `net8.0-windows`, `net9.0-windows`,
and `net10.0-windows`: `.NET 9/10` Dark Mode (`SetColorMode`), `Control.InvokeAsync`
and `Form.ShowDialogAsync`, `PerMonitorV2` high-DPI, `TaskDialog`,
`WebView.WindowsForms` with Generic Host DI, packaging, and non-AOT realities.

## Contents

- [1. .NET 9/10 Dark Mode (`Application.SetColorMode`)](#1-net-910-dark-mode-applicationsetcolormode)
- [2. `Control.InvokeAsync`, `Form.ShowDialogAsync` & Safe Events](#2-controlinvokeasync-formshowdialogasync--safe-events)
- [3. `PerMonitorV2` High-DPI Configuration](#3-permonitorv2-high-dpi-configuration)
- [4. `TaskDialog` & Accessibility Hygiene](#4-taskdialog--accessibility-hygiene)
- [5. `WebView.WindowsForms` & Generic Host DI](#5-webviewwindowsforms--generic-host-di)
- [6. Packaging, Non-AOT Constraints & Hardening Diffs](#6-packaging-non-aot-constraints--hardening-diffs)

## 1. .NET 9/10 Dark Mode (`Application.SetColorMode`)

Call `Application.SetColorMode(...)` **before** constructing any form or
calling `Application.Run(...)`:

```csharp
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        // On .NET 9 this emits experimental diagnostic WFO5001 (verify .NET 10 SDK status).
        Application.SetColorMode(SystemColorMode.System);
        Application.Run(new MainForm());
    }
}
```

- If targeting `net9.0-windows`, suppress `WFO5001` **narrowly** on the single
  WinForms entry project only -- never globally across class libraries:

```xml
<PropertyGroup Condition="'$(TargetFramework)' == 'net9.0-windows'">
  <NoWarn>$(NoWarn);WFO5001</NoWarn>
</PropertyGroup>
```

- Use `SystemColors` and theme-aware brushes instead of hardcoded
  `Color.White` / `Color.Black` inside `OnPaint`.
- Check `SystemInformation.HighContrast` when overriding custom draw colors and
  maintain `>= 4.5:1` contrast across Light, Dark, and High Contrast modes.
- Dispose custom `Pen`, `Brush`, and `Font` instances deterministically with
  `using` statements.

## 2. `Control.InvokeAsync`, `Form.ShowDialogAsync` & Safe Events

On `.NET 9/10`, `Control.InvokeAsync` replaces fire-and-forget `BeginInvoke`
lambdas and blocking `Invoke` calls, propagating exceptions and
`CancellationToken` cleanly to the caller.

```csharp
using System.Windows.Forms;

internal sealed class StatusUpdater(Label statusLabel)
{
    internal async ValueTask UpdateAsync(string text, CancellationToken ct)
    {
        if (statusLabel.IsDisposed || !statusLabel.IsHandleCreated)
            return;

        await statusLabel.InvokeAsync(() =>
        {
            if (!statusLabel.IsDisposed)
                statusLabel.Text = text;
        }, ct).ConfigureAwait(false);
    }
}
```

### Async Modal Dialogs (`Form.ShowDialogAsync`)

Instead of blocking the caller synchronously with `ShowDialog()`, await
`dialog.ShowDialogAsync(owner)` (flagged `WFO5002` on `.NET 9` experimental
builds). Note that `multi-targeting net8.0-windows` requires keeping the sync
fallback behind `#if NET9_0_OR_GREATER`.

```csharp
using System.Windows.Forms;

internal sealed class ConfirmDialogRunner
{
    internal async Task<bool> ConfirmDeleteAsync(Form owner, string itemName, CancellationToken ct)
    {
        using var dialog = new ConfirmDeleteDialog(itemName);
        var result = await dialog.ShowDialogAsync(owner).WaitAsync(ct);
        return result == DialogResult.OK;
    }
}
```

### Safe Button Click Wrapper (Zero Unhandled `async void` Crash)

WinForms `EventHandler` callbacks require `async void`. Wrap every event
handler body in `try/catch/finally` and delegate all business logic to testable
`Task`-returning methods on `internal sealed` services:

```csharp
using System.Windows.Forms;

internal static class SafeUiAction
{
    internal static async Task RunAsync(
        Button trigger,
        Func<CancellationToken, Task> work,
        Action<string> reportError,
        CancellationToken ct)
    {
        trigger.Enabled = false;
        try
        {
            await work(ct);
        }
        catch (OperationCanceledException)
        {
            // Normal user cancellation.
        }
        catch (Exception ex)
        {
            reportError(ex.Message);
        }
        finally
        {
            if (!trigger.IsDisposed)
                trigger.Enabled = true;
        }
    }
}
```

## 3. `PerMonitorV2` High-DPI Configuration

Configure High-DPI declaratively in `.csproj` so `ApplicationConfiguration.Initialize()`
emits the correct `SetHighDpiMode`, visual styles, and text rendering setup:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <Nullable>enable</Nullable>
    <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
    <ApplicationVisualStyles>true</ApplicationVisualStyles>
    <ApplicationUseCompatibleTextRendering>false</ApplicationUseCompatibleTextRendering>
    <ForceDesignerDpiUnaware>true</ForceDesignerDpiUnaware>
  </PropertyGroup>
</Project>
```

- When moving between monitors with different DPI scaling (e.g., 100% -> 175%),
  scale custom icons and padding via `control.LogicalToDeviceUnits(logicalPx)`
  rather than hardcoded pixel offsets.
- Prefer `TableLayoutPanel` and `FlowLayoutPanel` over rigid absolute pixel
  positioning.
- Never use `HighDpiMode.SystemAware` or `Unaware` on Windows 10/11 apps.

## 4. `TaskDialog` & Accessibility Hygiene

Replace plain `MessageBox.Show(...)` prompts with `TaskDialog` when workflows
need command links, verification checkboxes, expandable technical context, or
safe defaults:

```csharp
using System.Windows.Forms;

internal static class PromptDialogs
{
    internal static bool ConfirmReset(IWin32Window owner, out bool keepLogs)
    {
        var checkBox = new TaskDialogVerificationCheckBox("Keep diagnostic log files")
        {
            Checked = true
        };

        var cancelBtn = TaskDialogButton.Cancel;
        var resetBtn = new TaskDialogButton("Reset Workspace");

        var page = new TaskDialogPage
        {
            Caption = "Confirm Reset",
            Heading = "Reset local workspace cache?",
            Text = "Unsaved local drafts will be removed.",
            Icon = TaskDialogIcon.Warning,
            DefaultButton = cancelBtn,
            Verification = checkBox,
            Buttons = { cancelBtn, resetBtn }
        };

        var clicked = TaskDialog.ShowDialog(owner, page);
        keepLogs = checkBox.Checked;
        return ReferenceEquals(clicked, resetBtn);
    }
}
```

- Default destructive `TaskDialog` prompts to `TaskDialogButton.Cancel`.
- Never place raw stack traces or secrets inside `TaskDialogExpander.Text`.
- Set `AccessibleName` and `AccessibleDescription` on every icon-only `Button`,
  `ToolStripButton`, and custom control; keep `TabIndex` aligned with reading
  order; assign stable `Name` values (mapped to UIA `AutomationId`).

## 5. `WebView.WindowsForms` & Generic Host DI

Register services explicitly via `Microsoft.Extensions.Hosting` (zero
reflection scanning), gate `AddBlazorWebViewDeveloperTools` strictly inside
`#if DEBUG`, and stop/dispose the host cleanly after `Application.Run` exits:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static class WinFormsHostBootstrap
{
    internal static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddWindowsFormsBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif
        builder.Services.AddSingleton<MainForm>();
        builder.Services.AddTransient<IReportService, ReportService>();
        return builder.Build();
    }
}
```

In `Program.cs`: wrap `IHost` in `using`, call `host.Start()`, run
`Application.Run(host.Services.GetRequiredService<MainForm>())`, and after the
message loop exits call `host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult()`
(only *after* UI shutdown completes, never while a window message pump is
active).

- Load only packaged local Razor assets (`wwwroot/index.html`) in `HostPage`.
- Validate all Razor-to-C# service parameters as untrusted input.
- Register typed `HttpClient` services **once** via `AddHttpClient<TInterface, TImpl>`
  with `https://` base addresses.

## 6. Packaging, Non-AOT Constraints & Hardening Diffs

WinForms does **NOT** support Native AOT (`<PublishAot>true</PublishAot>`) in
`.NET 8`, `.NET 9`, or `.NET 10` due to COM interop, designer reflection, and
Win32 runtime assumptions.

| Packaging Mode | Supported (`.NET <= 10`) | Notes |
| --- | :---: | --- |
| Framework-dependent | `[+]` | Smallest download; requires .NET Desktop Runtime |
| Self-contained single-file | `[+]` | Zero runtime pre-install; sign `.exe` with Authenticode |
| ReadyToRun (`PublishReadyToRun=true`) | `[+]` | Faster cold start without AOT incompatibility |
| MSIX packaged | `[+]` | Store/enterprise identity and clean uninstall |
| Unpackaged + `Velopack` | `[+]` | Delta updates; enforce HTTPS + `SHA-256` + Authenticode |
| Native AOT (`PublishAot=true`) | `[-]` | **Unsupported** on WinForms in `.NET <= 10` |

### Hardening Diffs

```diff
- Application.EnableVisualStyles();
- Application.SetCompatibleTextRenderingDefault(false);
- Application.SetHighDpiMode(HighDpiMode.SystemAware); // Blurry on mixed DPI!
+ ApplicationConfiguration.Initialize(); // Backed by <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
```

```diff
- private void LoadButton_Click(object? sender, EventArgs e)
- {
-     var data = _client.FetchAsync().Result; // Deadlocks UI SynchronizationContext!
-     label.Text = data.Title;
- }
+ private async void LoadButton_Click(object? sender, EventArgs e)
+ {
+     await SafeUiAction.RunAsync(loadButton, async ct =>
+     {
+         var data = await _client.FetchAsync(ct);
+         await _statusUpdater.UpdateAsync(data.Title, ct);
+     }, ShowSafeError, _cts.Token);
+ }
```

```diff
- public static IApiClient Api { get; set; } = null!;
+ internal sealed class OrdersPresenter(IApiClient api) { ... }
```
