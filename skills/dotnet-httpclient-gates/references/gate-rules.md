# HttpClient & Resilience Static Gate Rules (<= .NET 10)

Provenance: cross-source engineering synthesis

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `HTTP001` | `ERROR` | Socket & DNS Lifetime | Direct `new HttpClient` | Register typed client with `IHttpClientFactory` + `AddStandardResilienceHandler` |
| `HTTP002` | `ERROR` | Shared Header Mutation | Mutating `DefaultRequestHeaders` | Set per-request headers on `HttpRequestMessage` or inside a `DelegatingHandler` |
| `HTTP003` | `ERROR` | Unbounded Timeout | `Timeout.InfiniteTimeSpan` | Configure finite per-attempt and total request timeouts |
| `HTTP004` | `ERROR` | TLS Certificate Validation | Custom TLS validation callback | Ensure strict chain/hostname checks; never accept any cert |
| `HTTP005` | `WARN` | Cancellation & SSRF Hygiene | Outbound call potentially missing `CancellationToken` or SSRF check | Pass `ct` and validate dynamic URLs against allowlist (block `169.254.169.254` / RFC1918) |
| `HTTP006` | `WARN` | Retry-After Clamping | Raw `Retry-After` parsing or `RetryAfter` property access | Clamp server-supplied `Retry-After` delays to a safe maximum (e.g., `<= 30s`) |

## False-Positive & Suppression Notes

- `HTTP001` inside `WebApplicationFactory` test fixtures or single-shot CLI tools may be acceptable when disposed cleanly.
- `HTTP005` is a heuristic check for calls without obvious `ct` / `CancellationToken` identifiers; confirm manually when forwarding a differently named token.
- `HTTP006` matches both unsafe `int.Parse(...Retry-After)` calls and typed `Headers.RetryAfter` reads; verify manually that `Delta`/`Date` values are clamped to an explicit upper bound before dismissing.
