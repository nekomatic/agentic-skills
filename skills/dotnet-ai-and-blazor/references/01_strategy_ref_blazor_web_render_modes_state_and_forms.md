# Blazor Web App: Render Modes, State Persistence, Forms & JS Interop (.NET 8-10)

Reference distilled from. *Hygiene exception note*: Blazor `[Parameter]`, `[SupplyParameterFromForm]`, and `<EditForm>` bind models require mutable properties, and routed Razor components are generated `public` partial classes; keep domain DTOs/commands as immutable `sealed record`s and non-component services/validators `internal sealed`.

## Render Mode Selection Matrix (`.NET 8-10`)

| Render Mode | Execution Host | Initial Load & SEO | State Persistence Boundary | Secret & Asset Boundary | Default Fit |
| --- | --- | --- | --- | --- | --- |
| **Static SSR** | Server (HTTP) | `[+]` Fastest / zero circuit | HTTP request / form POST | Secrets stay on server | **Default** for content & form POST pages |
| **Streaming Rendering** | Server (chunked) | `[+]` Progressive shell | HTTP request | Never stream secrets pre-auth | Slow reads without interactivity |
| **Interactive Server** | SignalR circuit | `[+]` Fast prerender | `[PersistentState]` / `PersistentComponentState` | Secrets stay on server; RAM/circuit | Bounded-concurrency LOB apps |
| **Interactive WASM** | Browser (.NET) | `[ ]` Larger download | Persisted state bridges prerender -> WASM | Zero secrets (HTML/WASM visible) | Client compute / offline SPAs |
| **Interactive Auto** | Circuit -> WASM | `[+]` Fast + offload | Bridges 3 phases | Dual-host DI parity; zero `.Client` secrets | Repeat-visit public apps |

## Best Practices (`[+]`)

- **Best Practice -- Canonical `.NET 10` Pipeline Order**: `UseExceptionHandler("/Error", createScopeForErrors: true)` -> `UseHsts` -> `UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true)` -> `UseHttpsRedirection` -> `UseAntiforgery` -> `MapStaticAssets` -> `MapRazorComponents<App>`.
- **Best Practice -- Default to Static SSR / `[StreamRendering]`**: Escalate to interactive render modes per component instead of enabling global SignalR circuits on `App.razor`.
- **Best Practice -- Minimal Non-Secret Persisted State**: Use `.NET 10` `[PersistentState]` (or `.NET 8/9` `PersistentComponentState` disposing `PersistingComponentStateSubscription`) with small immutable `sealed record` view snapshots -- never secrets, tokens, or PII.
- **Best Practice -- Protected `<EditForm>`**: Require `FormName`, `UseAntiforgery`, `<DataAnnotationsValidator />`, `OnValidSubmit`, non-null private form bind model (`= new;`), and mapping into an immutable `sealed record` domain command re-validated on the server.
- **Best Practice -- `IAsyncDisposable` Catching `JSDisconnectedException`**: Import JS modules in `OnAfterRenderAsync(firstRender)`, dispose `DotNetObjectReference<T>` and `IJSObjectReference` in `DisposeAsync`, and catch **only** `JSDisconnectedException`.
- **Best Practice -- JS Interop & Output Trust Boundaries**: Validate/bound `[JSInvokable]` inputs like external HTTP payloads; rely on Razor HTML encoding and CSP without `unsafe-eval`.

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| Interactive Server (Trade-Off) | Internal LOB apps with bounded concurrency & server-only secrets | Spiky anonymous public traffic or offline use |
| Interactive WASM (Trade-Off) | Client compute/offline SPAs backed by BFF API | Storing API keys, signing secrets, or authoritative authZ in `.Client` |
| Interactive Auto (Trade-Off) | Repeat-visit public apps maintaining parity-tested DI on both hosts | Teams unwilling to maintain/test two runtime paths |

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- `Model!.Id`, Nullable Form Model & `OnSubmit`**: Suppresses null analysis and skips `<DataAnnotationsValidator />`.
- **Anti-Pattern -- Discarded Refresh Calls, Unguarded `.Single(...)` & In-Place Row Mutation**: Always assign `await RefreshAsync`, guard missing items with `FirstOrDefault`, and edit an isolated draft copy so Cancel never mutates displayed rows.
- **Anti-Pattern -- Secrets/Tokens/PII in `[PersistentState]` or WASM**: HTML-embedded state and `.Client` `.dll`s are fully readable by browsers and proxies.
- **Anti-Pattern -- Unsanitized `(MarkupString)userHtml` & Undisposed JS Handles**: Enables XSS (OWASP A03) and leaks circuit memory; never catch bare `Exception` during `DisposeAsync`.

## Minimal Hardened `.NET 10` Pipeline & Edit Draft

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
```
