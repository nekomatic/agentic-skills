# AI, MCP & Blazor Web Audit Rubric (`.NET 8--10`)

Detailed Pass 1 scan criteria, Pass 2 false-positive filters, and minimal diffs for `dotnet-ai-and-blazor-review`.

## Contents

- [1. Microsoft.Extensions.AI, VectorData & OTel](#1-microsoftextensionsai-vectordata--otel)
- [2. MCP C# SDK Transports & Auth](#2-mcp-c-sdk-transports--auth)
- [3. Blazor Web App State, Forms & JS Interop](#3-blazor-web-app-state-forms--js-interop)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Microsoft.Extensions.AI, VectorData & OTel

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `EnableSensitiveData\s*=\s*true`, `Guid\.NewGuid\(\)` near `ActivitySource`/`sourceName` | Verify not strictly gated inside local-only test harness | `EnableSensitiveData = false` + fixed constant `ActivitySourceName` |
| Anti-Pattern | `CONCERNS` | `AddSource\("\*"\)`, `AddMeter\("\*"\)`, manual `Sdk.CreateTracerProviderBuilder` without DI/dispose | Confirm collector filtering is not used as a weak excuse | Explicit named source/meter allowlists + DI-managed `OpenTelemetry` |
| Anti-Pattern | `CONCERNS` | `\.UseFunctionInvocation\(` before `\.UseOpenTelemetry\(` or `\.UseDistributedCache\(`, unused `List<ChatMessage>`, missing tool iteration cap | Check decorator call chain order top-to-bottom | `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation` + validated tool args |
| Anti-Pattern | `CONCERNS` | `\.Vector\.ToArray\(\)`, `UseAntiforgery` after `MapRazorComponents`, missing `createScopeForErrors`, mutable non-form DTOs, `public` helper services | Exempt legacy array-only embedding SDKs & Razor component classes | `ReadOnlyMemory<float>`/`Span`, canonical `.NET 10` pipeline, `internal sealed` services |

### Minimal Bad -> Good Diff

```diff
- var source = Guid.NewGuid().ToString();
- builder.Services.AddChatClient(inner)
-     .UseFunctionInvocation()
-     .UseOpenTelemetry(sourceName: source, configure: o => o.EnableSensitiveData = true);
+ const string ActivitySourceName = "Contoso.AI";
+ builder.Services.AddChatClient(inner)
+     .UseOpenTelemetry(sourceName: ActivitySourceName, configure: static o => o.EnableSensitiveData = false)
+     .UseDistributedCache()
+     .UseFunctionInvocation();
```

## 2. MCP C# SDK Transports & Auth

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `WithStdioServerTransport` without `LogToStandardErrorThreshold = LogLevel.Trace`; `Console\.Write` / logging user email/name PII | Exempt `stderr` writes using redacted opaque IDs or `TraceId` | Route all console logs to `stderr`; never emit PII in logs or `stdout` |
| Anti-Pattern | `BLOCK` | `ValidAudience\s*=\s*"http://`, `Audience\s*=\s*"http://`, `MapMcp\(\)` missing `.RequireAuthorization`, `AllowAnyOrigin\(\)` | Note `#if DEBUG` localhost test fixtures separately (still prefer HTTPS) | HTTPS issuer/audience + `RequireHttpsMetadata = true` + `AddMcp` RFC 8707 + narrow CORS |
| Anti-Pattern | `CONCERNS` | `new HttpClient\(` registered via `AddSingleton` or stored in static field | Confirm no custom `SocketsHttpHandler` `PooledConnectionLifetime` management | `services.AddHttpClient(...)` with explicit timeout and resilience |

### Minimal Bad -> Good Diff

```diff
- builder.Services.AddSingleton(new HttpClient());
- Console.WriteLine($"Validated {name} ({email})");
- app.MapMcp();
+ builder.Logging.AddConsole(static c => c.LogToStandardErrorThreshold = LogLevel.Trace);
+ builder.Services.AddHttpClient("Upstream", static c => c.Timeout = TimeSpan.FromSeconds(15));
+ app.MapMcp().RequireAuthorization().RequireCors("McpClients");
```

## 3. Blazor Web App State, Forms & JS Interop

| Rule ID | Severity | What to Grep / Inspect | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `\[PersistentState\]` / `PersistAsJson` on tokens/profiles/keys/PII; secrets in `.Client/wwwroot/appsettings.json` | Confirm persisted payload contains only public non-secret UI view data | Minimal immutable non-secret view DTO; keep tokens/keys on BFF server |
| Anti-Pattern | `BLOCK` | `\(MarkupString\)`, `new MarkupString\(`, `eval` JS interop, unvalidated `\[JSInvokable\]` params | Exempt strictly static constants or output immediately preceded by allowlist HTML sanitizer | Default Razor `@value` encoding + strict `[JSInvokable]` shape/authZ checks |
| Anti-Pattern | `BLOCK` | `Model!\.`, `null!`, nullable `[SupplyParameterFromForm]`, `<EditForm.*OnSubmit=` without validation | Verify if `EditContext.Validate` is called manually in `OnSubmit` | `private FormModel Model { get; set; } = new;`, `FormName`, `OnValidSubmit` + immutable command |
| Anti-Pattern | `BLOCK` | Discarded `await Get.*Async?\(` result, `\.Single\(`, assigning collection element directly to `editItem` | Check if helper mutates component field internally vs returning a new array/list | Assign refreshed `ImmutableArray<T>`, use `FirstOrDefault`, copy into isolated edit draft |
| Anti-Pattern | `CONCERNS` | `InvokeAsync<IJSObjectReference>\("import"`, `DotNetObjectReference\.Create` without `IAsyncDisposable`; `catch\s*\(Exception` inside `DisposeAsync` | Check if component disposes refs via base class | `IAsyncDisposable.DisposeAsync` catching only `JSDisconnectedException` |

### Minimal Bad -> Good Diff

```diff
- <EditForm Model="Model" OnSubmit="SaveAsync">
-     <InputText @bind-Value="Model!.Id" />
- </EditForm>
- await GetMovies(); // return value discarded!
- editMovie = Movies.Single(m => m.Id == id);
+ <EditForm Model="Model" FormName="SaveShip" OnValidSubmit="SaveAsync" Enhance>
+     <DataAnnotationsValidator />
+     <InputText @bind-Value="Model.Id" />
+ </EditForm>
+ movies = [.. await MovieService.GetMoviesAsync(filter, ct)];
+ var match = movies.FirstOrDefault(m => m.Id == id);
+ if (match is not null) { editDraft = new MovieEditDraft { Id = match.Id, Name = match.Name }; }
```

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Keep `public` on routed/component Razor partial classes and mutability on `[Parameter]` / `[SupplyParameterFromForm]` / `EditForm` bind models (flag only non-form DTOs and helper services).
- `[ ]` Verify `.NET 8 / 9` apps using `PersistentComponentState` cleanly (disposing `PersistingComponentStateSubscription`) are NOT flagged for lacking `.NET 10` `[PersistentState]`.
- `[ ]` Verify `(MarkupString)` is NOT fed strictly a compile-time constant or verified allowlist-sanitized HTML before filing.
- `[ ]` Confirm `Stateful` MCP HTTP mode is flagged only when sticky routing, idle TTL, or `WithExposedHeaders("Mcp-Session-Id")` is missing.
- `[ ]` Note `modelcontextprotocol/csharp-sdk` **MIT -> Apache-2.0** license transition once per review when `ModelContextProtocol` is referenced.
