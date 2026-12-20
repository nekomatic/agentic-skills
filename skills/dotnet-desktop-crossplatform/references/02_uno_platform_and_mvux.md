# Uno Platform Skia Desktop & MVUX (.NET 8--10)

## Contents

- [1. Skia Desktop Host Setup and Explicit DI](#1-skia-desktop-host-setup-and-explicit-di)
- [2. MVUX Immutable `IFeed<T>`, `IState<T>`, and `Message<T>`](#2-mvux-immutable-ifeedt-istatet-and-messaget)
- [3. C# Markup vs. Compiled XAML `x:Bind`](#3-c-markup-vs-compiled-xaml-xbind)
- [4. `Uno.Extensions` Navigation and Secret-Free Configuration](#4-unoextensions-navigation-and-secret-free-configuration)
- [5. Native AOT, Trimming, and `JsonSerializerContext`](#5-native-aot-trimming-and-jsonserializercontext)
- [6. Reusing `CommunityToolkit.WinUI` Across Platforms](#6-reusing-communitytoolkitwinui-across-platforms)
- [7. Custom Generator Hygiene and MVUX Anti-Patterns](#7-custom-generator-hygiene-and-mvux-anti-patterns)

## 1. Skia Desktop Host Setup and Explicit DI

Target `net8.0-desktop`, `net9.0-desktop`, or `net10.0-desktop` for Uno Skia
Desktop heads on Windows, macOS, and Linux (excluding post-`.NET 10` targets).
Compose services explicitly inside `Uno.Extensions.Hosting` (`IHost`) and
dispose the host cleanly when the desktop window exits.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static class UnoHostFactory
{
    internal static IHost BuildHost(Func<IApplicationBuilder> createBuilder) =>
        createBuilder()
            .Configure(host => host
                .UseConfiguration(configure: config => config
                    .EmbeddedSource<App>())
                .UseSerialization()
                .ConfigureServices((context, services) =>
                {
                    services.AddHttpClient<IOrderFeedClient, OrderFeedClient>(client =>
                    {
                        client.BaseAddress = new Uri("https://api.example.invalid/");
                    });
                    services.AddTransient<OrderListModel>();
                }))
            .Build();
}
```

Rules for clean host composition:

- Register typed HTTP clients **once** via `AddHttpClient<TInterface, TImpl>`
  with `https://` base addresses (never precede with `AddSingleton`).
- Avoid reflection assembly scanning or `public static IServiceProvider` fields.
- Keep models, clients, and helpers `internal sealed`; reserve
  `public partial class MainPage : Page` strictly for XAML activation.

## 2. MVUX Immutable `IFeed<T>`, `IState<T>`, and `Message<T>`

`Uno.Extensions.Reactive` (MVUX) replaces ad-hoc `IsLoading` / `ErrorMessage` /
`Items` boolean flags with immutable `Message<T>` snapshots carrying **Data**,
**Progress**, **Error**, and **Pagination** states together:

- **`IFeed<T>`**: Stateless, read-only asynchronous data stream.
- **`IState<T>`**: Updatable reactive state modified strictly via
  `ValueTask UpdateMessageAsync(Action<MessageBuilder<T>> updater, CancellationToken ct = default)`
  or `SetAsync`.
- **`IListFeed<T>`**: Immutable collection feed tuned for list virtualization.

```csharp
using System.Collections.Immutable;
using Uno.Extensions.Reactive;

internal sealed record OrderRow(string OrderCode, decimal Total, string Status);

internal interface IOrderFeedClient
{
    Task<ImmutableArray<OrderRow>> SearchAsync(string query, CancellationToken ct);
}

internal sealed partial record OrderListModel(IOrderFeedClient Client)
{
    public IState<string> SearchTerm => State<string>.Value(this, () => string.Empty);

    public IFeed<ImmutableArray<OrderRow>> Orders =>
        SearchTerm.SelectAsync(async (query, ct) =>
            await Client.SearchAsync(query, ct).ConfigureAwait(false));

    public ValueTask ClearSearchAsync(CancellationToken ct) =>
        SearchTerm.SetAsync(string.Empty, ct);
}
```

### Why `where T : notnull` Eliminates `null!`

MVUX constrains `Feed.Async` and `State.Value` with `where T : notnull`. Empty,
loading, and error outcomes become explicit `Message<T>` states rendered by
`FeedView`, avoiding ambiguous `null` overloading or `null!` suppressions.

## 3. C# Markup vs. Compiled XAML `x:Bind`

| Criterion | Compiled XAML (`x:Bind`) | Fluent C# Markup |
| --- | --- | --- |
| Binding errors caught | Compile time | Compile time |
| Native AOT / Trimming | `[+]` Strong | `[+]` Strongest (no XAML parser metadata) |
| Team familiarity | High for WPF / WinUI teams | High for code-first C# teams |
| `public` type requirement | `Page` / `UserControl` usually `public partial` | Views can remain `internal sealed` |

Hygiene rules:

- Remember `x:Bind` defaults to `Mode=OneTime`. Specify `Mode=OneWay` or
  `Mode=TwoWay` explicitly when observing live `IFeed<T>` / `IState<T>` updates.
- Never place untyped reflection `{Binding Path=...}` inside virtualized
  `ListView` / `ItemsRepeater` item templates.
- Keep formatting logic in pure `internal static` methods returning strings or
  value types without throwing on empty input:

```csharp
internal sealed record StatusSnapshot(string Title, int PendingCount);

internal static class OrderHeaderFormatter
{
    internal static StatusSnapshot FormatHeader(StatusSnapshot current) =>
        current with { Title = $"{current.Title} ({current.PendingCount})" };
}
```

## 4. `Uno.Extensions` Navigation and Secret-Free Configuration

Centralize all route and view mappings in one `internal static` helper using
typed `ViewMap<TView, TModel>` and `DataViewMap<TView, TModel, TData>` entries
rather than scattering magic route strings across pages.

```csharp
using Uno.Extensions.Navigation;

internal sealed record OrderSelection(string OrderCode);

internal static class AppRoutes
{
    internal static void Register(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap<OrderListPage, OrderListModel>(),
            new DataViewMap<OrderDetailPage, OrderDetailModel, OrderSelection>());

        routes.Register(
            new RouteMap("", Nested:
            [
                new RouteMap("Orders", View: views.FindByViewModel<OrderListModel>()),
                new RouteMap("OrderDetail", View: views.FindByViewModel<OrderDetailModel>())
            ]));
    }
}
```

- Pass immutable `sealed record` payloads via
  `INavigator.NavigateDataAsync(this, selection, cancellation: ct)` instead of
  mutating static globals.
- Keep embedded `appsettings.json` strictly free of client secrets, signing
  keys, or API tokens. Bind configuration sections to immutable `sealed record`
  or `required init` option types.

## 5. Native AOT, Trimming, and `JsonSerializerContext`

Native AOT strips runtime reflection metadata. Use source-generated
`JsonSerializerContext` for every serialized DTO and decode directly from
`ReadOnlySpan<byte>` to avoid intermediate string allocations:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record CachedPrefs(string Theme, bool CompactMode);

[JsonSerializable(typeof(CachedPrefs))]
internal sealed partial class PrefsJsonContext : JsonSerializerContext;

internal static class PrefsCodec
{
    internal static CachedPrefs Decode(ReadOnlySpan<byte> utf8Bytes) =>
        JsonSerializer.Deserialize(utf8Bytes, PrefsJsonContext.Default.CachedPrefs)
        ?? new CachedPrefs(Theme: "System", CompactMode: false);
}
```

AOT readiness checklist for `net10.0-desktop`:

- Verify third-party packages declare `<IsAotCompatible>true</IsAotCompatible>`
  or pass trimmer analysis cleanly.
- Run a dedicated CI publish job with `<PublishAot>true</PublishAot>` and treat
  `IL2026` / `IL3050` warnings as errors.
- Avoid `Activator.CreateInstance`, `Type.GetType(string)`, and global
  `<NoWarn>` trimming suppressions.

## 6. Reusing `CommunityToolkit.WinUI` Across Platforms

Because Uno mirrors the WinUI 3 control surface, desktop heads can share
`CommunityToolkit.WinUI.*` packages across Windows, macOS, and Linux Skia:

- `SettingsControls` (`SettingsCard`, `SettingsExpander`) for structured
  preferences pages.
- `Behaviors` and `Triggers` for declarative focus and validation interactions.
- `Collections` (`AdvancedCollectionView`) for moderate client-side sorting and
  filtering (prefer `DynamicData` `SourceCache` + immutable `IListFeed<T>` for
  high-frequency streaming updates).
- Set stable `AutomationProperties.AutomationId` on interactive controls for
  automated UI testing and guard Windows-only P/Invoke behind
  `OperatingSystem.IsWindows()` or platform-specific partial files.

## 7. Custom Generator Hygiene and MVUX Anti-Patterns

| Anti-Pattern (`[-]`) | Failure Mode | Replacement (`[+]`) |
| --- | --- | --- |
| Mutating a shared `List<T>` inside `IFeed<T>` | Breaks snapshot equality; races across threads | Emit a fresh `ImmutableArray<T>` via `UpdateMessageAsync` |
| Custom Roslyn `ISourceGenerator` v1 throwing `InvalidOperationException` | Loses incremental caching; opaque `CS8785` crashes | Implement `IIncrementalGenerator` with equatable models and `ReportDiagnostic` |
| Global `public static IServiceProvider Services { get; set; } = null!;` | Untestable hidden coupling and `null!` risk | Constructor DI inside `internal sealed` models and services |
| Reflection `{Binding Path=...}` on AOT Skia heads | Silent blank cells after trimming | Use `x:Bind` (`Mode=OneWay`) or fluent C# Markup |
| Depending on proprietary studio assets in OSS apps | License contamination | Rely strictly on Apache-2.0 / MIT packages and original templates |

Immutable snapshot update example:

```csharp
internal static ValueTask AppendOrderAsync(
    IState<ImmutableArray<OrderRow>> orders,
    OrderRow newRow,
    CancellationToken ct) =>
    orders.UpdateMessageAsync(msg =>
    {
        var current = msg.CurrentData.SomeOrDefault(ImmutableArray<OrderRow>.Empty);
        return msg.Data(current.Add(newRow));
    }, ct);
```
