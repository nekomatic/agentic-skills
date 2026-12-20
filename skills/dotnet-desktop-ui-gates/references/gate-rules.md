# .NET Desktop UI Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `DUI001` | `ERROR` | `async void` on non-event-handler methods or `.Result`/`.Wait` in UI/ViewModel `.cs` | Uncaught `async void` crashes the desktop process; sync-over-async deadlocks the UI dispatcher | Use `AsyncRelayCommand` / `ReactiveCommand` / `await` (`JoinableTaskFactory.SwitchToMainThreadAsync`) |
| `DUI002` | `WARN` | Null-forgiving operator (`null!`, `!.`, `default!`) | Silences nullable flow analysis and hides runtime `NullReferenceException` | Use `required init`, `Option<T>`, `ErrorOr<T>`, `string.Empty`, or explicit guards |
| `DUI003` | `ERROR` | Insecure `PhotinoWindow` defaults (`DevToolsEnabled`, `GrantBrowserPermissions`, `FileSystemAccess`, `JavascriptClipboardAccess` set `true`) | Expands local webview attack surface to arbitrary XSS/file/clipboard exfiltration | Gate DevTools behind `#if DEBUG` and disable permissions unless strictly required |
| `DUI004` | `ERROR` | Legacy `SHA1` hash/update fallback (for example `Velopack`) or `SystemAware` DPI manifest | `SHA1` weakens auto-update integrity; `SystemAware` blurs text on mixed-DPI monitors | Require `SHA-256` + HTTPS + code signing; set `PerMonitorV2` in `app.manifest` |
| `DUI005` | `WARN` | `StrongReferenceMessenger` without `UnregisterAll`/`Dispose`, or static event `+=` without `-=` | Pins closed windows/ViewModels in memory causing progressive desktop RAM leaks | Prefer `WeakReferenceMessenger` or pair subscriptions with deterministic teardown (`OnClosed`/`WhenActivated`) |
| `DUI006` | `WARN` | `AddTransientFromNamespace` / reflection DI scan or `CompilationProvider` in incremental generator | Breaks Native AOT trimming (`WinUI 3`/`Avalonia`/`Uno`) and busts generator incremental cache | Use explicit DI registrations or `Pure.DI`; use `ForAttributeWithMetadataName` without `CompilationProvider` |
| `DUI007` | `WARN` | Mutable `{ get; set; }` on `*Dto`/`*Model`/`*Record`/`*Snapshot` (excluding `[ObservableProperty]` VMs) | Shared mutable state races between background streams and UI rendering | Use immutable `sealed record`, `readonly record struct`, `required init`, and `IReadOnlyList<T>` |
| `DUI008` | `WARN` | Gratuitous `public [sealed] class *ViewModel/*Service/*Helper/*Repository` (excluding XAML `Window`/`UserControl`/`Converter`) | Over-exposes internal app classes as public API surface | Default app/helper types to `internal sealed` (keep `public` only for XAML/CsWinRT/library contracts) |

## False-Positive & Suppression Notes

- `DUI001` skips typical UI event handler signatures ending in `EventArgs e)` (e.g., `Button_Click(object sender, RoutedEventArgs e)`).
- `DUI007` skips files containing `[ObservableProperty]` or `[Reactive]` ViewModel classes; keep immutable DTOs separate from observable VMs.
- `DUI008` skips `Window`, `UserControl`, `Page`, `Application`, and `*Converter` types required by XAML/CsWinRT activation.
