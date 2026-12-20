# Microsoft.Extensions.AI, VectorData & MCP C# SDK (.NET 8-10)

Reference distilled from. *License note*: `modelcontextprotocol/csharp-sdk` carries an active **MIT -> Apache-2.0** code/spec transition notice (`CC-BY-4.0` docs) -- verify exact pinned package terms.

## AI Abstraction & MCP Transport Selector Matrix

| Option | Role / Transport | Scaling | Security & Ops Requirement | Best Fit |
| --- | --- | --- | --- | --- |
| **`Microsoft.Extensions.AI`** | `IChatClient`, `IEmbeddingGenerator` | `[+]` Swappable | `EnableSensitiveData = false`; tenant-scoped cache | **Default** C# LLM/embedding abstraction |
| **`Semantic Kernel`** | Multi-agent planners (on MEAI) | `[ ]` Moderate | Same telemetry & authZ guardrails | Complex multi-agent orchestration |
| **Raw Vendor SDK** | Provider-specific APIs | `[-]` High lock-in | DIY telemetry, caching, tool caps | Brand-new provider-only features |
| **MCP `stdio`** | `WithStdioServerTransport` | 1:1 local | `stdout` = JSON-RPC only; logs -> `stderr` | CLI tools, IDE extensions, sidecars |
| **MCP HTTP (`Stateless`)** | `HttpServerSessionMode.Stateless` | `[+]` Horizontal | HTTPS + RFC 8707 `AddMcp` + `JwtBearer` + CORS | **Default** remote production MCP |
| **MCP HTTP (`Stateful`)** | `HttpServerSessionMode.Stateful` | `[ ]` Sticky | Same + idle TTL + expose `Mcp-Session-Id` | Sampling/elicitation callbacks |

## Best Practices (`[+]`)

- **Best Practice -- Canonical `ChatClientBuilder` Order**: `UseOpenTelemetry(EnableSensitiveData = false)` -> `UseDistributedCache` -> `UseFunctionInvocation` captures end-to-end latency, cache hits, and tool invocations cleanly.
- **Best Practice -- Streaming Tool Calls with Caps**: Use `AIFunctionFactory.Create` + `GetStreamingResponseAsync` with `CancellationToken`, argument allowlists/authZ checks, and maximum iteration caps.
- **Best Practice -- `VectorStoreCollection<TKey, TRecord>`**: `notnull` keys, `ReadOnlyMemory<float>` vectors, `CancellationToken` on every call, and explicit immutable miss wrappers (`LookupResult<T>`) instead of leaking raw `null`/`null!`.
- **Best Practice -- Zero-PII Telemetry & Explicit OTel Allowlists**: Fixed constant `ActivitySourceName`, `EnableSensitiveData = false` in prod, explicit source/meter subscriptions (never `"*"`).
- **Best Practice -- MCP `stdio` Log Isolation**: Set `LogToStandardErrorThreshold = LogLevel.Trace` so zero log bytes touch `stdout`.
- **Best Practice -- Protected Remote MCP HTTP**: `HttpServerSessionMode.Stateless`, HTTPS `JwtBearer` (`RequireHttpsMetadata = true`), RFC 8707 `.AddMcp(...)`, `.RequireAuthorization`, and explicit CORS origin/header allowlist.

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| `UseDistributedCache` (Trade-Off) | Multi-node TLS+ACL Redis/`HybridCache` with tenant-scoped keys | Single-node memory cache on replicas or unscoped per-user prompts |
| Zero-Copy `ReadOnlyMemory<float>` (Trade-Off) | Feeding `VectorStoreCollection` or `TensorPrimitives.CosineSimilarity` | Legacy array-only SDKs |
| `HttpServerSessionMode.Stateful` (Trade-Off) | Server-to-client sampling/elicitation needing `Mcp-Session-Id` | Pure RPC tools or platforms lacking sticky routing |

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- `EnableSensitiveData = true`, `Guid.NewGuid` Sources & Wildcard `AddSource("*")`**: Leaks prompts/PII, breaks trace correlation, and floods OTel collectors.
- **Anti-Pattern -- Misordered `ChatClientBuilder`**: Placing `UseFunctionInvocation` outside telemetry/cache blinds outer spans and breaks cache coherence.
- **Anti-Pattern -- Singleton `new HttpClient` in MCP Servers**: Pins stale DNS and skips `IHttpClientFactory` timeouts/resilience.
- **Anti-Pattern -- PII Console Logging, `http://` Audience & Wildcard CORS**: Leaks user PII, enables token-audience confusion, and drops origin isolation.

## Minimal Protected Stateless MCP HTTP Setup

```csharp
var builder = WebApplication.CreateBuilder(args);
string[] allowedOrigins = builder.Configuration.GetSection("Mcp:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(o => o.AddPolicy("McpClients", p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "DELETE", "OPTIONS")
    .WithHeaders("Content-Type", "Authorization", "MCP-Protocol-Version", "Mcp-Session-Id")));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = "https://auth.example.com";
        o.Audience = "https://mcp.example.com";
        o.RequireHttpsMetadata = true;
    })
    .AddMcp(static o => o.ResourceMetadata = new() { Resource = new Uri("https://mcp.example.com") });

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
