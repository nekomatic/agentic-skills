# 08. AI & MCP Anti-Patterns: PII, Wildcards & `HttpClient`

## Contents

- [1. Master Verified Anti-Pattern Table](#1-master-verified-anti-pattern-table)
- [2. Bad -> Good Diff: `HttpClient` & Telemetry Wildcards](#2-bad---good-diff-httpclient--telemetry-wildcards-p08-p10)
- [3. Bad -> Good Diff: PII Stdout & Plaintext `http://` Audience](#3-bad---good-diff-pii-stdout--plaintext-http-audience-p12)
- [4. Hardening Checklist](#4-hardening-checklist)

Upstream provenance: (`dotnet/ai-samples @ b4933e6`, `modelcontextprotocol/csharp-sdk @ 09dafc9`).

## 1. Master Verified Anti-Pattern Table

| ID | Upstream Sample Defect | Risk | Hardened Fix |
| --- | --- | --- | --- |
| | `OpenTelemetry.cs`: `EnableSensitiveData = true` + `Guid.NewGuid` source | Leaks prompts/PII; orphaned trace source | `EnableSensitiveData = false` + fixed constant source name |
| | `TextEmbedding.cs`: `.Vector.ToArray` | Redundant heap copy per vector | Pass `ReadOnlyMemory<float>` / `.Span` directly |
| | `QuickstartWeatherServer`: singleton `new HttpClient` | Stale DNS; bypasses resilience/factory | `builder.Services.AddHttpClient(...)` |
| | `AspNetCoreMcpServer`: `AddSource("*")` / `AddMeter("*")` | Cardinality & FinOps explosion | Subscribe strictly to explicit source/meter names |
| | `ProtectedMcpServer`: `Console.WriteLine` name/email + `http://` audience | PII leak + insecure audience | Redacted structured logs + HTTPS `ValidAudience` |
| | `Middleware.cs`: `UseFunctionInvocation` outside `UseOpenTelemetry` | Lost total-latency spans; cache drift | `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation` |

## 2. Bad -> Good Diff: `HttpClient` & Telemetry Wildcards

```csharp
// [-] BAD: Singleton new HttpClient + wildcard telemetry subscriptions
// using var http = new HttpClient();
// builder.Services.AddOpenTelemetry().WithTracing(t => t.AddSource("*"));

// [+] GOOD: Managed IHttpClientFactory + explicit ActivitySource name
builder.Services.AddHttpClient("downstream", static c =>
{
    c.BaseAddress = new Uri("https://api.example.com/");
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddOpenTelemetry()
    .WithTracing(static t => t.AddSource("Contoso.MCP"));
```

## 3. Bad -> Good Diff: PII Stdout & Plaintext `http://` Audience

```csharp
// [-] BAD: Leaks user email to stdout (corrupts stdio!) & uses plaintext audience
// Console.WriteLine($"Validated: {name} ({email})");
// options.TokenValidationParameters.ValidAudience = "http://localhost:7071/";

// [+] GOOD: Opaque subject/trace ID via ILogger (stderr on stdio) + HTTPS audience
// logger.LogInformation("MCP request authorized.");
// options.TokenValidationParameters.ValidAudience = "https://mcp.example.com/";
```

## 4. Hardening Checklist

- `[+]` `EnableSensitiveData = false` verified across all non-local environments.
- `[+]` Zero `AddSource("*")`, `AddMeter("*")`, or `Console.WriteLine` PII dumps.
- `[+]` Zero singleton `new HttpClient` instances inside MCP tools.
- `[+]` Exact `ChatClientBuilder` order verified (`OTel` outer -> `Cache` -> `Tools` inner).
- `[+]` HTTPS-only RFC 8707 audiences and narrow CORS allowlists enforced.
