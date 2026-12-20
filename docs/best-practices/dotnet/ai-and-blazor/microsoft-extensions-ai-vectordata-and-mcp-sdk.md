# Microsoft.Extensions.AI, VectorData & MCP C# SDK (.NET 8--10)

- **Domain**: `dotnet-ai-and-blazor-web` (Stage 3 domain)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (`C# 12 / 13 / 14`) -- excludes post-.NET 10 targets and previews
- **Side**: Server / Client / Local CLI (`stdio` & Streamable HTTP)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-015/05` (`P01`--`P12`, `P18`)
- **License Hygiene**: `dotnet/extensions` and `dotnet/ai-samples` are MIT. **`modelcontextprotocol/csharp-sdk` carries an active MIT -> Apache-2.0 code/spec transition notice** (`CC-BY-4.0` docs) -- verify the exact pinned release license before shipping commercial products. All C# snippets below are minimal, original, license-clean `.NET 8--10` illustrations.

---

## 1. Context & When to Apply

Apply this document when building `.NET 8 / 9 / 10` applications that call LLMs,
generate embeddings, query vector stores, or expose Model Context Protocol (MCP)
tools and resources using `Microsoft.Extensions.AI` (`MEAI`),
`Microsoft.Extensions.VectorData`, or the official `ModelContextProtocol` C# SDK.
It does not cover Blazor Web App render modes, forms, or circuit lifecycle
(covered by the companion Blazor Web App document in this domain) nor generic
prompt-engineering techniques.

### AI Abstraction & MCP Transport Selectors (`.NET <= 10`)

| Option | Role / Transport | Lock-In / Scaling | Security & Ops Requirement | Best Fit |
| --- | --- | --- | --- | --- |
| **`Microsoft.Extensions.AI`** | `IChatClient`, `IEmbeddingGenerator<TInput, TEmbedding>` | `[+]` Very low (swappable providers) | `EnableSensitiveData = false`; tenant-scoped cache | **Default** C# abstraction for LLM & embedding calls |
| **`Semantic Kernel`** | Multi-agent planners, prompt templates (built on MEAI) | `[ ]` Moderate | Same telemetry & authZ guardrails as MEAI | Complex multi-agent orchestration or legacy SK assets |
| **Raw Vendor SDK** | Provider-specific endpoints (`OpenAI`, `Azure.AI.OpenAI`) | `[-]` High | DIY telemetry, caching, and tool-loop limits | Brand-new provider-only APIs absent from MEAI |
| **MCP `stdio`** | Local subprocess JSON-RPC (`WithStdioServerTransport`) | 1:1 local host | **`stdout` = JSON-RPC only**; route all logs to `stderr` | CLI tools, IDE extensions, desktop sidecars |
| **MCP Streamable HTTP (`Stateless`)** | ASP.NET Core (`HttpServerSessionMode.Stateless`) | `[+]` Affinity-free horizontal scale | HTTPS + RFC 8707 `AddMcp` + `JwtBearer` + narrow CORS | **Default** remote production MCP servers |
| **MCP Streamable HTTP (`Stateful`)** | ASP.NET Core (`HttpServerSessionMode.Stateful`) | `[ ]` Requires sticky sessions | Same + bounded session TTL + expose `Mcp-Session-Id` | Remote servers needing server->client sampling/elicitation |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

Total: **13 decisions** (`6` `[+]` Best Practices, `3` `[ ]` Conditional Patterns, `4` `[-]` Anti-Patterns).

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Register `IChatClient` once via `ChatClientBuilder`: `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation` | `[P1/P3/P4/P5]` Clean decorator order captures end-to-end latency, cache hits, and tool calls without vendor lock-in (`P01`, `P18`) |
| `BP-02` | `[+]` | Use `AIFunctionFactory.Create` + `GetStreamingResponseAsync` with `CancellationToken`, argument allowlists, and max iteration caps | `[P1/P2/P3]` Streams tokens with low TTFB while blocking runaway tool loops and unauthorized tool arguments (`P02`) |
| `BP-03` | `[+]` | Use `VectorStoreCollection<TKey, TRecord>` (`notnull` key) with `ReadOnlyMemory<float>` and non-null miss mapping at repo boundaries | `[P1/P3/P4]` Provider-agnostic CRUD/search, zero-copy vectors, cancellation, and no raw `null` leaks into app services (`P06`) |
| `BP-04` | `[+]` | Keep `EnableSensitiveData = false` in prod with fixed constant `ActivitySource` names and explicit OTel source/meter allowlists | `[P2/P3/P5]` Prevents prompt/PII leakage to trace backends and stops collector cardinality/FinOps explosions (`P03`, `P10`) |
| `BP-05` | `[+]` | On MCP `stdio` servers, set `LogToStandardErrorThreshold = LogLevel.Trace` so `stdout` carries strictly JSON-RPC frames | `[P1/P2]` Eliminates protocol corruption from stray console logs while preserving structured diagnostics on `stderr` (`P07`) |
| `BP-06` | `[+]` | Protect remote MCP HTTP with `Stateless` mode, `AddMcp` RFC 8707 metadata, HTTPS `JwtBearer`, `.RequireAuthorization()`, and narrow CORS | `[P1/P2/P4/P5]` Enables affinity-free scale-out, strict OAuth 2.1 resource binding, and browser origin/header isolation (`P09`, `P11`) |
| `CP-01` | `[ ]` | Enable `UseDistributedCache` backed by TLS+ACL Redis/`HybridCache` with tenant-scoped cache keys | `[P2/P3/P5]` Cuts LLM cost/latency, but risks cross-tenant prompt leaks or cold-cache drift without key scoping (`P04`) |
| `CP-02` | `[ ]` | Pass `IEmbeddingGenerator` `.Vector` (`ReadOnlyMemory<float>`) or `.Vector.Span` directly instead of `.Vector.ToArray()` | `[P3/P4]` Eliminates heap copies on hot RAG pipelines; allocate `ToArray()` only for legacy array-only SDKs (`P05`) |
| `CP-03` | `[ ]` | Use `HttpServerSessionMode.Stateful` Streamable HTTP with session affinity, bounded TTL, and `Mcp-Session-Id` CORS exposure | `[P1/P2/P5]` Unlocks server->client sampling/elicitation at the cost of sticky routing and memory-bound sessions (`P09`) |
| `AP-01` | `[-]` | Ship `EnableSensitiveData = true`, `Guid.NewGuid()` `ActivitySource` names, undisposed `TracerProvider`, or `AddSource("*")` / `AddMeter("*")` | `[P2/P3/P5]` Leaks user prompts/PII, breaks trace correlation, leaks resources, and floods OTel collectors (`P03`, `P10`) |
| `AP-02` | `[-]` | Place `UseFunctionInvocation()` outside `UseOpenTelemetry()` / `UseDistributedCache()` or build unused conversation lists | `[P1/P3/P5]` Blinds outer latency spans, breaks cache coherence, and misleads maintainers on chat state (`P18`) |
| `AP-03` | `[-]` | Register manual singleton `new HttpClient()` inside MCP servers/tools instead of `IHttpClientFactory` (`AddHttpClient`) | `[P1/P3/P4]` Stale DNS caching, socket issues, and no resilience/timeout/redaction handler pipeline (`P08`) |
| `AP-04` | `[-]` | Log user name/email PII to stdout/console, accept plaintext `http://` JWT `ValidAudience`, or allow wildcard `*` CORS on MCP HTTP | `[P2]` Exposes PII in logs, permits insecure token audience confusion, and weakens browser isolation (`P12`, `P09`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Register `IChatClient` with Canonical `ChatClientBuilder` Order

- **Why Best Practice**: Composing `UseOpenTelemetry()` outermost, `UseDistributedCache()` in the middle, and `UseFunctionInvocation()` innermost records complete user-facing latency (including cache hits and multi-step tool calls), reuses cached responses safely, and keeps providers swappable behind DI (`dotnet/ai-samples @ b4933e6`, `DependencyInjection.cs` L9-L19).
- **Why Not Alternatives**: Reversing the chain hides tool-invocation latency from outer spans and creates inconsistent cache keys (`P18`). Calling vendor SDKs directly duplicates retry, caching, and telemetry boilerplate.

```csharp
// Original minimal .NET 10 registration: internal sealed/static, zero PII, canonical order
internal static class AiClientRegistration
{
    internal const string ActivitySourceName = "Contoso.AI";

    internal static IServiceCollection AddHardenedChatClient(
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

### `[+] BP-02`: Stream Tool-Calling Responses with Bounded Iterations & Validation

- **Why Best Practice**: `AIFunctionFactory.Create` generates deterministic JSON schemas from C# signatures, while `GetStreamingResponseAsync` reduces time-to-first-byte and honors `CancellationToken` (`dotnet/ai-samples @ b4933e6`, `ToolCalling.cs` L11-L24). Always validate tool arguments against explicit allowlists/authZ scopes (never trust LLM-generated SQL, file paths, or URLs) and cap maximum function-invocation rounds.
- **Why Not Alternatives**: Non-streaming `GetResponseAsync` buffers entire replies in memory on long outputs. Unbounded tool loops allow prompt-injected inputs to exhaust token budgets and downstream APIs.

```csharp
// Original minimal .NET 10 tool contract: immutable DTO, explicit validation, cancellation
internal sealed record LookupOrderRequest(string OrderId);

internal sealed record OrderStatusResult(string OrderId, string Status, bool Found);

internal sealed class OrderToolService
{
    private readonly IOrderReader _reader;

    internal OrderToolService(IOrderReader reader) => _reader = reader;

    internal async Task<OrderStatusResult> GetOrderStatusAsync(
        LookupOrderRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId) || request.OrderId.Length > 32)
        {
            return new OrderStatusResult(string.Empty, "invalid_order_id", Found: false);
        }

        var status = await _reader.FindStatusAsync(request.OrderId, ct);
        return status is null
            ? new OrderStatusResult(request.OrderId, "not_found", Found: false)
            : new OrderStatusResult(request.OrderId, status, Found: true);
    }
}
```

### `[+] BP-03`: Abstract Vector Stores via `VectorStoreCollection<TKey, TRecord>`

- **Why Best Practice**: `Microsoft.Extensions.VectorData.Abstractions` enforces `where TKey : notnull where TRecord : class`, `CancellationToken` on every async operation, and `IDisposable` cleanup (`dotnet/extensions @ 8205ed0`, `VectorStoreCollection.cs` L23-L60). Wrap nullable `GetAsync` misses (`TRecord?`) into explicit immutable result types at your repository boundary instead of returning raw `null` or using `null!` / `!.`.
- **Why Not Alternatives**: Coupling application services directly to one vendor's vector SDK blocks migrations and duplicates indexing/search plumbing.

```csharp
// Original minimal .NET 10 repository boundary: immutable record + non-null miss outcome
internal sealed record DocumentChunk(
    [property: VectorStoreKey] string Id,
    [property: VectorStoreData] string TenantId,
    [property: VectorStoreVector(1536, DistanceFunction = DistanceFunction.CosineSimilarity)]
    ReadOnlyMemory<float> Embedding);

internal readonly record struct LookupResult<T>(bool Found, T? Value) where T : class;

internal sealed class ChunkRepository
{
    private readonly VectorStoreCollection<string, DocumentChunk> _collection;

    internal ChunkRepository(VectorStoreCollection<string, DocumentChunk> collection) =>
        _collection = collection;

    internal async Task<LookupResult<DocumentChunk>> FindAsync(string key, CancellationToken ct)
    {
        var chunk = await _collection.GetAsync(key, cancellationToken: ct);
        return chunk is null
            ? new LookupResult<DocumentChunk>(Found: false, Value: null)
            : new LookupResult<DocumentChunk>(Found: true, Value: chunk);
    }
}
```

### `[+] BP-04`: Enforce Zero-PII Telemetry & Explicit OTel Source Subscriptions

- **Why Best Practice**: Disabling `EnableSensitiveData` keeps user prompts, attachments, tool arguments, and model completions out of shared trace backends (`P03`). Using a fixed constant `ActivitySourceName` and subscribing explicitly to known MCP/AI/HTTP sources preserves cross-service trace correlation and predictable telemetry cost (`P10`).
- **Why Not Alternatives**: Turning on sensitive capture in production creates compliance/GDPR exposure; wildcard subscriptions (`"*"`) flood OTel pipelines with high-cardinality internal runtime noise.

### `[+] BP-05`: Route All MCP `stdio` Logs Strictly to `stderr`

- **Why Best Practice**: Over `stdio` transport, `stdout` IS the JSON-RPC wire protocol. Setting `LogToStandardErrorThreshold = LogLevel.Trace` guarantees diagnostic logs never corrupt framed messages (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `QuickstartWeatherServer/Program.cs` L9-L16). Validate every incoming tool argument before executing subprocess, network, or filesystem logic.
- **Why Not Alternatives**: Default console logging writes `info:` lines to `stdout`, breaking every MCP client handshake and response parser immediately.

```csharp
// Original minimal .NET 10 MCP stdio host: stdout reserved exclusively for JSON-RPC
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(static console =>
{
    console.LogToStandardErrorThreshold = LogLevel.Trace;
});

builder.Services.AddHttpClient("UpstreamApi", static client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
```

### `[+] BP-06`: Harden Remote MCP Streamable HTTP (`Stateless` + RFC 8707 + CORS)

- **Why Best Practice**: Combining `HttpServerSessionMode.Stateless`, `JwtBearer` with strict HTTPS issuer/audience/lifetime/signing-key checks, `.AddMcp(...)` RFC 8707 protected resource metadata, `.RequireAuthorization()`, and an explicit CORS allowlist (`Content-Type`, `MCP-Protocol-Version`, `Mcp-Session-Id`) achieves secure, horizontally scalable deployment without sticky sessions (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `AspNetCoreMcpServer/Program.cs` L15-L37, `ProtectedMcpServer/Program.cs` L35-L114).
- **Why Not Alternatives**: Unauthenticated HTTP endpoints expose internal tools to SSRF/abuse; permissive wildcard CORS leaks authenticated endpoints to arbitrary browser origins; `Stateful` mode complicates autoscaling when server-initiated callbacks are unnecessary.

```csharp
// Original minimal .NET 10 protected stateless MCP HTTP setup
var builder = WebApplication.CreateBuilder(args);
string[] allowedOrigins = builder.Configuration.GetSection("Mcp:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("McpClients", policy => policy
        .WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST", "DELETE", "OPTIONS")
        .WithHeaders("Content-Type", "Authorization", "MCP-Protocol-Version", "Mcp-Session-Id"));
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "https://auth.example.com";
        options.Audience = "https://mcp.example.com";
        options.RequireHttpsMetadata = true;
    })
    .AddMcp(static options =>
    {
        options.ResourceMetadata = new() { Resource = new Uri("https://mcp.example.com") };
    });

builder.Services.AddAuthorization();
builder.Services.AddMcpServer()
    .WithHttpTransport(static http => http.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();
app.UseCors("McpClients");
app.UseAuthentication();
app.UseAuthorization();
app.MapMcp().RequireAuthorization().RequireCors("McpClients");
await app.RunAsync();
```

### `[ ] CP-01`: `UseDistributedCache` with Multi-Node Redis & Tenant Scoping

- **Apply Only When**: Repeated deterministic prompts/completions justify caching and responses contain no un-scoped per-user secrets.
- **Do NOT Apply When**: Multi-instance deployments rely on single-node in-memory cache (`AddDistributedMemoryCache`), or tenant/user/role identifiers are omitted from the cache key.
- **Why Conditional**: In-memory caching wastes money across replicas; TLS+ACL Redis (`IDistributedCache` / `HybridCache`) delivers real FinOps savings only when cache keys isolate tenants and TTLs bound staleness (`dotnet/ai-samples @ b4933e6`, `Caching.cs` L11-L26).

### `[ ] CP-02`: Zero-Copy Embedding Vectors (`ReadOnlyMemory<float>`)

- **Apply Only When**: Feeding `IEmbeddingGenerator<string, Embedding<float>>` outputs into `VectorStoreCollection`, SIMD cosine similarity (`TensorPrimitives`), or span-aware serializers.
- **Do NOT Apply When**: Interfacing strictly with a legacy third-party API that accepts only `float[]` and cannot be replaced or upgraded.
- **Why Conditional**: `embedding.Vector` is already `ReadOnlyMemory<float>`; calling `.Vector.ToArray()` (`dotnet/ai-samples @ b4933e6`, `TextEmbedding.cs` L7-L13) allocates a fresh array per chunk and creates heavy GC pressure on large RAG ingestion batches.

```csharp
// Original minimal .NET 10 zero-copy cosine similarity: ReadOnlySpan<float>, zero .ToArray()
internal static class EmbeddingMath
{
    internal static float CosineSimilarity(ReadOnlyMemory<float> left, ReadOnlyMemory<float> right)
    {
        if (left.Length != right.Length || left.Length == 0)
        {
            return 0f;
        }

        return TensorPrimitives.CosineSimilarity(left.Span, right.Span);
    }
}
```

### `[ ] CP-03`: `HttpServerSessionMode.Stateful` Streamable HTTP

- **Apply Only When**: Your MCP server actively uses server-to-client sampling or elicitation across multiple requests tied to `Mcp-Session-Id`.
- **Do NOT Apply When**: Tools are pure request/response RPCs or your platform cannot enforce sticky-session routing across pods.
- **Why Conditional**: Enables bidirectional MCP workflows, but pins sessions to a single instance, demands `WithExposedHeaders("Mcp-Session-Id")` on CORS, and requires strict idle session TTLs to prevent memory exhaustion (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `AspNetCoreMcpServer/Program.cs` L15-L37).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Sensitive Prompt Capture, Random Sources & Wildcard OTel

- **What It Looks Like**: `o.EnableSensitiveData = true`, `var source = Guid.NewGuid().ToString()`, undisposed `TracerProvider`, or `.AddSource("*")` / `.AddMeter("*")`.
- **Why It Is a Bad Practice**: Captures full user prompts, PII, tool inputs, and completions into trace storage (`dotnet/ai-samples @ b4933e6`, `OpenTelemetry.cs` L10-L21), destroys trace continuity across restarts, and explodes metric cardinality/collector spend (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `AspNetCoreMcpServer/Program.cs` L39-L46).
- **Replace With**: `BP-04` (`EnableSensitiveData = false`, fixed constant `ActivitySourceName`, DI-managed OTel provider, explicit source/meter allowlists).

### `[-] AP-02`: Misordered `ChatClientBuilder` Pipeline & Dead Conversation State

- **What It Looks Like**: Calling `.UseFunctionInvocation()` outside `.UseOpenTelemetry()` and `.UseDistributedCache()`, or allocating a `List<ChatMessage>` that is never passed to `GetResponseAsync`.
- **Why It Is a Bad Practice**: Outer latency spans miss tool execution overhead, cache behavior becomes inconsistent, and dead state confuses code reviewers (`dotnet/ai-samples @ b4933e6`, `Middleware.cs` L35-L48).
- **Replace With**: `BP-01` canonical ordering (`UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation`) and explicit, immutable/scoped conversation history passing.

### `[-] AP-03`: Manual Singleton `new HttpClient()` in MCP Servers

- **What It Looks Like**: `using var httpClient = new HttpClient(); builder.Services.AddSingleton(httpClient);` inside an MCP server host.
- **Why It Is a Bad Practice**: Pins stale DNS records indefinitely, bypasses `IHttpClientFactory` handler rotation, timeouts, and resilience pipelines (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `QuickstartWeatherServer/Program.cs` L18-L20).
- **Replace With**: `builder.Services.AddHttpClient(...)` with explicit timeouts, HTTPS-only schemes, and standard resilience handlers (`BP-05` example).

### `[-] AP-04`: PII Console Logging, Plaintext `http://` Audience & Wildcard CORS

- **What It Looks Like**: `Console.WriteLine($"Token validated for: {name} ({email})")`, `ValidAudience = "http://localhost:7071/"`, or `AllowAnyOrigin()` on remote MCP endpoints.
- **Why It Is a Bad Practice**: Leaks user identity PII into logs (and corrupts `stdio` if reused there), normalizes plaintext audience URLs vulnerable to token confusion in deployed environments, and drops browser origin boundaries (`modelcontextprotocol/csharp-sdk @ 09dafc9`, `ProtectedMcpServer/Program.cs` L12, L60-L62).
- **Replace With**: `BP-06` (HTTPS issuer/audience, `RequireHttpsMetadata = true`, explicit CORS origin/header allowlists, redacted structured logs using `TraceId` or opaque subject IDs only).

---

## 5. Production Hardening & Review Checklist

- [ ] **MEAI Middleware Order**: `UseOpenTelemetry()` is outermost, `UseDistributedCache()` middle, `UseFunctionInvocation()` innermost (`BP-01`, `AP-02`).
- [ ] **Tool Calling Guardrails**: `CancellationToken` threaded end-to-end, tool arguments validated against allowlists/authZ scopes, max tool-call iterations capped (`BP-02`).
- [ ] **VectorData Hygiene**: `VectorStoreCollection<TKey, TRecord>` uses `notnull` keys, `ReadOnlyMemory<float>` (no hot-path `.ToArray()`), and non-null miss wrappers (`BP-03`, `CP-02`).
- [ ] **Caching Isolation**: `UseDistributedCache` uses TLS+ACL Redis/`HybridCache` in multi-node apps with tenant-scoped cache keys (`CP-01`).
- [ ] **Telemetry & Privacy**: `EnableSensitiveData = false` in prod; fixed constant `ActivitySourceName`; zero `AddSource("*")` / `AddMeter("*")` wildcards (`BP-04`, `AP-01`).
- [ ] **MCP `stdio` Isolation**: `LogToStandardErrorThreshold = LogLevel.Trace` confirmed so zero log bytes touch `stdout` (`BP-05`).
- [ ] **MCP HTTP Security**: `Stateless` by default (`Stateful` only with sticky sessions, TTL, exposed `Mcp-Session-Id`), HTTPS `JwtBearer` + RFC 8707 `AddMcp`, `.RequireAuthorization()`, narrow CORS allowlist, zero PII in logs (`BP-06`, `CP-03`, `AP-04`).
- [ ] **HttpClient Lifecycle**: Zero manual singleton `new HttpClient()` in MCP servers/tools; all outbound calls use `IHttpClientFactory` (`AP-03`).
- [ ] **License Check**: Exact pinned `ModelContextProtocol` NuGet release checked for **MIT -> Apache-2.0** transition terms (`docs/best-practices/methodology.md`).
- [ ] **C# Code Hygiene**: Zero unflagged `null!`/`default!`/`!.`, immutable DTOs/records, zero-copy `ReadOnlyMemory<float>`/`ReadOnlySpan<float>`, `internal sealed` defaults (public reserved solely for DI/exported SDK contracts).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-015/05` (`P01`--`P12`, `P18`)
  - `dotnet/ai-samples @ b4933e6` (MIT -- sparse `src/`)
  - `dotnet/extensions @ 8205ed0` (MIT -- `Microsoft.Extensions.VectorData.Abstractions`)
  - `modelcontextprotocol/csharp-sdk @ 09dafc9` (MIT -> Apache-2.0 code/spec transition; `CC-BY-4.0` docs)
