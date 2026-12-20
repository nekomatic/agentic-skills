# 02. Static SSR & `[StreamRendering]` Default Pattern

## Contents

- [1. Why Static SSR Should Be Your Default](#1-why-static-ssr-should-be-your-default)
- [2. Progressive Loading with `[StreamRendering]`](#2-progressive-loading-with-streamrendering)
- [3. Authorization & Pre-Stream Hygiene](#3-authorization--pre-stream-hygiene)
- [4. Checklist](#4-checklist)

Upstream provenance: Section 3.3 (`dotnet/blazor-samples`, MIT code / CC-BY-4.0 docs).

## 1. Why Static SSR Should Be Your Default

Static Server-Side Rendering (SSR) executes per HTTP request with:
- Zero WebSocket / SignalR circuit memory on the server.
- Zero `.NET WASM` bundle download on the client.
- Fastest Time-to-First-Byte and full SEO indexability.

Reserve Interactive Server/WASM/Auto strictly for leaf components that need live client interactivity (charts, drag-drop, multi-step reactive grids).

## 2. Progressive Loading with `[StreamRendering]`

When an SSR page awaits slow backend data, annotate it with `@attribute [StreamRendering]` so the browser renders the layout shell immediately and receives the completed HTML chunk once `OnInitializedAsync` finishes.

```csharp
internal sealed record SummaryRow(string Name, int Count);

internal sealed class SummaryPageModel(ISummaryReader reader)
{
    internal IReadOnlyList<SummaryRow> Rows { get; private set; } = [];
    internal bool IsLoaded { get; private set; }

    internal async Task LoadAsync(CancellationToken ct)
    {
        Rows = await reader.GetSummaryAsync(ct);
        IsLoaded = true;
    }
}
```

*(In the `.razor` file, pass the request cancellation token where supported and render a lightweight placeholder while `!_model.IsLoaded`.)*

## 3. Authorization & Pre-Stream Hygiene

- Enforce `@attribute [Authorize]` on protected pages **before** yielding any layout/streamed markup.
- Never stream sensitive data, raw exception messages, or internal host details in error placeholders.
- Keep `Static SSR` pages stateless; never store per-user data inside `static` fields.

## 4. Checklist

- `[+]` Default new pages to Static SSR + `[StreamRendering]` before adding interactive circuits.
- `[+]` Protect sensitive routes with `@attribute [Authorize]` and explicit policies.
- `[+]` Render bounded, immutable `IReadOnlyList<T>` snapshots loaded asynchronously.
