# .NET AI, MCP C# SDK & Blazor Web App Style Rules (.NET 8--10)

Companion reference for `dotnet-ai-and-blazor-style`. All snippets are minimal,
original `.NET 8 / 9 / 10` illustrations with zero unflagged null-forgiving
suppressions.

## Contents

- [1. `Microsoft.Extensions.AI` & `VectorData` Rules](#1-microsoftextensionsai--vectordata-rules)
- [2. Official MCP C# SDK (`stdio` & Streamable HTTP)](#2-official-mcp-c-sdk-stdio--streamable-http)
- [3. Blazor Web App Pipeline, Render Modes & Persistence](#3-blazor-web-app-pipeline-render-modes--persistence)
- [4. Blazor `<EditForm>`, Refresh Safety & JS Interop](#4-blazor-editform-refresh-safety--js-interop)
- [5. Review Checklist](#5-review-checklist)

---

## 1. `Microsoft.Extensions.AI` & `VectorData` Rules

- Order decorators strictly: `UseOpenTelemetry` outermost (records end-to-end
 latency including cache hits and tool rounds), `UseDistributedCache` middle
 (tenant-scoped keys when distributed), and `UseFunctionInvocation` innermost.
- Always set `EnableSensitiveData = false` in production and register a fixed
 constant `ActivitySource` name. Never subscribe with `AddSource("*")` or
 `AddMeter("*")`.
- Pass `embedding.Vector` (`ReadOnlyMemory<float>`) or `.Vector.Span` directly
 to vector stores and `TensorPrimitives.CosineSimilarity` instead of calling
 `.Vector.ToArray`.
- Wrap `VectorStoreCollection<TKey, TRecord>.GetAsync` misses into an explicit
 result/option type at repository boundaries.

```csharp
internal static class AiRegistration
{
    internal const string ActivitySourceName = "MyApp.AI";

    internal static IServiceCollection AddHardenedChat(
        this IServiceCollection services,
        IChatClient innerClient)
    {
        services.AddChatClient(innerClient)
            .UseOpenTelemetry(sourceName: ActivitySourceName, configure: static options =>
            {
                options.EnableSensitiveData = false;
            })
            .UseDistributedCache()
            .UseFunctionInvocation();

        return services;
    }
}
```

---

## 2. Official MCP C# SDK (`stdio` & Streamable HTTP)

> **License Note**: `modelcontextprotocol/csharp-sdk` carries an active
> **MIT -> Apache-2.0** code/spec transition notice (`CC-BY-4.0` docs). Verify
> the exact pinned release license before shipping commercial products.

- On **`stdio`** servers, configure `LogToStandardErrorThreshold = LogLevel.Trace`
 so zero log lines corrupt the `stdout` JSON-RPC stream.
- On **Streamable HTTP**, default to `HttpServerSessionMode.Stateless` for
 affinity-free horizontal scaling. Enable `Stateful` only when server->client
 sampling/elicitation requires `Mcp-Session-Id` (with sticky routing, TTL, and
 `WithExposedHeaders("Mcp-Session-Id")`).
- Bind `AddMcp` RFC 8707 protected-resource metadata to HTTPS `JwtBearer`
 audiences (never plaintext `http://`), apply `.RequireAuthorization`, and
 configure an explicit CORS origin/header allowlist.
- Always inject `HttpClient` via `IHttpClientFactory` (`AddHttpClient`) rather
 than creating a singleton `new HttpClient`.

```csharp
internal static class McpLoggingConfig
{
    internal static void RouteLogsToStderr(ILoggingBuilder logging)
    {
        logging.AddConsole(static options =>
        {
            options.LogToStandardErrorThreshold = LogLevel.Trace;
        });
    }
}
```

---

## 3. Blazor Web App Pipeline, Render Modes & Persistence

- Keep the canonical `.NET 10` pipeline order: `UseExceptionHandler("/Error", createScopeForErrors: true)`,
 `UseHsts`, `UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true)`,
 `UseHttpsRedirection`, `UseAntiforgery`, `MapStaticAssets`, and
 `MapRazorComponents<App>`.
- Default pages to **Static SSR** or `[StreamRendering]`. Escalate to
 Interactive Server (bounded internal circuits), WebAssembly (client offload,
 zero secrets), or Auto (dual-host DI parity) per component only.
- Use `.NET 10` `[PersistentState]` (or `.NET 8/9` `PersistentComponentState`
 with `IDisposable` cleanup) strictly for minimal, non-secret immutable
 `sealed record` view snapshots -- persisted state ships in the HTML response.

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

---

## 4. Blazor `<EditForm>`, Refresh Safety & JS Interop

- Initialize `<EditForm>` bind models non-null (`private FormModel Model { get; set; } = new;`),
 avoiding null-forgiving `Model!.Id` shortcuts found in minimal samples
 (`Starship1.razor`). Declare explicit `FormName`, use `OnValidSubmit` +
 `<DataAnnotationsValidator />`, map to an immutable `sealed record` command,
 and re-validate + authorize on the server.
- Assign async reload results explicitly instead of discarding `await GetMovies`
 (`CallMovieWebApiAuto.razor`), guard lookups with `FirstOrDefault` instead of
 unguarded `.Single(...)`, and copy selected rows into an isolated mutable
 edit draft so Cancel never mutates rendered rows.
- Import ES modules inside `OnAfterRenderAsync(firstRender)`, dispose both
 `IJSObjectReference` and `DotNetObjectReference<T>` in `IAsyncDisposable`, and
 catch only `JSDisconnectedException`. Never cast untrusted text to
 `MarkupString`.

```razor
@implements IAsyncDisposable
@inject IJSRuntime JS

@code {
    private IJSObjectReference? module;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            module = await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Helper.razor.js");
        }
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        if (module is null)
        {
            return;
        }

        try
        {
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // Browser circuit is already gone.
        }
        finally
        {
            module = null;
        }
    }
}
```

---

## 5. Review Checklist

- `[ ]` `ChatClientBuilder` order: `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation`.
- `[ ]` `EnableSensitiveData = false`; fixed `ActivitySource` name; no `AddSource("*")` / `AddMeter("*")`.
- `[ ]` `ReadOnlyMemory<float>` / `.Vector.Span` passed directly (no hot-path `.ToArray`).
- `[ ]` MCP `stdio` routes logs to `stderr`; MCP HTTP uses `Stateless`, HTTPS `JwtBearer`, RFC 8707 `AddMcp`, narrow CORS, `IHttpClientFactory`.
- `[ ]` `modelcontextprotocol/csharp-sdk` pinned license checked (`MIT -> Apache-2.0` transition).
- `[ ]` Blazor `.NET 10` pipeline order intact; Static SSR / `[StreamRendering]` default.
- `[ ]` `[PersistentState]` / WASM `.Client` contains zero secrets, tokens, or PII.
- `[ ]` `<EditForm>` has `FormName`, non-null model (no `Model!.`), `OnValidSubmit`, server validation, immutable command.
- `[ ]` Loader return values assigned (no discarded `Task<T>`); `FirstOrDefault` + copy-on-edit draft.
- `[ ]` `IAsyncDisposable` catches only `JSDisconnectedException`; zero unsanitized `MarkupString`; validated `[JSInvokable]` inputs.
- `[ ]` `internal sealed` helpers vs. `public` Razor component classes.
