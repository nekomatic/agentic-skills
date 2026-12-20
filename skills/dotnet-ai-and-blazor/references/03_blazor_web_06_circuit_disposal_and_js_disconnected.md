# 06. Circuit Disposal: `IAsyncDisposable` & `JSDisconnectedException`

## Contents

- [1. Why `IAsyncDisposable` & `JSDisconnectedException` Are Mandatory](#1-why-iasyncdisposable--jsdisconnectedexception-are-mandatory)
- [2. Safe `IJSObjectReference` Module Wrapper](#2-safe-ijsobjectreference-module-wrapper)
- [3. `DotNetObjectReference<T>` Deterministic Cleanup](#3-dotnetobjectreferencet-deterministic-cleanup)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/blazor-samples` (`main @ ad093d7`, MIT code) `10.0/BlazorSample_BlazorWebApp/Components/Pages/CallJs6.razor` (L18--L48), `CallDotnet1.razor` (L31--L47);.

## 1. Why `IAsyncDisposable` & `JSDisconnectedException` Are Mandatory

When a user closes a browser tab or loses Wi-Fi, an Interactive Server SignalR circuit tears down asynchronously. Calling `module.DisposeAsync` during component disposal then throws **`JSDisconnectedException`** (and `TaskCanceledException` if shutdown raced). Failing to catch those floods error logs and masks real faults.

Note: Blazor prefers **`IAsyncDisposable.DisposeAsync`** over `IDisposable.Dispose` when a component implements both.

## 2. Safe `IJSObjectReference` Module Wrapper

```csharp
using Microsoft.JSInterop;

internal sealed class JsChartModule(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    internal async ValueTask EnsureLoadedAsync(CancellationToken ct) =>
        _module ??= await js.InvokeAsync<IJSObjectReference>(
            "import", ct, "./js/chart.js");

    internal async ValueTask RenderPointsAsync(ReadOnlyMemory<double> values, CancellationToken ct)
    {
        if (_module is not { } module)
            return;

        await module.InvokeVoidAsync("renderPoints", ct, values);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not { } module)
            return;

        _module = null;
        try
        {
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // Browser circuit already dropped; JS heap is gone.
        }
    }
}
```

## 3. `DotNetObjectReference<T>` Deterministic Cleanup

Whenever passing `DotNetObjectReference.Create(this)` to JavaScript callbacks, store it in a field (`private DotNetObjectReference<Self>? _dotNetRef;`) and call `_dotNetRef?.Dispose` inside `Dispose` / `DisposeAsync` -- otherwise JS retains a GC root pinning the entire server component!

## 4. Checklist

- `[+]` Implement `IAsyncDisposable` on every component/service importing `IJSObjectReference` ES modules.
- `[+]` Catch `JSDisconnectedException` inside `DisposeAsync` (only during disposal -- do not swallow real JS errors during normal calls).
- `[+]` Dispose every `DotNetObjectReference<T>` deterministically on component teardown.
- `[-]` Never leave unguarded `.Result`/`.Wait` calls on `IJSRuntime` invocations.
