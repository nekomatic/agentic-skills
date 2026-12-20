# 00. .NET 8--10 Baseline, Licenses & Client Library Matrix

Target frameworks: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
post-`.NET 10` preview TFMs and APIs.

## 1. Platform & Library Version / License Matrix

| Component / Package | License | Target TFMs | Native AOT Ready? | Notes |
| --- | --- | --- | --- | --- |
| `Microsoft.Extensions.Http` | MIT | `net8.0`--`net10.0` | `[+]` Yes | `IHttpClientFactory`, typed/named clients, `SocketsHttpHandler` |
| `Microsoft.Extensions.Http.Diagnostics` | MIT | `net8.0`--`net10.0` | `[+]` Yes | Extended logging, redaction, latency telemetry, `SetRequestMetadata` |
| `Microsoft.Extensions.Http.Resilience` | MIT | `net8.0`--`net10.0` | `[+]` Yes | Standard 5-layer resilience handler, hedging, retry budgets |
| `Microsoft.Extensions.TimeProvider.Testing` | MIT | `net8.0`--`net10.0` | `[+]` Yes (test) | `FakeTimeProvider` for deterministic retry/expiry tests |
| `Polly.Core` / `Polly.Extensions` (v8) | **BSD-3-Clause** | `net8.0`--`net10.0` | `[+]` Yes | Preserve copyright notice and no-endorsement clause when distributing derived code |
| `Refit` / `Refit.HttpClientFactory` / `Refit.Testing` | MIT | `net8.0`--`net10.0` | `[+]` Yes (source-gen) | Use `AddRefitGeneratedClient<T>` + `JsonSerializerContext`; avoid reflection fallback |
| `Flurl` / `Flurl.Http` | MIT | `netstandard2.0` / `net6.0` (runs on `net8.0`--`net10.0`) | `[-]` Partial / JIT | Dynamic/reflection conveniences are not `IsAotCompatible` |
| `RestSharp` (v107+) | Apache-2.0 | `net8.0`--`net10.0` | `[ ]` Check version | Wraps `HttpClient`; pass factory-managed instances explicitly |
| `Asp.Versioning.Http` | MIT | `net8.0`--`net10.0` | `[+]` Yes | Explicit API versioning, `ReportApiVersions`, deprecation headers |
| `Testcontainers` | MIT | `net8.0`--`net10.0` | `[+]` Yes (test) | Pin exact container image tags (never `:latest`) |

## 2. Version-Gated `.NET 8 / 9 / 10` Features

- **`.NET 8+`**: `TimeProvider`, `IHttpClientFactory` keyed/standard resilience
  integration (`AddStandardResilienceHandler`, `AddStandardHedgingHandler`),
  Polly v8 unified sync/async `ValueTask<T>` pipelines, `JsonSerializerContext`
  `TypeInfoResolverChain`.
- **`.NET 9+`**: Improved `SocketsHttpHandler` HTTP/2/3 pooling and metrics,
  refreshed diagnostics options validators.
- **`.NET 10+`**: `JsonSerializerOptions.AllowDuplicateProperties = false` for
  strict untrusted JSON response parsing (pair with `MaxDepth = 32` and
  source-generated contexts).
- **Excluded**: All post-`.NET 10` preview TFMs and APIs.

## 3. Client Library Selection Matrix

| Criterion | Typed `HttpClient` | `Refit` (source-gen) | `Flurl.Http` | `RestSharp` (v107+) |
| --- | --- | --- | --- | --- |
| Primary style | Imperative methods | Interface + attributes | Fluent URL builder | Fluent request builder |
| DI / `IHttpClientFactory` | Native | Native | `IFlurlClientCache` (no factory churn) | Wrap factory `HttpClient` |
| Native AOT safety | `[+]` High | `[+]` High (`ForGenerated` / `AddRefitGeneratedClient`) | `[-]` Low (JIT-oriented) | `[ ]` Configure explicit STJ context |
| Built-in auth | `DelegatingHandler` | `DelegatingHandler` | `DelegatingHandler` / `WithOAuthBearerToken` | Built-in authenticators (watch sync traps) |
| Serialization | Manual STJ `JsonTypeInfo<T>` | `SystemTextJsonContentSerializer` | Custom `ISerializer` or default STJ | `UseSystemTextJson` / XML |
| File uploads | `MultipartFormDataContent` + `StreamContent` | `[Multipart]` + `StreamPart` | `PostMultipartAsync` + `Stream` | `AddFile` |
| Cross-cutting hooks | `DelegatingHandler` | `DelegatingHandler` | `BeforeCall`/`AfterCall` + `AddMiddleware` | `Interceptor` base class |
| Test harness | `StubHttpMessageHandler` | `Refit.Testing` `StubHttp` | `HttpTest` (`AsyncLocal`) | Mock handler under `RestClient` |
| Recommendation | Default when full control needed | Default greenfield / AOT REST client | Retain only in existing non-AOT apps | Migrate legacy callers or harden v107+ |

## 4. Cross-Cutting C# Design Hygiene

- Default concrete client implementations, `DelegatingHandler`s, interceptors,
  and custom Polly strategies to **`internal sealed`**; expose `public`
  interfaces and DTO contracts only where required across assembly boundaries.
- Model DTOs and options as immutable types (`sealed record`,
  `readonly record struct`, `required init`, `IReadOnlyList<T>`).
- Zero unflagged `null!`, `default!`, or `!.` suppressions -- prefer explicit
  result unions (`IApiResponse<T>`, `Result<T, E>`, `Option<T>`) or clear
  exceptions on violated upstream contracts.
- Thread `CancellationToken` through every async client call; never call
  `.Result`, `.Wait()`, or parameterless `GetStringAsync` on hot paths.
- Use `HttpCompletionOption.ResponseHeadersRead` and bounded stream copies for
  large downloads instead of buffering `byte[]` or `string`.
