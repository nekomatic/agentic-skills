# 00. .NET 8 to .NET 10 Baseline & Compatibility Matrix

Reference baseline covering ASP.NET Core features, Native AOT compatibility,
and third-party endpoint trade-offs strictly across `.NET 8`, `.NET 9`, and
`.NET 10` (post-`.NET 10` previews excluded).

## 1. Platform Feature Matrix (.NET 8 / 9 / 10)

| Capability / API | .NET 8 | .NET 9 | .NET 10 | Notes |
| --- | --- | --- | --- | --- |
| `MapGroup` + `TypedResults` (`Results<...>`) | `[+]` | `[+]` | `[+]` | Core Minimal API surface |
| `IEndpointFilterFactory` | `[+]` | `[+]` | `[+]` | Resolve arg index at route-build time |
| `IAuthorizationRequirementData` | `[+]` | `[+]` | `[+]` | Typed declarative authZ attributes |
| `MapIdentityApi<TUser>` | `[+]` | `[+]` | `[+]` | Minimal SPA/mobile token backend |
| `IExceptionHandler` + `AddProblemDetails` | `[+]` | `[+]` | `[+]` | Ordered RFC 9457 error pipeline |
| `AddRateLimiter` / `AddOutputCache` / `AddRequestTimeouts` | `[+]` | `[+]` | `[+]` | Built-in resilience middleware |
| `AddRequestDecompression` | `[+]` | `[+]` | `[+]` | Keep `MaxRequestBodySize` active |
| `CreateSlimBuilder` + `RDG` + Config Binding Gen | `[+]` | `[+]` | `[+]` | Explicitly decide TLS termination |
| `Microsoft.AspNetCore.OpenApi` (`AddOpenApi`) | `[-]` | `[+]` | `[+]` | `.NET 10` defaults to OpenAPI 3.1 / v2 |
| `TypedResults.InternalServerError` | `[-]` | `[+]` | `[+]` | Avoid magic `500` integer literals |
| `MapStaticAssets` | `[-]` | `[+]` | `[+]` | Build-time fingerprinted/compressed assets |
| `AddValidation` + `[ValidatableType]` | `[-]` | `[-]` | `[+]` | Pair with `UnmappedMemberHandling.Disallow` |
| Automatic `Json+PipeReader` body parsing | `[-]` | `[-]` | `[+]` | Custom converters must check `HasValueSequence` |
| `ForwardedHeadersOptions.KnownIPNetworks` | `[-]` | `[-]` | `[+]` | Replaces obsolete `KnownNetworks` (`ASPDEPR005`) |
| `RedirectHttpResult.IsLocalUrl` | `[-]` | `[-]` | `[+]` | Blocks open-redirect bypasses |
| `IdentitySchemaVersions.Version3` WebAuthn passkeys | `[-]` | `[-]` | `[+]` | Requires EF Core schema migration |
| Handled-exception log suppression (`SuppressDiagnosticsCallback`) | `[-]` | `[-]` | `[+]` | Stops duplicate unhandled-error logs |
| Automatic idle memory-pool eviction | `[-]` | `[-]` | `[+]` | Releases idle `MemoryPool` slabs to OS |
| OpenAPI YAML endpoint (`/openapi/{doc}.yaml`) | `[-]` | `[-]` | `[+]` | Gate to Dev or auth policy |

## 2. Native AOT Compatibility Matrix

| Layer | AOT Ready `[+]` | Conditional `[ ]` | Avoid Under AOT `[-]` |
| --- | --- | --- | --- |
| Host Builder | `WebApplication.CreateSlimBuilder` | `CreateBuilder` (heavier trim) | Reflection plugin hosts |
| Endpoints | Minimal APIs + RDG, `Immediate.Apis`, `FastEndpoints` (`DiscoveredTypes.All`) | `Wolverine.Http` (strict static codegen) | MVC Controllers, `Carter` (`DependencyContext`) |
| Serialization | `System.Text.Json` + `JsonSerializerContext` | Custom `JsonConverter` (`HasValueSequence`) | `Newtonsoft.Json`, reflection STJ |
| Validation | `.NET 10` `AddValidation`, `[OptionsValidator]`, `FastEndpoints` validators | Custom `IEndpointFilterFactory` | Reflection `ModelState` / `ValidateDataAnnotations` |
| OpenAPI | Build-time `Microsoft.Extensions.ApiDescription.Server` | Runtime `AddOpenApi` (Dev only) | Swashbuckle runtime reflection in prod AOT |
| Mapping | `Riok.Mapperly` (compile-time) | Manual static extension mappers | `AutoMapper` (reflection/commercial) |
| Dispatch | `martinothamar/Mediator` (`IsAotCompatible=true`) | Direct service injection | Reflection `MediatR` |
| DI | Built-in `IServiceCollection`, `Pure.DI` | Keyed DI (`ValidateOnBuild=true`) | `Scrutor.Scan` (`assembly.GetTypes`) |
| Data Access | `Dapper.AOT`, raw `Npgsql` / `SqlClient` | SQLite/ADO.NET | Production EF Core under `PublishAot` |
| Reverse Proxy | YARP `IHttpForwarder` / `LoadFromConfig` (verify RID publish) | Custom `HttpTransformer` | Reflection-driven dynamic proxy plugins |

## 3. Third-Party Endpoint Framework Trade-Offs

| Option | Sweet Spot | Avoid When | AOT | License | Package Pin Guidance |
| --- | --- | --- | --- | --- | --- |
| Minimal APIs + `MapGroup` | Default (`< 25`--`30` endpoints), lowest lock-in, `.NET 10` `AddValidation` | Strict 1-class-per-endpoint mandated across 100+ routes | `[+]` | MIT (BCL) | Matches TFM (`8`/`9`/`10`) |
| `Immediate.Apis` | `30+` endpoints wanting zero-reflection REPR + compile-time analyzers | Teams wanting only vanilla Microsoft docs | `[+]` | MIT | Stable `net8.0--net10.0` |
| `FastEndpoints` | `30+` endpoints wanting built-in FluentValidation, processors, jobs, idempotency | Tiny services where extra surface adds weight | `[+]` | MIT | Stable `net8.0--net10.0` |
| `WolverineFx.Http` | Services already running Wolverine durable messaging, Marten, or outbox | Strict single-file AOT or teams preferring explicit wiring | `[ ]` | MIT | Stable `net8.0--net10.0` |
| `Carter` | Maintaining existing `.NET 8--10` JIT Carter services | Greenfield `.NET 10` or Native AOT (`DependencyContext` scan) | `[-]` | MIT | Pin strictly `8.x--10.x` |
| MVC Controllers | Large legacy suites, OData, complex MVC formatters (`WebApiContrib`) | Ultra-lean Native AOT microservices | `[-]` | MIT (BCL) | Matches TFM (`8`/`9`/`10`) |

## 4. Compatibility Decision Checklist

- `[ ]` Project `TargetFramework` is pinned to `net8.0`, `net9.0`, or `net10.0` (no post-`.NET 10` previews).
- `[ ]` `.NET 10`-only APIs (`AddValidation`, `KnownIPNetworks`, passkeys) are guarded or avoided on `net8.0`/`net9.0` targets.
- `[ ]` `Carter` (if kept) is pinned to `8.x--10.x` and excluded from Native AOT projects.
- `[ ]` License compliance checked for mappers, mediators, and endpoint packages (prefer MIT / Apache-2.0).
