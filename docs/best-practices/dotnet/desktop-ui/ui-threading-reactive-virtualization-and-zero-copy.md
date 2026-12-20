# UI Threading, Reactive Streams, Virtualization & Zero-Copy Rendering

- **Domain**: `desktop-ui` (Stage 3 Best-Practice Guide)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (C# `12 / 13 / 14`; strictly capped at `net10.0`)
- **Side**: Desktop Client (Avalonia, WPF, WinUI 3, WinForms, Uno Platform, MAUI Desktop, `Terminal.Gui` v2)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-014/01`, `INV-014/02`, `INV-014/03`, `INV-006/02`
- **Decision Counts**: **`6 [+] BP` / `3 [ ] CP` / `5 [-] AP` = `14` decisions**

---

## 1. Context & When to Apply

Desktop UI applications run a single-threaded message loop (UI thread / dispatcher) that must render frames at `60--120 Hz` while receiving asynchronous data from sockets, sensors, databases, and background workers. Violating thread affinity crashes the process; flooding the dispatcher freezes input; failing to virtualize or pool buffers triggers GC pauses and OOM; forgetting to detach static events leaks entire window graphs permanently.

Apply this guide when building or reviewing desktop ViewModels, background-to-UI pipelines, live data grids/lists, real-time charts, GPU shader panels, or async WinForms/WPF/WinUI/Avalonia/`Terminal.Gui` flows on **`.NET 8 / 9 / 10`**.

**License & Hygiene Notes**:
- All cited repositories (`Cysharp/R3`, `reactivemarbles/DynamicData`, `CommunityToolkit/dotnet`, `microsoft/vs-threading`, `ScottPlot/ScottPlot`, `Sergio0694/ComputeSharp`, `lepoco/wpfui`, `amwx/FluentAvalonia`, `irihitech/Ursa.Avalonia`, `gui-cs/Terminal.Gui`, `microsoft/WPF-Samples`, `AvaloniaUI/Avalonia.Samples`, `dotnet/maui-samples`) are MIT (with `dotnet/samples` `CC-BY-4.0` prose / `MIT` code). All snippets below are **minimal, original `.NET 8--10` illustrations**.
- **C# Hygiene Defaults** enforced in every recommended snippet:
  - Zero unflagged `null!`, `default!`, or `!.` (use `Option<T>`, `Optional<T>`, `Result<T, E>`, `required init`, `Try*`, or `[]`).
  - Immutable domain DTOs/snapshots (`sealed record`, `readonly record struct`, `IReadOnlyList<T>`) separated cleanly from observable UI bindings.
  - Zero-copy spans/buffers (`ReadOnlySpan<T>`, `ArrayPool<T>.Shared`, span-based render locks, `MinMaxCache`).
  - `internal sealed` by default for ViewModels, services, and helpers (`public` reserved strictly for exported contracts or XAML/`CsWinRT`-instantiated `Window`/`UserControl` classes).

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Title | 5-Pillar Justification Summary | Primary Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Deadlock-Free UI Thread Marshaling | Correctness `[+]`, Perf `[+]`, Portability `[+]`: async main-thread switching & session-scoped cancellation prevent hangs and orphaned callbacks. | `vs-threading @ 91c55df` (`P14`), `Terminal.Gui @ 7fae960` (`P16`) |
| `BP-02` | `[+]` | Bounded `Channel<T>` Producer-to-UI Batching | Security/DoS `[+]`, Perf `[+]`, Correctness `[+]`: caps memory under bursts and drains batches per frame instead of flooding the dispatcher. | `.NET 8--10` BCL, `INV-006/02` |
| `BP-03` | `[+]` | `R3` `ObserveOnDispatcher` & `TimeProvider` | Perf `[+]`, Correctness `[+]`, AOT `[+]`: `SwapListCore` avoids per-event closure allocations; `TimeProvider` eliminates flaky `Task.Delay` tests. | `Cysharp/R3 @ a8d5fb3` (`P06`, `P07`) |
| `BP-04` | `[+]` | `DynamicData` `SourceCache` & `Optional<T>` | Correctness `[+]`, Perf `[+]`, Hygiene `[+]`: `notnull` keys, immutable read views, `Optional<T>` lookups, and batched diff updates. | `DynamicData @ 350de58` (`P12`) |
| `BP-05` | `[+]` | Zero-Copy Rendering, `MinMaxCache` & GPU Cleanup | Perf `[+]`, Memory `[+]`, Correctness `[+]`: O(pixels) plotting, pooled/span frame locks, and weak shader-panel tracking avoid LOH & GPU leaks. | `ScottPlot @ fb3f5aa` (`P16`), `ComputeSharp @ 40dbe40` (`P15`) |
| `BP-06` | `[+]` | Leak-Free Events, Messengers & Activation | Correctness `[+]`, Ops `[+]`: `WeakReferenceMessenger`, `ViewModelActivator`, and `OnClosed`/`OnApplyTemplate` detachments prevent pinned windows. | `CommunityToolkit/dotnet @ b135626` (`P03`), `wpfui @ 35eae0e` (`P04`), `FluentAvalonia @ e6def96` (`P07`), `ReactiveUI @ ca374aa` (`P11`) |
| `CP-01` | `[ ]` | `.NET 9/10` WinForms Async UI APIs | Correctness `[+]`, Portability `[ ]`: `Control.InvokeAsync` is stable on `.NET 9+`; `ShowDialogAsync` carries `WFO5001`/`WFO5002` experimental flags. | `INV-014/02` official docs table |
| `CP-02` | `[ ]` | UI Virtualization & MIT DataGrid Alternatives | Perf `[+]`, Licensing `[+]`: virtualize large lists (`ItemsRepeater`/`RecyclingMode`); use MIT `Ursa.Avalonia` instead of archived `TreeDataGrid`. | `Ursa.Avalonia @ bb55b17`, `TreeDataGrid @ 914572f` (archived) |
| `CP-03` | `[ ]` | `StrongReferenceMessenger` on Hot Paths | Perf `[+]`, Leak Risk `[-]`: faster dispatch only when every recipient deterministically calls `UnregisterAll(this)` on unload/dispose. | `CommunityToolkit/dotnet @ b135626` (`P04`) |
| `AP-01` | `[-]` | `async void` Startup & `.Result`/`.Wait()` Deadlocks | Correctness `[-]`: unobserved exceptions crash processes; sync blocking deadlocks `SynchronizationContext`. | `Avalonia.Samples @ 662a89f` (`P02`), `vs-threading` (`VSTHRD002`/`100`/`110`) |
| `AP-02` | `[-]` | Unbounded Event-to-Dispatcher Flooding | Security/DoS `[-]`, Perf `[-]`: freezes UI thread and exhausts heap when background producers outpace frame rate. | `INV-006/02`, `Cysharp/R3` (`P06`), `DynamicData` (`P12`) |
| `AP-03` | `[-]` | Static-Event, GPU & Unmanaged GDI/Tray Leaks | Correctness `[-]`, Security `[-]`: static `Hwnd`, missing `DestroyIcon`, or un-cleared `ShaderRunner` leak handles and break multi-window apps. | `maui-samples @ a04fa61` (`P14`), `wpfui` (`P04`), `ComputeSharp` (`P15`) |
| `AP-04` | `[-]` | `= null!` Reactive Defaults & Unchecked Casts | Maintainability `[-]`, Correctness `[-]`: hides nullability holes and throws `InvalidCastException` / `NaN` on DPI/template changes. | `Cysharp/R3 @ a8d5fb3` (`P08`), `WPF-Samples @ 0cf3564` (`P06`) |
| `AP-05` | `[-]` | `SystemAware` DPI & Uncompiled Theme `Regex` | Correctness `[-]`, Security/Perf `[-]`: blurry multi-monitor scaling, ReDoS/alloc churn, and bare `catch` swallowing OS theme faults. | `dotnet/samples @ 0548526` (`P12`), `FluentAvalonia @ e6def96` (`P08`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Deadlock-Free UI Thread Marshaling Across Desktop Hosts

- **Why Best Practice**: All five pillars favor explicit async marshaling with cancellation tied to the owning window or dialog session (`microsoft/vs-threading @ 91c55df`, `JoinableTaskFactory.cs` L173--L214; `gui-cs/Terminal.Gui @ 7fae960`, `ApplicationDispatchExtensions.cs` L23--L85). Pending callbacks automatically cancel when a modal closes instead of mutating disposed views.
- **Why Not Alternatives**: Calling `Dispatcher.Invoke(...)` synchronously or `.Result` on background tasks blocks the message pump and deadlocks when the background task tries to resume on the captured `SynchronizationContext`.

| Framework | Recommended Async UI Marshal API | Cancellation / Owner Scope |
| --- | --- | --- |
| **WPF / VS Extensions** | `await jtf.SwitchToMainThreadAsync(alwaysYield: true, ct)` / `Dispatcher.InvokeAsync` | `CancellationToken` (`DispatcherPriority.Background` for non-urgent updates) |
| **WinUI 3 / MAUI Windows** | `dispatcherQueue.TryEnqueue(priority, () => ...)` | Check `bool` return (false during shutdown) |
| **Avalonia UI** | `await Dispatcher.UIThread.InvokeAsync(..., DispatcherPriority.Background, ct)` | Cancel on window close / view unload |
| **WinForms (`.NET 9/10`)** | `await control.InvokeAsync(..., ct)` | Guard `!control.IsDisposed` |
| **`Terminal.Gui` v2** | `await app.InvokeAsync(sessionToken, action, ct)` | Cancels automatically when `SessionToken` ends |

```csharp
// Original .NET 8-10 pattern: deadlock-free async UI update with cancellation
internal sealed class StatusUpdater(Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf)
{
    public async Task ApplyAsync(Action<string> setText, string nextStatus, CancellationToken ct)
    {
        await jtf.SwitchToMainThreadAsync(alwaysYield: true, ct);
        if (!ct.IsCancellationRequested)
            setText(nextStatus);
    }
}
```

### `[+] BP-02`: Bounded `Channel<T>` Producer-to-UI Batching

- **Why Best Practice**: Protects against DoS/OOM and UI freezes when high-frequency producers (TCP/gRPC streams, serial ports, file watchers) emit thousands of events per second. Setting `BoundedChannelFullMode.DropOldest` (with a drop counter) or coalescing into a `List<T>` snapshot once per `PeriodicTimer` frame keeps UI updates strictly bounded (`INV-006/02`).
- **Why Not Alternatives**: Calling `Dispatcher.BeginInvoke` once per incoming packet floods the dispatcher queue faster than it can drain, starving keyboard/mouse input and leaking pending delegate closures.

```csharp
using System.Threading.Channels;

internal sealed record TelemetrySample(long Sequence, double Value);

internal sealed class UiBatchPump(TimeProvider clock, Action<IReadOnlyList<TelemetrySample>> applyBatch)
    : IAsyncDisposable
{
    private readonly Channel<TelemetrySample> _channel = Channel.CreateBounded<TelemetrySample>(
        new BoundedChannelOptions(1024)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            AllowSynchronousContinuations = false,
        },
        itemDropped: static _ => Interlocked.Increment(ref s_droppedCount));

    private static long s_droppedCount;
    private readonly CancellationTokenSource _cts = new();
    private Task _loop = Task.CompletedTask;

    public bool TryEnqueue(TelemetrySample sample) => _channel.Writer.TryWrite(sample);

    public void Start() => _loop = Task.Run(RunAsync);

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33), clock); // ~30 Hz UI batch
        var batch = new List<TelemetrySample>(256);

        while (await timer.WaitForNextTickAsync(_cts.Token).ConfigureAwait(false))
        {
            batch.Clear();
            while (batch.Count < 256 && _channel.Reader.TryRead(out var item))
                batch.Add(item);

            if (batch.Count > 0)
                applyBatch(batch.AsReadOnly());
        }
    }

    public async ValueTask DisposeAsync()
    {
        _channel.Writer.TryComplete();
        await _cts.CancelAsync().ConfigureAwait(false);
        try { await _loop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        _cts.Dispose();
    }
}
```

### `[+] BP-03`: `R3` Zero-Allocation `ObserveOnDispatcher` & `TimeProvider`

- **Why Best Practice**: `Cysharp/R3 @ a8d5fb3` (`src/R3.WPF/ObserveOnExtensions.cs` L29--L55) drains buffered notifications through `SwapListCore<Notification<T>>` behind one reusable `postCallback`, eliminating per-event dispatcher allocations. On Avalonia, `AppBuilderR3InitializeExtensions.cs` (L6--L33) defers `UseR3(...)` until `AfterSetup` with an explicit unhandled-exception handler (`P07`). Replacing `IScheduler` with BCL `TimeProvider` cuts overhead and enables deterministic `FakeTimeProvider` unit tests.
- **Why Not Alternatives**: Classic `System.Reactive` terminates subscriptions silently on the first unhandled `OnError` and incurs heavier `IScheduler` allocations. Note: R3 operators do **not** lock concurrent producers -- call `.Synchronize()` immediately after any multi-threaded `Subject<T>`.

```csharp
using R3;

internal sealed class LiveGaugeViewModel : IDisposable
{
    private DisposableBag _bag;
    private readonly BindableReactiveProperty<double> _latest = new(0.0);

    public IReadOnlyBindableReactiveProperty<double> Latest => _latest;

    public LiveGaugeViewModel(Observable<double> sensorStream, TimeProvider clock)
    {
        sensorStream
            .Synchronize()
            .ThrottleLast(TimeSpan.FromMilliseconds(50), clock)
            .ObserveOnCurrentSynchronizationContext()
            .Subscribe(_latest, static (value, target) => target.Value = value)
            .AddTo(ref _bag);
    }

    public void Dispose()
    {
        _bag.Dispose();
        _latest.Dispose();
    }
}
```

### `[+] BP-04`: `DynamicData` `SourceCache<TObject, TKey>` with `Optional<T>`

- **Why Best Practice**: `reactivemarbles/DynamicData @ 350de58` (`src/DynamicData/Cache/SourceCache.cs` L20--L64) enforces `where TObject : notnull where TKey : notnull`, exposes immutable `IReadOnlyList`/`IReadOnlyDictionary` snapshots, returns `Optional<TObject>` from `Lookup(key)` (zero gratuitous `null`), and batches diffed `IChangeSet` emissions before updating UI-bound collections.
- **Why Not Alternatives**: Mutating `ObservableCollection<T>` directly from background threads throws `NotSupportedException`, and replacing the entire collection on every tick destroys scroll position and forces full layout passes.

```csharp
using DynamicData;

internal sealed record OrderRow(string OrderId, string Status, decimal Total);

internal sealed class OrderListStore : IDisposable
{
    private readonly SourceCache<OrderRow, string> _cache = new(static o => o.OrderId);
    private readonly IDisposable _subscription;

    public OrderListStore(TimeProvider clock, Action<IChangeSet<OrderRow, string>> bindToUi)
    {
        _subscription = _cache
            .Connect()
            .Batch(TimeSpan.FromMilliseconds(50))
            .Subscribe(bindToUi);
    }

    public void UpsertBatch(IReadOnlyList<OrderRow> rows) => _cache.Edit(updater => updater.AddOrUpdate(rows));

    public bool TryGetOrder(string orderId, out OrderRow row)
    {
        var found = _cache.Lookup(orderId);
        if (found.HasValue)
        {
            row = found.Value;
            return true;
        }
        row = new OrderRow(string.Empty, string.Empty, 0m);
        return false;
    }

    public void Dispose()
    {
        _subscription.Dispose();
        _cache.Dispose();
    }
}
```

### `[+] BP-05`: Zero-Copy Rendering, `MinMaxCache` & GPU Resource Cleanup

- **Why Best Practice**: On plotting, video, and shader surfaces, per-frame array copies hit the LOH and cause visible stutter. `ScottPlot/ScottPlot @ fb3f5aa` (`FastSignalSourceDouble.cs` L3--L42) maintains a `MinMaxCache` over `IReadOnlyList<double>` so panning millions of points renders in O(width pixels). For `SkiaSharp` / `WriteableBitmap`, write directly into locked back-buffer spans via `ArrayPool<T>.Shared` scratch buffers. For GPU panels (`Sergio0694/ComputeSharp @ 40dbe40`, `MainWindow.xaml.cs` L18--L40), track panels in a `ConditionalWeakTable` and clear `ShaderRunner` on shutdown.
- **Why Not Alternatives**: Cloning `double[]` or `byte[]` on every frame triggers Gen2/LOH collections; holding strong references to shader panels keeps swap chains and VRAM pinned after windows close.

```csharp
using System.Buffers;
using System.Runtime.CompilerServices;

internal static class FrameBufferBlitter
{
    public static void CopyLuminanceToBgra(ReadOnlySpan<byte> luma, Span<byte> bgraTarget)
    {
        if (bgraTarget.Length < luma.Length * 4)
            throw new ArgumentException("Target buffer too small for BGRA expansion.", nameof(bgraTarget));

        for (int i = 0; i < luma.Length; i++)
        {
            byte v = luma[i];
            int dst = i * 4;
            bgraTarget[dst] = v;
            bgraTarget[dst + 1] = v;
            bgraTarget[dst + 2] = v;
            bgraTarget[dst + 3] = 255;
        }
    }

    public static void ProcessPooled(int byteCount, Action<Span<byte>> writeFrame)
    {
        byte[] rented = ArrayPool<byte>.Shared.Rent(byteCount);
        try
        {
            writeFrame(rented.AsSpan(0, byteCount));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}

internal sealed class ShaderPanelRegistry<TPanel> where TPanel : class
{
    private readonly ConditionalWeakTable<TPanel, object> _livePanels = [];

    public void Track(TPanel panel) => _livePanels.AddOrUpdate(panel, new object());
    public void ForEachLive(Action<TPanel> detach)
    {
        foreach (var pair in _livePanels)
            detach(pair.Key);
    }
}
```

### `[+] BP-06`: Deterministic Leak Prevention (`WeakReferenceMessenger`, Activation & Unsubscription)

- **Why Best Practice**: The #1 desktop memory leak is a singleton event/messenger pinning closed windows (`CommunityToolkit/dotnet @ b135626`, `WeakReferenceMessenger.cs` L14--L34; `lepoco/wpfui @ 35eae0e`, `FluentWindow.cs` L89--L92, L122--L125; `amwx/FluentAvalonia @ e6def96`, `FAContentDialog.cs` L25--L42; `reactiveui/ReactiveUI @ ca374aa`, `ViewModelActivator.cs` L15--L45). Default to `WeakReferenceMessenger`, detach previous template-part events inside `OnApplyTemplate`, unsubscribe static theme events in `OnClosed`, and tie subscriptions inside recycled list items to visual-tree activation (`WhenActivated`) rather than constructor lifetime.
- **Why Not Alternatives**: Constructor-scoped subscriptions on singleton stores leak every time a tab, modal, or virtualized row is recycled.

```csharp
using CommunityToolkit.Mvvm.Messaging;

internal sealed record ThemeChangedMessage(string ThemeName);

internal sealed class SettingsPanelController : IDisposable
{
    private readonly IMessenger _messenger;

    public SettingsPanelController(IMessenger messenger)
    {
        _messenger = messenger;
        _messenger.Register<SettingsPanelController, ThemeChangedMessage>(
            this,
            static (recipient, message) => recipient.OnThemeChanged(message.ThemeName));
    }

    private void OnThemeChanged(string themeName) { /* Update local immutable view state */ }

    public void Dispose() => _messenger.UnregisterAll(this);
}
```

---

### `[ ] CP-01`: `.NET 9/10` WinForms Async UI APIs (`Control.InvokeAsync`, `WFO5001`/`WFO5002`)

- **Apply Only When**: Maintaining or modernizing Windows Forms apps on `.NET 9` or `.NET 10` that need async UI marshaling without `async void` or `BeginInvoke` callback soup.
- **Do NOT Apply When**: Multi-targeting `net8.0-windows` or `net48` (where `Control.InvokeAsync` is unavailable), or when strict warning-as-error policies disallow experimental diagnostics (`WFO5001` / `WFO5002`).
- **Why Conditional**: `Control.InvokeAsync` is **stable** in `.NET 9+`, while `Form.ShowAsync`, `Form.ShowDialogAsync`, and `TaskDialog.ShowDialogAsync` remain guarded by experimental diagnostic IDs (`WFO5001`/`WFO5002`) requiring explicit review before upgrading across SDK releases (`INV-014/02`).

```csharp
// Minimal .NET 9/10 WinForms pattern (Control.InvokeAsync is stable; check IsDisposed):
internal static Task SetLabelAsync(System.Windows.Forms.Control control, Action update, CancellationToken ct) =>
    control.IsDisposed ? Task.CompletedTask : control.InvokeAsync(update, ct).AsTask();
```

### `[ ] CP-02`: UI Virtualization & MIT DataGrid Alternatives (`Ursa.Avalonia` vs. Archived `TreeDataGrid`)

- **Apply Only When**: Rendering collections exceeding ~`100` visual rows or deeply nested hierarchies.
- **Do NOT Apply When**: Building tiny static settings lists (`< 25` rows) where virtualization container-recycling adds layout complexity for negligible gain.
- **Why Conditional**: Virtualization (`ItemsRepeater`, `VirtualizingStackPanel` with `VirtualizationMode.Recycling`) drastically reduces memory and measure/arrange time, **but** requires stateless/activatable row ViewModels (`BP-06`) because visual containers are reused for different data items. On Avalonia, note that `AvaloniaUI/Avalonia.Controls.TreeDataGrid` (`914572f`) is **archived** -- newer active development moved to commercial Avalonia Accelerate tiers. Use MIT `irihitech/Ursa.Avalonia` (`bb55b17`) or standard virtualized controls unless commercial licensing is approved.

### `[ ] CP-03`: `StrongReferenceMessenger` on Ultra-Hot Paths

- **Apply Only When**: Profiling proves `WeakReferenceMessenger` conditional-weak-table overhead matters inside a tight intra-process broadcast loop **and** every recipient has guaranteed deterministic `Dispose()` / `OnClosed()` lifecycle.
- **Do NOT Apply When**: Recipients are transient Views/ViewModels created by navigation stacks, recycled list items, or GC-managed callers where a single missed `UnregisterAll(this)` leaks the entire UI subtree forever (`CommunityToolkit/dotnet @ b135626`, `StrongReferenceMessenger.cs` L15--L22).
- **Why Conditional**: Trades automatic GC safety for lower registration/dispatch overhead. Enforce `UnregisterAll(this)` via analyzer or unit test if adopted.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: `async void` Startup Loops & `.Result`/`.Wait()` UI Deadlocks

- **What It Looks Like**: `AvaloniaUI/Avalonia.Samples @ 662a89f` (`App.axaml.cs` L58, L83--L114, `P02`) declares `public static async void RegisterAppServices(...)` unawaited from `Initialize()`, and calls mutable `Services = null!`. Similarly, blocking on `.Result`/`.Wait()` inside click handlers stalls the dispatcher.
- **Why It Is a Bad Practice**: Unobserved exceptions from `async void` terminate the process; racing startup against unawaited settings loads produces intermittent null state; `.Result`/`.Wait()` deadlocks `SynchronizationContext`.
- **Replace With**: Synchronous DI root construction (`OnFrameworkInitializationCompleted`), constructor injection, `await jtf.SwitchToMainThreadAsync(...)` (`BP-01`), and `VSTHRD002`/`VSTHRD100`/`VSTHRD110` analyzers.

### `[-] AP-02`: Unbounded Event-to-Dispatcher Flooding

- **What It Looks Like**: Pushing every socket packet or sensor event straight to `Dispatcher.BeginInvoke` or `Channel.CreateUnbounded<T>()` without batching, `ThrottleLast`, or `DynamicData.Batch(...)`.
- **Why It Is a Bad Practice**: Dispatcher priority queues grow unboundedly, input latency spikes to seconds, and memory exhausts under bursty feeds (`INV-006/02`).
- **Replace With**: Bounded `Channel<T>` (`BP-02`), `R3` `ThrottleLast` + `ObserveOnCurrentSynchronizationContext()` (`BP-03`), or `DynamicData` `Batch(...)` (`BP-04`).

### `[-] AP-03`: Static-Event, GPU Shader & Unmanaged GDI/Tray Leaks

- **What It Looks Like**: `dotnet/maui-samples @ a04fa61` (`MauiWinUIWindowExtensions.cs` L7--L35, `TrayService.cs` L7--L21, `P14`) stores a single global `public static IntPtr Hwnd { get; set; }`, calls Win32 `LoadImage` without checking `IntPtr.Zero` or calling `DestroyIcon`, and omits `IDisposable`. Other common culprits: un-unsubscribed `ApplicationThemeManager.Changed` or forgetting to clear `ComputeSharp` `panel.ShaderRunner` on shutdown.
- **Why It Is a Bad Practice**: Breaks multi-window apps, leaks OS GDI/USER handles until window creation fails, and pins VRAM/window graphs permanently.
- **Replace With**: Per-window `WindowNative.GetWindowHandle(window)`, `SafeHandle`/`IDisposable` wrapping unmanaged icons, `ConditionalWeakTable` shader tracking (`BP-05`), and symmetric `OnClosed`/`OnApplyTemplate` event unsubscription (`BP-06`).

### `[-] AP-04`: `= null!` Reactive Defaults & Unchecked Casts

- **What It Looks Like**: `Cysharp/R3 @ a8d5fb3` (`BindableReactiveProperty.cs` L23, L41, `P08`) uses `[CallerMemberName] string? propertyName = null!`, and `microsoft/WPF-Samples @ 0cf3564` (`DpiAwareImage.cs` L24, L66, `P06`) uses unguarded `sender as BitmapImage` and division without checking `bestScale <= 0`.
- **Why It Is a Bad Practice**: Defeats nullable reference-type safety, hides contract bugs, and produces `NullReferenceException` / `NaN` during DPI changes.
- **Replace With**: Pattern matching (`if (sender is not BitmapImage img || bestScale <= 0) return;`), `string propertyName = ""`, `Optional<T>`/`Result<T, E>`, and `required init`.

```csharp
// [-] BAD (AP-04 anti-pattern): unguarded cast + divide-by-zero risk + null-forgiving default
// string? name = null!;
// var img = sender as BitmapImage;
// double ratio = dpi / bestScale;

// [+] GOOD: explicit non-null default + pattern guard
internal static double ComputeScaleRatio(object sender, double dpi, double bestScale)
{
    if (sender is not BitmapImage || bestScale <= 0.0)
        return 1.0;
    return dpi / bestScale;
}
```

### `[-] AP-05`: Legacy WinForms `SystemAware` DPI & Uncompiled Theme `Regex` / Bare `catch`

- **What It Looks Like**: `dotnet/samples @ 0548526` (`FlexGridShowcaseDemo/cs/Program.cs` L8--L15, `P12`) sets `HighDpiMode.SystemAware` manually; `amwx/FluentAvalonia @ e6def96` (`LinuxThemeResolver.cs` L8--L62, `FluentAvaloniaTheme.windows.cs` L13--L95, `P08`) creates uncompiled `new Regex(...)` per call, parses bytes without `CultureInfo.InvariantCulture`, and swallows errors in bare `catch` blocks.
- **Why It Is a Bad Practice**: Blurry bitmap scaling across mixed-DPI Windows 11 monitors, allocation churn/ReDoS risk, and invisible OS theme failures.
- **Replace With**: `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` + `ApplicationConfiguration.Initialize()`, `[GeneratedRegex(..., RegexOptions.NonBacktracking)]` on `ReadOnlySpan<char>`, `TryParse(..., CultureInfo.InvariantCulture, out _)`, and typed `catch` blocks with structured logging.

---

## 5. Production Hardening & Review Checklist

- `[ ]` **Zero `async void` outside event handlers**; zero `.Result` / `.Wait()` on the UI thread (`VSTHRD002`/`100`/`110` enabled).
- `[ ]` **Bounded producer-to-UI handoff**: high-frequency streams pass through a bounded `Channel<T>`, `R3` `ThrottleLast`, or `DynamicData` `Batch` (`~16--50 ms`).
- `[ ]` **R3 concurrency contract**: `.Synchronize()` or `ObserveOn*` placed immediately after every multi-threaded source; `ObservableTracker.EnableTracking` enabled in tests.
- `[ ]` **No `null!` / `default!` / `!.`**: use `Optional<T>`, `Option<T>`, `Result<T, E>`, `Try*`, and pattern guards.
- `[ ]` **Immutable snapshots**: DTOs/messages cross thread boundaries as `sealed record`, `readonly record struct`, or `IReadOnlyList<T>`.
- `[ ]` **Zero-copy hot paths**: large plots use `MinMaxCache`; frame blitters use `Span<byte>` + `ArrayPool<byte>.Shared`; shader panels tracked via `ConditionalWeakTable` and detached on shutdown.
- `[ ]` **Leak symmetry**: every static event, `StrongReferenceMessenger`, template part, and unmanaged `HICON`/`Hwnd` is unsubscribed/disposed in `OnClosed` / `OnApplyTemplate` / `Dispose`.
- `[ ]` **Visibility hygiene**: ViewModels, services, and helpers are `internal sealed` (`public` strictly on XAML/framework-instantiated windows/controls or exported contracts).
- `[ ]` **DPI & licensing**: WinForms uses `PerMonitorV2`; Avalonia avoids archived `TreeDataGrid` unless commercial tier is approved; target TFMs capped at `net8.0` / `net9.0` / `net10.0`.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- `INV-014` Reports:
  - `INV-014/01` (`Avalonia.Samples @ 662a89f`, `FluentAvalonia @ e6def96`, `Ursa.Avalonia @ bb55b17`, `maui-samples @ a04fa61`)
  - `INV-014/02` (`WPF-Samples @ 0cf3564`, `wpfui @ 35eae0e`, `dotnet/samples @ 0548526`, `Terminal.Gui @ 7fae960`)
  - `INV-014/03` (`Cysharp/R3 @ a8d5fb3`, `ReactiveUI @ ca374aa`, `DynamicData @ 350de58`, `CommunityToolkit/dotnet @ b135626`, `vs-threading @ 91c55df`, `ComputeSharp @ 40dbe40`, `ScottPlot @ fb3f5aa`)
- Cross-ref: `INV-006/02`
