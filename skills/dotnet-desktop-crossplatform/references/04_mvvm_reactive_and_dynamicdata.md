# MVVM, ReactiveUI, R3 & DynamicData (.NET 8--10)

## Contents

- [1. `CommunityToolkit.Mvvm` Partial Properties and Validation](#1-communitytoolkitmvvm-partial-properties-and-validation)
- [2. `CommunityToolkit.Mvvm` Commands and Messengers](#2-communitytoolkitmvvm-commands-and-messengers)
- [3. `ReactiveUI.SourceGenerators`, Activation, and AOT](#3-reactiveuisourcegenerators-activation-and-aot)
- [4. `Cysharp/R3` Desktop Batching and `TimeProvider`](#4-cysharpr3-desktop-batching-and-timeprovider)
- [5. `DynamicData` `SourceCache`, `SourceList`, and Virtualization](#5-dynamicdata-sourcecache-sourcelist-and-virtualization)
- [6. MVVM / MVUX Decision Matrix and `Prism v9` Licensing](#6-mvvm--mvux-decision-matrix-and-prism-v9-licensing)

## 1. `CommunityToolkit.Mvvm` Partial Properties and Validation

Separate immutable domain DTOs from observable ViewModel boundaries. On
`C# 13/14` (`.NET 9/10`), declare `[ObservableProperty]` directly on
`partial` properties so XML docs, attributes, and WinRT (`CsWinRT 2.1.1+` /
`WUI3xxx`) projection rules attach cleanly to the property itself.

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

internal sealed record ProfileSnapshot(string DisplayName, string Email);

internal sealed partial class ProfileViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    private ProfileSnapshot _saved = new(string.Empty, string.Empty);

    public bool HasChanges =>
        !string.Equals(DisplayName, _saved.DisplayName, StringComparison.Ordinal);

    internal void ApplySnapshot(ProfileSnapshot snapshot)
    {
        _saved = snapshot;
        DisplayName = snapshot.DisplayName;
    }
}
```

### Pure Validation vs. `[ObservableValidator]` Under Native AOT

`ObservableValidator` (`INotifyDataErrorInfo` with `ConditionalWeakTable`
caching) works well on JIT targets, but `System.ComponentModel.DataAnnotations`
relies on reflection metadata that needs extra preservation under aggressive
Native AOT trimming. Prefer pure explicit validators returning immutable error
lists on AOT targets:

```csharp
internal readonly record struct FieldError(string PropertyName, string Message);

internal static class ProfileValidator
{
    internal static IReadOnlyList<FieldError> Validate(ProfileSnapshot draft)
    {
        if (string.IsNullOrWhiteSpace(draft.DisplayName))
        {
            return [new FieldError(nameof(draft.DisplayName), "Display name is required.")];
        }

        if (draft.DisplayName.Length > 80)
        {
            return [new FieldError(nameof(draft.DisplayName), "Maximum length is 80 characters.")];
        }

        return [];
    }
}
```

## 2. `CommunityToolkit.Mvvm` Commands and Messengers

### Cancellable `IAsyncRelayCommand` and Double-Submit Guard

`[RelayCommand(IncludeCancelCommand = true)]` generates both `SearchCommand` and
`SearchCancelCommand` with built-in `CancellationToken` lifecycle and
`IsRunning` tracking. Keep `AllowConcurrentExecutions = false` (default) to
prevent double-submits, and pair `CanExecute` with `[NotifyCanExecuteChangedFor]`
on every input property referenced by the predicate:

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

internal interface IItemCatalogClient
{
    Task<IReadOnlyList<CatalogEntry>> SearchAsync(string query, CancellationToken ct);
}

internal sealed record CatalogEntry(Guid Id, string Name);

internal sealed partial class SearchViewModel(IItemCatalogClient catalog) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string Query { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<CatalogEntry> Items { get; set; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = "Ready";

    private bool CanSearch() => !string.IsNullOrWhiteSpace(Query);

    [RelayCommand(
        CanExecute = nameof(CanSearch),
        IncludeCancelCommand = true,
        AllowConcurrentExecutions = false)]
    private async Task SearchAsync(CancellationToken ct)
    {
        Status = "Loading...";
        try
        {
            Items = await catalog.SearchAsync(Query.Trim(), ct);
            Status = $"Found {Items.Count}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled";
        }
    }
}
```

Keep `[RelayCommand]` methods `private` so callers bind only to the generated
`FooCommand` properties. Never replace async commands with `async void` click
handlers.

### `WeakReferenceMessenger` vs. `StrongReferenceMessenger`

| Messenger | Backing Reference | Leak Risk | Default Guidance |
| --- | --- | --- | --- |
| `WeakReferenceMessenger` | `ConditionalWeakTable` | **Low** (GC collects dead recipients) | `[+]` Default for Views / ViewModels |
| `StrongReferenceMessenger` | Strong dictionary | **High** if `UnregisterAll` missed | `[ ]` Only with guaranteed `IDisposable` scope |

Model messages as `internal sealed record` payloads, isolate workspaces with
typed `readonly record struct` channel tokens (no magic strings), implement
`IRecipient<TMessage>`, and inject `IMessenger` so unit tests stay isolated.
Still call `_messenger.UnregisterAll(this)` inside `Dispose()` so closed tabs
stop reacting immediately:

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

internal sealed record ThemeChangedMessage(bool IsDarkMode);

internal readonly record struct WorkspaceChannel(Guid WorkspaceId);

internal sealed partial class InspectorViewModel :
    ObservableObject,
    IRecipient<ThemeChangedMessage>,
    IDisposable
{
    private readonly IMessenger _messenger;

    [ObservableProperty]
    public partial bool IsDarkMode { get; set; }

    internal InspectorViewModel(IMessenger messenger)
    {
        _messenger = messenger;
        _messenger.Register<ThemeChangedMessage>(this);
    }

    public void Receive(ThemeChangedMessage message) => IsDarkMode = message.IsDarkMode;

    public void Dispose() => _messenger.UnregisterAll(this);
}
```

Avoid using messengers as a hidden service locator for direct 1-to-1 calls that
belong behind explicit DI interfaces.

## 3. `ReactiveUI.SourceGenerators`, Activation, and AOT

`ReactiveUI.SourceGenerators` replaces verbose `RaiseAndSetIfChanged` code with
compile-time generation and supports `IsAotCompatible=true` on `net10.0`. Use
`[Reactive(UseRequired = true)]` for non-nullable properties supplied at
construction instead of `= null!`, and always observe `ThrownExceptions` on
`ReactiveCommand` instances:

```csharp
using System.Reactive.Disposables;
using System.Reactive.Linq;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

internal sealed record OrderSummary(Guid Id, decimal Total);

internal interface IOrderGateway
{
    Task<OrderSummary> LoadAsync(Guid orderId, CancellationToken ct);
}

internal sealed partial class OrderDetailViewModel(IOrderGateway gateway) : ReactiveObject
{
    [Reactive(UseRequired = true)]
    private string _title;

    [Reactive]
    private OrderSummary _summary = new(Guid.Empty, 0m);

    [ReactiveCommand]
    private async Task LoadOrderAsync(Guid orderId, CancellationToken ct)
    {
        Summary = await gateway.LoadAsync(orderId, ct);
    }
}
```

Confirm exact attribute options against the pinned `ReactiveUI.SourceGenerators`
package line for your TFM (`net8.0`--`net10.0`). Enable
`<WarningsAsErrors>IL2026;IL3050</WarningsAsErrors>` in CI and avoid legacy
`Splat` assembly-scanning registration in AOT heads.

### Deterministic View Activation (`WhenActivated` + `WhenAnyValue`)

Cached tabs and navigated views reopen frequently. Implement
`IActivatableViewModel` so hot subscriptions run only while the view is active
and tear down cleanly on detach. Use `static` lambdas in `WhenAnyValue` and
`CombineLatest` to avoid accidental closure captures:

```csharp
internal sealed partial class TelemetryPaneViewModel : ReactiveObject, IActivatableViewModel
{
    public ViewModelActivator Activator { get; } = new();

    [Reactive]
    private string _filter = string.Empty;

    [Reactive]
    private string _latestAlert = "None";

    internal TelemetryPaneViewModel(IObservable<string> alertStream, TimeProvider timeProvider)
    {
        this.WhenActivated(disposables =>
        {
            this.WhenAnyValue(static vm => vm.Filter)
                .DistinctUntilChanged()
                .CombineLatest(alertStream, static (filter, alert) =>
                    string.IsNullOrEmpty(filter) ||
                    alert.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        ? alert
                        : "Filtered")
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(value => LatestAlert = value)
                .DisposeWith(disposables);

            _ = timeProvider;
        });
    }
}
```

For computed properties, prefer `ObservableAsPropertyHelper<T>` (or
`[ObservableAsProperty]`) inside `WhenActivated` with an explicit initial
value. Never subscribe to singleton event sources directly inside a constructor
without deterministic disposal.

## 4. `Cysharp/R3` Desktop Batching and `TimeProvider`

`R3`'s desktop adapters (`R3.Avalonia`, `R3.WPF`, `R3.WinUI`) coalesce
concurrent background notifications via an internal
`SwapListCore<Notification<T>>` queue drained by a single posted dispatcher
callback. This eliminates per-event closure allocations and dispatcher
starvation during high-frequency sensor or log bursts.

```csharp
using R3;

internal readonly record struct SensorSample(string SensorId, double Value);

internal sealed class LiveGaugeViewModel : IDisposable
{
    private readonly BindableReactiveProperty<string> _display = new("Idle");
    private readonly DisposableBag _disposables = new();

    public IReadOnlyBindableReactiveProperty<string> Display => _display;

    internal LiveGaugeViewModel(Observable<SensorSample> samples, TimeProvider timeProvider)
    {
        samples
            .Chunk(TimeSpan.FromMilliseconds(100), timeProvider)
            .Where(static batch => batch.Length > 0)
            .Select(static batch => $"{batch[^1].SensorId}: {batch[^1].Value:F2}")
            .ObserveOnCurrentSynchronizationContext()
            .Subscribe(value => _display.Value = value)
            .AddTo(ref _disposables);
    }

    public void Dispose()
    {
        _disposables.Dispose();
        _display.Dispose();
    }
}
```

Key `R3` hygiene rules:

- Inject BCL **`TimeProvider`** (and `FrameProvider` for render loops) so unit
  tests run instantaneously with `FakeTimeProvider`.
- Expose `IReadOnlyBindableReactiveProperty<T>` publicly while keeping the
  writable `BindableReactiveProperty<T>` field `private readonly`.
- **Null-forgiving default pitfall**: Do not copy `[CallerMemberName] string?
  propertyName = null!` signatures into application helpers; use non-null
  `[CallerMemberName] string propertyName = ""` instead.
- Enable `ObservableTracker.EnableTracking = true` in debug/test runs and
  verify zero leaked subscriptions remain after `Dispose()`.

## 5. `DynamicData` `SourceCache`, `SourceList`, and Virtualization

When live tables receive thousands of updates per second, mutating
`ObservableCollection<T>` item-by-item triggers one layout pass per item.
`DynamicData` propagates minimal diff change sets off the UI thread before
marshaling once to a virtualized container (`ItemsRepeater`,
`VirtualizingStackPanel`, `Ursa.Avalonia`).

- Use **`SourceCache<TObject, TKey>`** for keyed entities (O(1) lookup,
  deduplication, `Optional<T>` lookup with zero nulls).
- Use **`SourceList<T>`** for ordered sequences without a natural key (e.g.,
  log rings paired with `.Top(100)`).
- Always batch bulk mutations inside `_cache.Edit(updater => ...)` and dispose
  both the `CompositeDisposable` and `_cache` / `_list`.
- Inject a non-null `SynchronizationContext uiContext` (or framework dispatcher
  scheduler) rather than calling `SynchronizationContext.Current!`.

```csharp
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using DynamicData;
using DynamicData.Binding;

internal sealed record DeviceRow(string DeviceId, string Hostname, int CpuPercent);

internal sealed class DeviceListViewModel : IDisposable
{
    private readonly SourceCache<DeviceRow, string> _cache = new(static d => d.DeviceId);
    private readonly ReadOnlyObservableCollection<DeviceRow> _rows;
    private readonly CompositeDisposable _disposables = [];

    public ReadOnlyObservableCollection<DeviceRow> Rows => _rows;

    internal DeviceListViewModel(
        IObservable<string> filterText,
        SynchronizationContext uiContext)
    {
        var filter = filterText
            .Throttle(TimeSpan.FromMilliseconds(150))
            .DistinctUntilChanged()
            .Select(static text => new Func<DeviceRow, bool>(d =>
                string.IsNullOrWhiteSpace(text) ||
                d.Hostname.Contains(text, StringComparison.OrdinalIgnoreCase)));

        _cache.Connect()
            .Filter(filter)
            .Sort(SortExpressionComparer<DeviceRow>.Descending(static d => d.CpuPercent))
            .ObserveOn(uiContext)
            .Bind(out _rows)
            .Subscribe()
            .DisposeWith(_disposables);
    }

    internal void ApplyBatch(IReadOnlyList<DeviceRow> updates) =>
        _cache.Edit(updater => updater.AddOrUpdate(updates));

    internal bool TryGetCpu(string deviceId, out int cpuPercent)
    {
        var lookup = _cache.Lookup(deviceId);
        if (lookup.HasValue)
        {
            cpuPercent = lookup.Value.CpuPercent;
            return true;
        }

        cpuPercent = 0;
        return false;
    }

    public void Dispose()
    {
        _disposables.Dispose();
        _cache.Dispose();
    }
}
```

### Key `DynamicData` Operators

| Operator | Source | Purpose |
| --- | --- | --- |
| `Filter` | Cache / List | Dynamic `IObservable<Func<T, bool>>` or static predicate |
| `Transform` | Cache / List | Change-tracked projection (prefer over LINQ `Select`) |
| `TransformMany` | Cache | Flatten one-to-many item relationships |
| `Sort` | Cache / List | Incremental ordering via `SortExpressionComparer<T>` |
| `Bind` | Cache / List | Sync diffs into `ReadOnlyObservableCollection<T>` / `IObservableCollection<T>` |
| `Group` | Cache | Group items by key selector |
| `Top` | Cache / List | Keep first N sorted entries (ideal for rolling log viewers) |
| `DistinctValues` | Cache | Live distinct dropdown options from a property |
| `AutoRefresh` | Cache | Re-evaluate when a mutable `INotifyPropertyChanged` property fires |
| `Except` / `And` / `Or` | Cache | Set operations across multiple caches |

Anti-patterns to avoid:

- Storing mutable entities inside `SourceCache` (breaks diff tracking; replace
  immutable `sealed record` instances via `AddOrUpdate`).
- Binding before `ObserveOn(uiContext)` (causes cross-thread exceptions).
- Calling `ObservableCollection.Add`/`Clear` inside loops instead of `Edit(...)`.

## 6. MVVM / MVUX Decision Matrix and `Prism v9` Licensing

| Library | Core Model | Boilerplate Strategy | Native AOT | License | Best Fit |
| --- | --- | --- | --- | --- | --- |
| **`CommunityToolkit.Mvvm`** | Classic MVVM (`ObservableObject`) | Source-gen `partial` `[ObservableProperty]` / `[RelayCommand]` | `[+]` Strong (watch `[ObservableValidator]`) | MIT | Default greenfield choice (Avalonia, MAUI, desktop) |
| **`ReactiveUI` + `SourceGenerators`** | Reactive MVVM (`WhenAnyValue`) | `[Reactive(UseRequired=true)]` / `[ReactiveCommand]` | `[+]` `IsAotCompatible` (`net10.0`) | MIT | Multi-stream interdependent forms & workflows |
| **`Cysharp/R3`** | Zero-alloc push reactive | Direct API + `TimeProvider` | `[+]` Strong | MIT | High-frequency telemetry, lab/trading UIs, frame loops |
| **`Uno MVUX`** | Unidirectional immutable snapshots | Source-gen `IFeed<T>` / `IState<T>` proxies | `[+]` Skia desktop heads | Apache-2.0 | Uno apps preferring immutable message states |
| **`Prism v9`** | Modular MVVM + regions + dialogs | Classic + container abstractions | `[ ]` Verify container | **Dual (Commercial above thresholds)** | Legacy Prism migrations or approved commercial licensing |

**`Prism v9` licensing note**: `Prism v9` moved from pure MIT to a dual
license (free below community revenue/seat thresholds; paid commercial licenses
above thresholds). Verify legal approval before adopting `Prism v9` or
upgrading from `Prism v8`. For OSS-friendly equivalents, pair Generic Host DI
(or `Pure.DI`) with `CommunityToolkit.Mvvm` and framework-native navigation /
overlay services (`FluentAvalonia`, `Ursa.Avalonia`, `Uno.Extensions`).
