# 06. Blazor Circuit Disposal, JS Interop & Security (.NET 8--10)

## Contents

- [Circuit Lifecycle & `IAsyncDisposable` Pattern](#circuit-lifecycle--iasyncdisposable-pattern)
- [Safe JS Interop & `DotNetObjectReference` Hygiene](#safe-js-interop--dotnetobjectreference-hygiene)
- [XSS (`MarkupString`), WASM Secrets & AuthZ Boundaries](#xss-markupstring-wasm-secrets--authz-boundaries)
- [Verification Checklist](#verification-checklist)

## Circuit Lifecycle & `IAsyncDisposable` Pattern

Attributed to `dotnet/blazor-samples @ ad093d7`
(`10.0/BlazorSample_BlazorWebApp/Components/Pages/CallJs6.razor` L18-L48,
`CallDotnet1.razor` L31-L47) and MS Learn disposal rules:

- Implement `@implements IAsyncDisposable` for `IJSObjectReference` modules,
 streams, or async timers. When a component implements both `IDisposable` and
 `IAsyncDisposable`, Blazor invokes **only `DisposeAsync`**.
- Always catch **`JSDisconnectedException`** during module disposal in
 Interactive Server / Auto modes -- dropped browser tabs kill the SignalR
 circuit before cleanup finishes.

```csharp
internal sealed class JsModuleHost(IJSRuntime jsRuntime, string modulePath) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    internal async ValueTask InitializeAsync(CancellationToken ct)
    {
        _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", ct, modulePath);
    }

    internal async ValueTask InvokeVoidAsync(string identifier, CancellationToken ct)
    {
        if (_module is { } module)
        {
            await module.InvokeVoidAsync(identifier, ct);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not { } module) return;
        try
        {
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // Browser disconnected or tab closed before SignalR teardown completed.
        }
    }
}
```

## Safe JS Interop & `DotNetObjectReference` Hygiene

- Dispose every `DotNetObjectReference<T>` explicitly on teardown -- JS holds
 a strong reference preventing GC of the entire Blazor component!
- Keep `[JSInvokable]` methods minimal, validate all arguments arriving from
 JavaScript (treat as untrusted client input), and enforce authorization on
 backing server services.
- Never invoke `IJSRuntime` during server-side prerendering (`OnInitialized`);
 defer JS module imports strictly to `OnAfterRenderAsync(bool firstRender)`
 when `firstRender` is `true`.

## XSS (`MarkupString`), WASM Secrets & AuthZ Boundaries

- **XSS (`MarkupString`)**: Razor HTML-encodes `@value` by default. **Never**
 cast untrusted user input or LLM output to `(MarkupString)` without strict
 HTML sanitization (prefer rendering Markdown/plain text via safe components).
- **WASM client trust**: Everything downloaded to Interactive WebAssembly runs
 on the user's machine. Zero API keys, connection strings, or client-only
 authorization checks -- always enforce authZ on server HTTP/gRPC endpoints.
- **Circuit memory & DoS**: Never store unbounded caches or full file uploads
 in scoped SignalR circuit state; stream uploads directly with hard byte caps.

## Verification Checklist

- `[ ]` Every `IJSObjectReference` and `DotNetObjectReference<T>` is disposed in `DisposeAsync` catching `JSDisconnectedException`.
- `[ ]` JS imports run strictly inside `OnAfterRenderAsync(firstRender)` (never prerender).
- `[ ]` Zero untrusted `(MarkupString)` casts (especially on LLM output or user text).
- `[ ]` Zero secrets or sole authZ checks inside Blazor WASM `.Client` assemblies.
- `[ ]` `[JSInvokable]` handlers validate inputs as untrusted external requests.
