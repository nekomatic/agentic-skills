# 04. Blazor Web App Render Modes & `.NET 10` Pipeline (.NET 8--10)

## Contents

- [Render Mode Decision Matrix](#render-mode-decision-matrix)
- [Canonical `.NET 10` Blazor Web App Pipeline](#canonical-net-10-blazor-web-app-pipeline)
- [DI & Service Parity Across Server and `.Client` Hosts](#di--service-parity-across-server-and-client-hosts)
- [Verification Checklist](#verification-checklist)

## Render Mode Decision Matrix

| Render Mode | Execution Location | Initial Load / SEO | State Persistence | Primary Caveat |
| --- | --- | --- | --- | --- |
| **Static SSR** *(default)* | Server (per request) | `[+]` Fastest / zero WS | Request-scoped | `<EditForm>` requires `FormName` + `UseAntiforgery` |
| **Streaming Rendering** | Server (chunked HTTP) | `[+]` Fast shell + fill | Request-scoped | Never stream secrets into pre-auth markup |
| **Interactive Server** | Server (SignalR circuit) | `[+]` Fast prerender -> WS | `[PersistentState]` survives reconnect | Circuit RAM per user; catch `JSDisconnectedException` |
| **Interactive WebAssembly** | Browser (.NET WASM) | `[ ]` Larger initial download | `[PersistentState]` bridges prerender -> WASM | Zero secrets in bundle; HTML state is client-visible |
| **Interactive Auto** | Server circuit -> WASM later | `[+]` Fast first + offline-ish later | `[PersistentState]` bridges 3 phases | Every service injected must exist on **both** Server and `.Client` |

## Canonical `.NET 10` Blazor Web App Pipeline

Attributed to `dotnet/blazor-samples @ ad093d7` (`CC-BY-4.0` / MIT code;
`10.0/BlazorSample_BlazorWebApp/Program.cs` L9-L42):

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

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
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
```

## DI & Service Parity Across Server and `.Client` Hosts

- Prefer **Static SSR** by default; add interactivity strictly to the leaf
 components that genuinely need rich client state.
- For **Interactive Auto** / **WebAssembly**, keep domain contracts in a
 shared assembly (`internal sealed` implementations per host where not
 exported; public Razor component classes).
- Register server-side direct-DB implementations on the Server host and typed
 HTTPS API client implementations on `.Client` (avoid leaking EF Core or
 secrets into WASM!).
- Remember `UseAntiforgery` must sit between routing/auth and
 `MapRazorComponents<App>`.

## Verification Checklist

- `[ ]` Static SSR used as the default; interactive modes scoped narrowly.
- `[ ]` `.NET 10` pipeline includes `createScopeForErrors: true`, `UseAntiforgery`, and `MapStaticAssets`.
- `[ ]` Interactive Auto / WASM `.Client` hosts contain zero DB drivers, server keys, or internal secrets.
- `[ ]` Every DI service injected by Auto components has matching Server and `.Client` registrations.
