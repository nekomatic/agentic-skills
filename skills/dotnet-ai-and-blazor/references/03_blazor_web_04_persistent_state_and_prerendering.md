# 04. `.NET 10` `[PersistentState]` & `.NET 8/9` `PersistentComponentState`

## Contents

- [1. Preventing Double-Fetch Across Prerendering](#1-preventing-double-fetch-across-prerendering)
- [2. `.NET 10` Declarative `[PersistentState]`](#2-net-10-declarative-persistentstate)
- [3. `.NET 8/9` `PersistentComponentState` Fallback](#3-net-89-persistentcomponentstate-fallback)
- [4. Security Rule: HTML-Visible Non-Secret State Only](#4-security-rule-html-visible-non-secret-state-only)

Upstream provenance: `dotnet/blazor-samples` (`main @ ad093d7`, MIT code) `10.0/BlazorSample_BlazorWebApp/Components/Pages/PrerenderedCounter2.razor` (L13--L29);.

## 1. Preventing Double-Fetch Across Prerendering

Interactive Server, WASM, and Auto components execute `OnInitializedAsync` **twice** by default: once during server prerendering and again when the interactive runtime boots. Persisting fetched state eliminates duplicate DB/API calls and UI flicker.

## 2. `.NET 10` Declarative `[PersistentState]`

In `.NET 10`, decorate a property with `[PersistentState]` to automatically serialize across prerender -> interactive startup and circuit reconnects (zero manual registration boilerplate!):

```csharp
using Microsoft.AspNetCore.Components;

internal sealed record DashboardMetrics(int OpenTickets, int ActiveUsers);

// Component code-behind (partial class; property mutability required by [PersistentState] framework contract)
public sealed partial class DashboardSummaryBase : ComponentBase
{
    [PersistentState]
    public DashboardMetrics? Metrics { get; set; }

    protected async Task EnsureLoadedAsync(Func<CancellationToken, Task<DashboardMetrics>> loadAsync, CancellationToken ct)
    {
        if (Metrics is null)
            Metrics = await loadAsync(ct);
    }
}
```

> Configure `AllowUpdates = true` or `RestoreBehavior` explicitly only when a reconnect should overwrite stale client state with fresh server state.

## 3. `.NET 8/9` `PersistentComponentState` Fallback

On `.NET 8` and `.NET 9`, inject `PersistentComponentState`, register a callback with `RegisterOnPersisting(...)`, read back via `TryTakeFromJson<T>(key, out var value)`, and dispose the `PersistingComponentStateSubscription` inside `Dispose`.

## 4. Security Rule: HTML-Visible Non-Secret State Only

Persisted state is **embedded directly into the rendered HTML document** (Base64/JSON comment payload):
- `[-]` **Never** persist access tokens, API keys, internal database IDs you do not authorize, or sensitive PII.
- `[+]` Persist only minimal, non-secret, UI-safe display DTOs already authorized for the current user.
- `[+]` Re-authorize every mutating action on the server regardless of persisted client state.
