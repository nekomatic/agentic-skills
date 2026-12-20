# Desktop UI Audit Rubric (`.NET 8--10`)

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs
for this read-only Pass 2 desktop UI review skill.

## Contents

- [1. Threading, Reactivity & Lifecycle](#1-threading-reactivity--lifecycle)
- [2. Security, Updates & IPC](#2-security-updates--ipc)
- [3. DPI, DI, Generators & C# Hygiene](#3-dpi-di-generators--c-hygiene)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Threading, Reactivity & Lifecycle

| Category | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Threading | `BLOCK` | `async void` (non-event), `\.Result\b`, `\.Wait\(`, sync `_host\.Start\(` | Confirm whether method is a framework-mandated `RoutedEventHandler` / `OnStartup` override; even there wrap exceptions cleanly | `AsyncRelayCommand`, `ReactiveCommand`, `Control.InvokeAsync`, `JoinableTaskFactory.SwitchToMainThreadAsync`, `await _host.StartAsync` |
| Nullability | `BLOCK` | `null!`, `default!`, `!\.`, unguarded `sender as T` | Exclude only explicitly justified framework-mandated interop stubs | `Option<T>`, `Result<T, E>`, `ErrorOr<T>`, `required init`, `if (sender is T typed)` |
| Leaks | `BLOCK` | Static `event +=` without `-=`, static `Hwnd`, `DestroyIcon` missing, `StrongReferenceMessenger` on transient VMs | Verify matching `-=` inside `OnClosed`, `OnApplyTemplate`, `Dispose`, or `ViewModelActivator` | `WeakReferenceMessenger`, symmetric unsubscribe, `GCHandleType.Weak` for Win32 callbacks |

### Minimal Bad -> Good Diff

```diff
- private static readonly List<Window> _open = new();
- public async void LoadItems()
- {
-     var data = _api.GetItemsAsync().Result!; // deadlock + null-forgiving!
-     Items.Add(data);
- }
+ [RelayCommand]
+ private async Task LoadItemsAsync(CancellationToken ct)
+ {
+     var result = await _api.GetItemsAsync(ct);
+     if (result.IsError) { StatusMessage = result.FirstError.Description; return; }
+     await _dispatcher.InvokeAsync(() => _itemsCache.Edit(u => u.Load(result.Value)), ct);
+ }
```

## 2. Security, Updates & IPC

| Category | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| WebView Security | `BLOCK` | `new PhotinoWindow`, `DevToolsEnabled`, `FileSystemAccessEnabled`, `GrantBrowserPermissions`, `JavascriptClipboardAccessEnabled` | Check if DevTools is gated strictly behind `#if DEBUG` and unused browser APIs are explicitly disabled | Explicit `Set*(false)` hardening on `PhotinoWindow`; `#if DEBUG` DevTools on `BlazorWebView`/`WebView2` |
| Update Integrity | `BLOCK` | `SHA1` in updater/feed verification, `http://` update URLs, missing Authenticode/notarization | Check `Velopack` `UpdateManager` feed manifests for mandatory `SHA-256` hashes | HTTPS-only feed + mandatory `SHA-256` + `CryptographicOperations.FixedTimeEquals` + code signing |
| IPC / Lifecycle | `CONCERNS` | `TcpListener` localhost IPC, missing `_host.StopAsync` / `Dispose`, non-atomic `classidcounter++` | Verify single-instance activation ACLs (`PipeOptions.CurrentUserOnly`) and window shutdown path | Named Pipes (`CurrentUserOnly`) / Unix Domain Sockets, `await _host.StopAsync`, `Interlocked.Increment` |

### Minimal Bad -> Good Diff (Hardened `PhotinoWindow`)

```diff
- var window = new PhotinoWindow().Load("wwwroot/index.html"); // permissive defaults!
+ var window = new PhotinoWindow()
+     .SetDevToolsEnabled(false)
+     .SetGrantBrowserPermissions(false)
+     .SetFileSystemAccessEnabled(false)
+     .SetJavascriptClipboardAccessEnabled(false)
+     .SetMediaAutoplayEnabled(false)
+     .Load(validatedLocalHtmlPath);
```

## 3. DPI, DI, Generators & C# Hygiene

| Category | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| DPI | `CONCERNS` | `HighDpiMode.SystemAware`, missing `ApplicationHighDpiMode` | Check `.csproj` + `Program.cs` + `app.manifest` together | `PerMonitorV2` + `ApplicationConfiguration.Initialize` |
| DI Composition | `CONCERNS` | `AddTransientFromNamespace`, `Assembly.GetTypes` DI loops | Note WPF/WinForms still forbid Native AOT in `.NET <= 10`, yet reflection DI still hides lifetime bugs | Explicit `AddSingleton`/`AddTransient` or `Pure.DI` compile-time DI |
| Generators | `CONCERNS` | `CompilationProvider` combined directly in `IIncrementalGenerator` output step | Verify if `CompilationProvider` is used only for a tiny cached metadata check or busts cache on every edit | Extract value-equatable records from `AdditionalTextsProvider` only |
| Immutability | `CONCERNS` | `{ get; set; }` on `*Dto`, `*Model`, `*Snapshot`, `*Message`, exposed `List<T>`/`Dictionary<K, V>` | Allow mutability ONLY on observable ViewModels (`[ObservableProperty]`/`BindableReactiveProperty`), Jot preference bags, and XAML dependency properties | `sealed record`, `readonly record struct`, `required init`/`init`, `IReadOnlyList<T>` |
| Zero-Copy | `CONCERNS` | `.ToArray`, `MemoryStream.ToArray`, `.Substring` in `Skia`/bitmap/IPC/plotting loops | Check if inside cold one-time startup vs per-frame / streaming hot path | `ReadOnlySpan<T>`, `ReadOnlyMemory<T>`, `IBufferWriter<byte>`, `ArrayPool<T>.Shared`, `MinMaxCache` |
| Visibility | `CONCERNS` | `public class *ViewModel`, `*Service`, `*Helper`, `*Repository`, `*Dto` | Keep `public` on XAML-instantiated `Window`/`Page`/`UserControl`/`IValueConverter`, `CsWinRT` projected types, and exported SDK/analyzer entry classes | `internal sealed` (or `internal readonly record struct` / `file`) by default |

## 4. Pass 2 False-Positive Filter Checklist

- [ ] Confirm `public partial class MainWindow : Window` / `UserControl` / `IValueConverter` stays `public` when required by XAML/`CsWinRT` before filing.
- [ ] Confirm `[ObservableProperty]` / `BindableReactiveProperty` ViewModel fields are NOT flagged as mutable DTOs (only DTOs/models/snapshots/messages).
- [ ] Confirm `FluentWindow`-style `OnClosed` / `OnApplyTemplate` / `ViewModelActivator` actually unsubscribes before filing.
- [ ] Confirm DevTools enablement is NOT already wrapped in `#if DEBUG` before filing.
- [ ] Do NOT recommend Native AOT on WPF or WinForms targets (`.NET <= 10` does not support Native AOT there).
