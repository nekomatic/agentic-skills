# Examples

Curated, original `.NET 8--10` (MIT) source skeletons showing how the patterns
in `references/` wire together. Each folder contains a focused subset of C#
source files rather than a buildable `.csproj` solution. Generated source,
package restores, and host entrypoints are intentionally omitted.

> **Static-only note**: These files are illustrative reference skeletons. Do
> not claim compilation or runtime execution without placing them in a
> `.NET 8/9/10` project with matching NuGet packages (`Microsoft.Extensions.Http`,
> `Microsoft.Extensions.Http.Diagnostics`, `Microsoft.Extensions.Http.Resilience`,
> `Polly.Core`, `Polly.Extensions`, `Refit.HttpClientFactory`) and running a
> build/test pass.

> **License note**: The `polly_v8_hedging_circuitbreaker/` example uses public
> Polly v8 APIs. `App-vNext/Polly` is licensed under **BSD-3-Clause**; preserve
> upstream notices when distributing Polly-derived code.

| Folder | Pairs with reference | Key patterns demonstrated |
| --- | --- | --- |
| `sockets_typed_resilient_client/` | `references/01_httpclientfactory_and_lifetimes.md`, `references/02_delegating_handlers_logging_and_telemetry.md` | Fresh `SocketsHttpHandler`, `PooledConnectionLifetime`, `RemoveAllLoggers` + `AddExtendedHttpClientLogging`, outer retry -> inner HTTPS bearer handler, `DeprecationWarningHandler`, bounded batch & `ResponseHeadersRead` streaming |
| `polly_v8_hedging_circuitbreaker/` | `references/03_polly_v8_and_standard_resilience.md` | Named Polly v8 pipeline, `TimeProvider`-clamped `Retry-After`, circuit breaker, concurrency limiter, idempotent hedging, non-prod Simmy chaos gate, custom proactive timing strategy |
| `refit_bearer_aot_client/` | `references/04_refit_declarative_aot_clients.md` | Source-generated `AddRefitGeneratedClient<T>`, cloned `JsonSerializerOptions` + `JsonSerializerContext`, `IApiResponse<T>` error discrimination, safe `ExceptionFactory`, bounded continuation paging, `RefitMetricsTagsHandler` |

All concrete types default to `internal sealed` (with `public` reserved for
exported API contracts and DTOs), avoid `null!`/`default!`/`!.`, use immutable
`sealed record` DTOs, and propagate explicit `CancellationToken` values.
