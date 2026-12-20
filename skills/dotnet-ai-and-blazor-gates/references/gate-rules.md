# .NET AI, MCP SDK & Blazor Web Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `AIB001` | `ERROR` | `EnableSensitiveData = true` in `Microsoft.Extensions.AI` OpenTelemetry | Logs raw user prompts, completions, and PII into observability sinks | Keep `false` in production; scrub/classify telemetry payloads |
| `AIB002` | `WARN` | Wildcard `AddSource("*")` / `AddMeter("*")` | Explodes telemetry cardinality and cost across third-party libraries | Subscribe to explicit named `ActivitySource` and `Meter` names only |
| `AIB003` | `ERROR` | `new HttpClient(` inside MCP tool or Blazor component/service | Causes socket exhaustion and bypasses resilience/auth handlers | Inject `IHttpClientFactory` or typed client via DI |
| `AIB004` | `ERROR` | `(MarkupString)` cast in `.razor`/`.cs` | Bypasses Razor HTML encoding, enabling stored/reflected XSS | Render plain Razor text or sanitize strictly with an allowlist HTML sanitizer |
| `AIB005` | `WARN` | `Model!.` / `null!` in `.razor`/`.cs` | Silences nullable checks on uninitialized form/component state | Guard with `if (Model is not { } model)` or initialize defaults (`required` / `new`) |
| `AIB006` | `ERROR` | Plaintext `http://` JWT/MCP `Audience` or `ValidAudience` string | Weakens token audience validation and encourages non-TLS deployment | Enforce HTTPS canonical resource URIs (`https://...`) |
| `AIB007` | `ERROR` | `Console.Write` / `Console.WriteLine` inside MCP `stdio` server files | Corrupts JSON-RPC framing on `stdout`, breaking MCP clients | Route all diagnostics to `ILogger` / `Console.Error` (`stderr`) |
| `AIB008` | `WARN` | Broad `catch (Exception)` inside `DisposeAsync` | Masks real bugs during Blazor circuit cleanup | Catch specifically `JSDisconnectedException` (and `ObjectDisposedException` if justified) |

## Notes

- `AIB007` triggers on files referencing `WithStdioServerTransport` or `StdioServerTransport` (or named `*Mcp*`/`*Stdio*`).
- `AIB008` skips `DisposeAsync` blocks that catch `JSDisconnectedException` directly.
