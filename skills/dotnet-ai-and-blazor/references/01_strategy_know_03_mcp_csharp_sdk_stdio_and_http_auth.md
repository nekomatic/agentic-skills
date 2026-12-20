# 03. Official MCP C# SDK: `stdio`, Streamable HTTP & OAuth (.NET 8--10)

## Contents

- [License Transition Notice](#license-transition-notice)
- [Transport & Session Mode Matrix](#transport--session-mode-matrix)
- [Hardened `stdio` Server (`stderr` Logging Only)](#hardened-stdio-server-stderr-logging-only)
- [Protected Streamable HTTP Server (`Stateless` + RFC 8707)](#protected-streamable-http-server-stateless--rfc-8707)
- [Anti-Pattern Alerts](#anti-pattern-alerts)
- [Verification Checklist](#verification-checklist)

## License Transition Notice

`modelcontextprotocol/csharp-sdk` (`main @ 09dafc9`) carries an active
**MIT -> Apache-2.0** licensing transition for code and specification
contributions, while documentation (excluding specs) is **`CC-BY-4.0`**. Verify
the pinned NuGet package version license before upgrading.

## Transport & Session Mode Matrix

| Transport / Mode | Hosting | Horizontal Scale | Server->Client Sampling | Primary Security Rule |
| --- | --- | --- | --- | --- |
| **`stdio`** | Local CLI / desktop subprocess | 1:1 local process | `[+]` Supported | **Stdout = JSON-RPC only** (logs strictly to `stderr`) |
| **Streamable HTTP (`Stateless`)** | `ModelContextProtocol.AspNetCore` | `[+]` Default (no stickiness) | `[-]` Not used | HTTPS + OAuth/JWT (`AddMcp`) + narrow CORS |
| **Streamable HTTP (`Stateful`)** | `SessionMode.Stateful` | `[ ]` Requires session affinity | `[+]` Supported (`Mcp-Session-Id`) | Same + bounded session TTL & expose `Mcp-Session-Id` |

## Hardened `stdio` Server (`stderr` Logging Only)

Attributed to `samples/QuickstartWeatherServer/Program.cs` (L9-L16). Register
external HTTP tools via `AddHttpClient` (fixing L18-L20 manual singleton
`new HttpClient` DNS trap!):

```csharp
var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace; // Never corrupt stdout JSON-RPC!
});

builder.Services.AddHttpClient("UpstreamApi", client =>
{
    client.BaseAddress = new Uri("https://api.example.com");
});

builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<WeatherTools>();

await builder.Build().RunAsync();
```

## Protected Streamable HTTP Server (`Stateless` + RFC 8707)

Attributed to `samples/ProtectedMcpServer/Program.cs` (L35-L114) and
`samples/AspNetCoreMcpServer/Program.cs` (L15-L37):

- Use `JwtBearer` with strict `ValidateIssuer`, `ValidateAudience` (HTTPS
 resource URL per RFC 8707!), `ValidateLifetime`, and
 `ValidateIssuerSigningKey`, paired with `.AddMcp(...)` resource metadata.
- Default to `HttpServerSessionMode.Stateless` for affinity-free horizontal
 scaling; switch to `Stateful` only when server->client sampling/elicitation
 is required.
- Keep CORS **disabled** unless browser clients call the server; when enabled,
 use an explicit origin allowlist and exact MCP headers (`Content-Type`,
 `Authorization`, `MCP-Protocol-Version`, plus `Mcp-Session-Id` if stateful).
- Apply `app.MapMcp.RequireAuthorization` (and `.RequireCors(...)` if used).

## Anti-Pattern Alerts

- `[-]` Singleton `using var httpClient = new HttpClient` (`QuickstartWeatherServer/Program.cs` L18-L20).
- `[-]` `AddSource("*")` / `AddMeter("*")` wildcards (`AspNetCoreMcpServer/Program.cs` L40-L43).
- `[-]` Logging user names/emails verbatim (`Console.WriteLine($"Token validated for: {name} ({email})")`) and plaintext `http://` audience (`ProtectedMcpServer/Program.cs` L12, L62).

## Verification Checklist

- `[ ]` `stdio` MCP servers send 100% of logs to `stderr`.
- `[ ]` HTTP MCP servers enforce HTTPS, JWT/OAuth (`AddMcp`), and `Stateless` mode unless sampling is required.
- `[ ]` External tool HTTP calls use `IHttpClientFactory` (`AddHttpClient`).
- `[ ]` Zero PII logged in `JwtBearerEvents` callbacks; zero wildcard CORS or OTel sources.
