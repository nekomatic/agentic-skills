# WinUI 3 Compiled Bindings, DispatcherQueue, Navigation & WinUIEx

Core runtime patterns for WinUI 3 / Windows App SDK applications on
`net8.0-windows10.0.19041.0` through `net10.0-windows10.0.22621.0`: `{x:Bind}`,
`x:Load`, `x:Phase`, batched `DispatcherQueue.TryEnqueue`, cache-friendly
`IIncrementalGenerator` navigation maps, `WinUIEx` windowing, AOT-safe Win32
subclassing, and `WinUIEx1003` compile-time checks.

## Contents

- [1. `{x:Bind}`, `x:Load` & `x:Phase`](#1-xbind-xload--xphase)
- [2. Batched `DispatcherQueue.TryEnqueue`](#2-batched-dispatcherqueuetryenqueue)
- [3. `NavigationView` & Cache-Friendly `IIncrementalGenerator`](#3-navigationview--cache-friendly-iincrementalgenerator)
- [4. `WinUIEx`, `UnmanagedCallersOnly` Win32 Subclassing & `Interlocked`](#4-winuiex-unmanagedcallersonly-win32-subclassing--interlocked)
- [5. Compile-Time Navigation Guard (`WinUIEx1003`)](#5-compile-time-navigation-guard-winuiex1003)
- [6. Runtime & Subclassing Checklist](#6-runtime--subclassing-checklist)

## 1. `{x:Bind}`, `x:Load` & `x:Phase`

`{x:Bind}` compiles bindings directly to C# code with zero reflection and full
Native AOT compatibility. Remember two critical differences from `{Binding}`:

- `{x:Bind}` defaults to **`OneTime`** (set `x:DefaultBindMode="OneWay"` or
  specify `Mode=OneWay`/`TwoWay` explicitly when reactivity is needed).
- Place `x:DataType` on `DataTemplate`, never on `Page`.

```xml
<Page x:Class="OrdersWinUi.OrdersPage"
      xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
      xmlns:vm="using:OrdersWinUi.ViewModels"
      x:DefaultBindMode="OneWay">
  <Grid RowDefinitions="Auto,*">
    <!-- Deferred realization until filter panel opens -->
    <StackPanel x:Name="FilterPanel"
                x:Load="{x:Bind ViewModel.IsFilterOpen}"
                Padding="12">
      <TextBlock Text="Active Filters" Style="{StaticResource SubtitleTextBlockStyle}" />
    </StackPanel>

    <!-- Virtualized ListView with phased item rendering -->
    <ListView Grid.Row="1" ItemsSource="{x:Bind ViewModel.Orders}">
      <ListView.ItemTemplate>
        <DataTemplate x:DataType="vm:OrderRow">
          <StackPanel Padding="8">
            <TextBlock Text="{x:Bind OrderId, Mode=OneTime}" />
            <TextBlock Text="{x:Bind Status}" x:Phase="1" />
          </StackPanel>
        </DataTemplate>
      </ListView.ItemTemplate>
    </ListView>
  </Grid>
</Page>
```

- Reserve `{Binding}` strictly for `Style` setters or justified runtime
  targets.
- Use `x:Load` on secondary tabs, inspectors, and dialogs to reduce initial
  window startup cost.
- Use `x:Phase` inside `ListView` / `GridView` templates so primary text
  renders immediately while secondary metadata or thumbnails fill in smoothly
  during scrolling.

## 2. Batched `DispatcherQueue.TryEnqueue`

Always check the `bool` return from `DispatcherQueue.TryEnqueue` -- it returns
`false` once the window begins shutting down. Batch collection updates into a
single enqueued callback rather than flooding the queue once per item.

```csharp
using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;

internal sealed record OrderRow(string OrderId, string Status);

internal sealed class OrdersViewModel
{
    public ObservableCollection<OrderRow> Orders { get; } = [];
    public bool IsFilterOpen { get; private set; }

    internal async Task ReloadAsync(
        DispatcherQueue queue,
        Func<CancellationToken, Task<IReadOnlyList<OrderRow>>> loadOrders,
        CancellationToken ct)
    {
        var snapshot = await Task.Run(() => loadOrders(ct), ct).ConfigureAwait(false);
        if (ct.IsCancellationRequested)
            return;

        bool enqueued = queue.TryEnqueue(DispatcherQueuePriority.Normal, () =>
        {
            if (ct.IsCancellationRequested)
                return;

            Orders.Clear();
            foreach (var row in snapshot)
                Orders.Add(row);
        });

        if (!enqueued)
        {
            // Window queue is closing; safely drop late UI update.
        }
    }
}
```

- Never call UWP `CoreDispatcher` or `Window.Current` (`WUI0xxx` error).
- Keep `ObservableCollection<T>` long-lived rather than replacing the property
  reference wholesale.

## 3. `NavigationView` & Cache-Friendly `IIncrementalGenerator`

Reflection-based page discovery breaks under WinUI 3 Native AOT. Generate an
`internal static FrozenDictionary<string, Type>` route map from
`AdditionalTextsProvider` using `IIncrementalGenerator`.

**Critical incremental-caching rule**: Do **not** combine raw
`CompilationProvider` into an `AdditionalTextsProvider` generator unless you
genuinely inspect compiler symbols; combining `CompilationProvider` forces
regeneration on every unrelated `.cs` edit. Also validate JSON strictly with
`TryGetProperty` (never `root!.Groups`).

```csharp
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;

internal sealed record NavEntryModel(string Key, string PageTypeName);

[Generator(LanguageNames.CSharp)]
public sealed class NavigationMapGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var entries = context.AdditionalTextsProvider
            .Where(static f => f.Path.EndsWith("navigation.json", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => ParseEntries(file.GetText(ct)?.ToString() ?? string.Empty))
            .Collect();

        context.RegisterSourceOutput(entries, static (spc, allBatches) =>
        {
            var flat = allBatches.SelectMany(static b => b).ToImmutableArray();
            if (flat.IsEmpty)
                return;

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Frozen;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("internal static class GeneratedNavMap");
            sb.AppendLine("{");
            sb.AppendLine("    internal static readonly FrozenDictionary<string, Type> Routes =");
            sb.AppendLine("        new Dictionary<string, Type>(StringComparer.Ordinal)");
            sb.AppendLine("        {");
            foreach (var item in flat)
                sb.AppendLine($"            [\"{item.Key}\"] = typeof({item.PageTypeName}),");
            sb.AppendLine("        }.ToFrozenDictionary(StringComparer.Ordinal);");
            sb.AppendLine("}");

            spc.AddSource("GeneratedNavMap.g.cs", sb.ToString());
        });
    }

    private static ImmutableArray<NavEntryModel> ParseEntries(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("groups", out var groups) ||
            groups.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var builder = ImmutableArray.CreateBuilder<NavEntryModel>();
        foreach (var group in groups.EnumerateArray())
        {
            if (group.TryGetProperty("key", out var k) &&
                group.TryGetProperty("pageType", out var p) &&
                k.GetString() is { Length: > 0 } key &&
                p.GetString() is { Length: > 0 } pageType)
            {
                builder.Add(new NavEntryModel(key, pageType));
            }
        }

        return builder.ToImmutable();
    }
}
```

## 4. `WinUIEx`, `UnmanagedCallersOnly` Win32 Subclassing & `Interlocked`

`WinUIEx` fills WinUI 3 desktop windowing gaps (minimum/maximum size,
persistence, backdrops, and Win32 message monitoring). When subclassing an
`HWND` under Native AOT:

1. Decorate the callback with
   `[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]` -- no
   managed delegate marshaling allocations.
2. Allocate `GCHandleType.Weak` so the native subclass table never pins a
   closed `Window` against GC.
3. Increment shared subclass IDs atomically with `Interlocked.Increment` (never
   non-atomic `counter++`).
4. Remove the subclass and free the `GCHandle` inside `Dispose()` on window
   close.
5. Track `HWND` per `Window` instance via `WindowNative.GetWindowHandle(window)`,
   never in a global `static IntPtr Hwnd`.

```csharp
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

internal sealed class SafeSubclassIdProvider
{
    private static int s_nextId;

    internal static nuint NextId() => (nuint)Interlocked.Increment(ref s_nextId);
}

internal sealed class WeakCallbackHandle(object target) : IDisposable
{
    private GCHandle _handle = GCHandle.Alloc(target, GCHandleType.Weak);

    internal nint ToPointer() => GCHandle.ToIntPtr(_handle);

    public void Dispose()
    {
        if (_handle.IsAllocated)
            _handle.Free();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    internal static nint SubclassProc(
        nint hwnd,
        uint msg,
        nuint wParam,
        nint lParam,
        nuint uIdSubclass,
        nuint dwRefData)
    {
        if (dwRefData != 0)
        {
            var handle = GCHandle.FromIntPtr((nint)dwRefData);
            if (handle.Target is not null)
            {
                // Forward message without allocating managed delegates in native callback.
            }
        }

        return 0;
    }
}
```

## 5. Compile-Time Navigation Guard (`WinUIEx1003`)

`WinUIEx.Analyzers` runs a concurrent `IOperation` analyzer that verifies every
`Frame.Navigate(typeof(...))` target inherits from
`Microsoft.UI.Xaml.Controls.Page` at compile time (`WinUIEx1003`). Enable it in
CI with warnings treated as errors so invalid navigation targets fail the build
instead of throwing at runtime.

## 6. Runtime & Subclassing Checklist

- [ ] `{x:Bind}` used for all known source types with explicit `Mode=OneWay`/`TwoWay` where reactivity is required.
- [ ] Secondary panels use `x:Load`; virtualized item templates use `x:Phase`.
- [ ] `DispatcherQueue.TryEnqueue` updates are batched and check the returned `bool`.
- [ ] Incremental route generators read `AdditionalTextsProvider` only (zero `CompilationProvider` combine, zero `root!.Groups`).
- [ ] Win32 subclass callbacks use `[UnmanagedCallersOnly]`, `GCHandleType.Weak`, `Interlocked.Increment`, and remove subclasses on close.
- [ ] `WinUIEx.Analyzers` (`WinUIEx1003`) is active in CI.
