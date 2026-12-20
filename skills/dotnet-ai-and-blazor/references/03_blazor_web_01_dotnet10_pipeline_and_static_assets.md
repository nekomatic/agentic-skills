# 01. `.NET 10` Blazor Web App Pipeline & `MapStaticAssets`

## Contents

- [1. Canonical `Program.cs` Middleware Order](#1-canonical-programcs-middleware-order)
- [2. Why `createScopeForErrors: true` Matters](#2-why-createscopeforerrors-true-matters)
- [3. `MapStaticAssets` vs Legacy `UseStaticFiles`](#3-mapstaticassets-vs-legacy-usestaticfiles)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/blazor-samples` (`main @ ad093d7`, MIT code) `10.0/BlazorSample_BlazorWebApp/Program.cs` (L9--L42);.

## 1. Canonical `Program.cs` Middleware Order

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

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
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(App).Assembly);

app.Run();
```

## 2. Why `createScopeForErrors: true` Matters

Without `createScopeForErrors: true`, an exception thrown inside an interactive component or request can reuse a **poisoned DI scope** (corrupted `DbContext`, disposed service state) when rendering `/Error`. Creating a fresh scope isolates error rendering cleanly.

## 3. `MapStaticAssets` vs Legacy `UseStaticFiles`

On `.NET 9 / 10`, **`MapStaticAssets`** replaces `UseStaticFiles` for build-time assets:
- Pre-compresses `.js`/`.css`/`.wasm` with Brotli/GZip during publish.
- Serves content-hashed ETags with immutable cache headers automatically (zero runtime compression CPU).

## 4. Checklist

- `[+]` Place `UseExceptionHandler("/Error", createScopeForErrors: true)` and `UseHsts` first outside Development.
- `[+]` Keep `UseAntiforgery` immediately before `MapRazorComponents<App>`.
- `[+]` Use `MapStaticAssets` for fingerprinted, pre-compressed static and WASM assets.
- `[-]` Never omit `UseAntiforgery` on apps serving `<EditForm>` SSR endpoints.
