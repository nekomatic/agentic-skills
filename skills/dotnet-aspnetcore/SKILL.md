---
name: dotnet-aspnetcore
description: >-
  Build, configure, harden, test, and migrate ASP.NET Core web APIs, middleware
  pipelines, Native AOT services, file streaming, endpoint authorization, and
  reverse proxies on .NET 8, .NET 9, and .NET 10. USE FOR: Minimal APIs,
  MapGroup, TypedResults, .NET 10 AddValidation, OpenAPI 3.1, ApiVersioning,
  middleware ordering, ForwardedHeaders KnownIPNetworks, ProblemDetails,
  IExceptionHandler, rate limiting, output caching, decompression, MultipartReader
  and PipeReader uploads, CreateSlimBuilder, RDG and JsonSerializerContext,
  MapIdentityApi, IAuthorizationRequirementData, YARP BFF forwarding,
  FastEndpoints, Carter, Wolverine HTTP, Immediate.Apis, and
  WebApplicationFactory testing. DO NOT USE FOR: post-.NET 10 previews, Blazor
  UI components, EF Core query tuning, standalone Identity Provider or DPoP
  cryptography, or non-.NET web frameworks.
license: MIT
metadata:
  style: tech
  domain: aspnetcore
  target-tfm: net8.0-net10.0
---

# ASP.NET Core Collective Engineering Reference (.NET 8--10)

This skill consolidates the ASP.NET Core API, middleware, Native AOT, streaming
I/O, endpoint authorization, reverse-proxy, and endpoint-framework knowledge
needed to build, harden, test, and migrate production web services on `.NET 8`,
`.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs.
- **Deprecated APIs to replace**: On `.NET 10`, replace
  `ForwardedHeadersOptions.KnownNetworks` (`ASPDEPR005`) with
  `KnownIPNetworks` using `System.Net.IPNetwork`.
- **Version-gated platform APIs**:
  - `MapIdentityApi` and `IAuthorizationRequirementData`: `.NET 8+`.
  - `Microsoft.AspNetCore.OpenApi` (`AddOpenApi` / `MapOpenApi`),
    `TypedResults.InternalServerError`, and `MapStaticAssets`: `.NET 9+`.
  - `AddValidation`, `[ValidatableType]`, automatic `Json+PipeReader`,
    `RedirectHttpResult.IsLocalUrl`, `IdentitySchemaVersions.Version3` passkeys,
    OpenAPI 3.1 (`Microsoft.OpenApi` v2), handled-exception log suppression
    (`SuppressDiagnosticsCallback`), and idle memory-pool eviction: `.NET 10+`.
- **Pinned third-party package lines**:
  - `Carter`: pin strictly to `8.x`, `9.x`, or `10.x` matching the host TFM
    (JIT-only; reflection scanning breaks Native AOT).
  - `Asp.Versioning.Http`, `FastEndpoints`, `Immediate.Apis`,
    `WolverineFx.Http`, `Yarp.ReverseProxy`, `Mediator`, `Riok.Mapperly`: pin
    stable MIT/Apache-2.0 releases compatible with `net8.0`--`net10.0`.
- **C# design hygiene**: Default concrete app types (`*Endpoint`, `*Handler`,
  `*Middleware`, `*Validator`, `*Service`) to `internal sealed`. Avoid unflagged
  `null!`, `default!`, and `!.` suppressions. Use immutable DTOs
  (`sealed record`, `readonly record struct`, `required init`), explicit
  `CancellationToken` propagation, and zero-copy `PipeReader` / `ReadOnlySpan`
  parsing on hot paths.

Read [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md)
for the complete version matrix, Native AOT compatibility table, and endpoint
framework trade-offs.

## How to Use This Skill

1. Confirm the project TFM (`net8.0`, `net9.0`, or `net10.0`), hosting model
   (JIT vs. Native AOT), and TLS termination boundary before selecting APIs.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before completing any ASP.NET Core change or PR review, walk the
   **Pre-Flight Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **Three distinct hosting pipelines exist.** HTTP policy runs on
   `RequestDelegate` (`IMiddleware`); L4/TLS/protocol framing runs on Kestrel
   `ConnectionDelegate`; zero-copy streaming bytes run on `PipeReader` /
   `PipeWriter`. Put work in the matching layer.
2. **Middleware order is a security contract.** Run `UseForwardedHeaders` first,
   then `UseExceptionHandler`, `UseHsts` (non-Dev), `UseRouting`, `UseCors`,
   `UseAuthentication`, `UseAuthorization`, `UseAntiforgery`, `UseRateLimiter`,
   `UseRequestTimeouts`, `UseOutputCache`, `UseRequestDecompression`, and
   endpoints. Reversing `UseRouting`, `UseCors`, or `UseAuthentication` silently
   breaks policies or poisons caches.
3. **Fail closed at group and proxy boundaries.** Apply `.RequireAuthorization`
   on every mutating `MapGroup` and configure a restrictive
   `AuthorizationOptions.FallbackPolicy` (explicitly opt out with
   `.AllowAnonymous`). On YARP, scrub inbound identity headers and allowlist
   destination origins.
4. **Scoped state never enters singletons.** Convention middleware constructors
   are singletons -- use factory-activated `IMiddleware` (or `InvokeAsync`
   parameter injection) for scoped dependencies, never store mutable config in
   `static` fields, and never capture `HttpContext` across `Task.Run`.
5. **Typed contracts replace runtime guesswork.** Prefer `static` Minimal API
   handlers with `Results<...>` unions, `.NET 10` `AddValidation` +
   `JsonUnmappedMemberHandling.Disallow`, and `AddEndpointFilterFactory`
   parameter lookup over untyped `IResult`, exception-driven `400`s, or
   positional `GetArgument<T>(0)`.
6. **Stream and bound every untrusted byte.** Keep `MaxRequestBodySize`,
   `FormOptions`, pagination (`<= 100`), and batch `ids[]` caps active. Stream
   large uploads via `MultipartReader` or `PipeReader` into bounded `Channel`
   queues drained via `IServiceScopeFactory.CreateAsyncScope`.
7. **Native AOT is all-or-nothing compile-time hygiene.** Use
   `CreateSlimBuilder` (with explicit TLS decision), Request Delegate Generator
   (`RDG`), `EnableConfigurationBindingGenerator`, and `JsonSerializerContext`.
   Treat `IL2026`, `IL3050`, and `IL2070` as errors -- never hide them behind
   `[UnconditionalSuppressMessage]`.

## Capability Index

References are grouped by category prefix (`00_` baseline through `10_`
architecture/diagnostics). Start with one file; load a companion only when a
task crosses boundaries.

### Baseline & Core Host (`00_`--`01_`)
- [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md): `.NET 8/9/10` feature matrix, Native AOT compatibility table, package pins, and endpoint framework trade-offs.
- [01_core_hosting_and_di.md](references/01_core_hosting_and_di.md): Three hosting pipelines, `WebApplication` lifecycle, `ValidateScopes`/`ValidateOnBuild`, `IServiceScopeFactory`, `DelegatingHandler` symmetry, and `Pure.DI`.
- [01_core_configuration_and_options.md](references/01_core_configuration_and_options.md): `IOptions`, `IOptionsSnapshot`, `IOptionsMonitor`, `ValidateOnStart`, `[OptionsValidator]`, config binding source gen, and keyed DI.

### Minimal APIs, Validation, Versioning & OpenAPI (`02_`)
- [02_minimal_apis_routing_and_groups.md](references/02_minimal_apis_routing_and_groups.md): `MapGroup`, `static` handlers, route constraints, `LinkGenerator.GetPathByName`, pagination clamping, batch caps, and `IParsable`.
- [02_minimal_apis_typed_results_and_filters.md](references/02_minimal_apis_typed_results_and_filters.md): `Results<...>` unions, `TypedResults.InternalServerError`, unit testing, `AddEndpointFilterFactory` lookup, and structured logging.
- [02_minimal_apis_net10_validation.md](references/02_minimal_apis_net10_validation.md): `.NET 10` `AddValidation`, `[ValidatableType]`, `JsonUnmappedMemberHandling.Disallow`, nested forms, and cross-assembly tests.
- [02_minimal_apis_versioning_and_openapi.md](references/02_minimal_apis_versioning_and_openapi.md): `Asp.Versioning.Http`, OpenAPI 3.1, DI `IOpenApiDocumentTransformer`, YAML endpoint, build-time specs, Swashbuckle/NSwag/Scalar, and dev/auth gating.

### Middleware Pipelines & Resilience (`03_`)
- [03_middleware_order_and_forwarded_headers.md](references/03_middleware_order_and_forwarded_headers.md): Canonical sequence, `.NET 10` `KnownIPNetworks` (`ASPDEPR005`), `ForwardLimit`, `IMiddleware` vs. convention, `UseWhen`/`MapWhen`/`.ShortCircuit`.
- [03_middleware_rate_limiting_and_timeouts.md](references/03_middleware_rate_limiting_and_timeouts.md): Rate limiter policies, `AddRequestTimeouts`, `CancellationToken` forwarding, and ReDoS-safe `RewriteOptions`.
- [03_middleware_output_cache_and_compression.md](references/03_middleware_output_cache_and_compression.md): Output cache policies/eviction, `AddRequestDecompression` zip-bomb defense, BREACH-safe response compression, and trailing headers.
- [03_middleware_exception_handler_and_problemdetails.md](references/03_middleware_exception_handler_and_problemdetails.md): RFC 9457 `AddProblemDetails`, W3C `traceId`, stripping `Detail`, ordered `IExceptionHandler`, and `UseStatusCodePages`.

### Data Shapes, Uploads, Streaming & Conneg (`04_`)
- [04_data_shapes_uploads_and_streaming.md](references/04_data_shapes_uploads_and_streaming.md): `IFormFile`, `MultipartReader`, `PipeReader` to bounded `Channel`, `Results.Stream`, Range downloads, antiforgery, `RedirectHttpResult.IsLocalUrl`, `QueryHelpers`, `IFileProvider`, and XXE-safe XML.
- [04_content_negotiation_and_webapicontrib.md](references/04_content_negotiation_and_webapicontrib.md): `ReturnHttpNotAcceptable`, `RespectBrowserAcceptHeader`, `[FormatFilter]`, CSV/MessagePack/Protobuf formatters, and `Accept` header tests.

### Native AOT (`05_`)
- [05_native_aot_slimbuilder_and_rdg.md](references/05_native_aot_slimbuilder_and_rdg.md): `CreateSlimBuilder`, TLS decision, `RDG001`--`RDG013`, `JsonSerializerContext` edges, `HasValueSequence`, `InvariantGlobalization`, pool eviction, and zero-reflection triad.

### Identity & Endpoint Authorization (`06_`)
- [06_identity_and_endpoint_authz.md](references/06_identity_and_endpoint_authz.md): `RequireAuthorization`, `IAuthorizationRequirementData`, `AddIdentityCore`, `MapIdentityApi`, `.NET 10` WebAuthn passkeys, and `__Host-` cookie + OIDC redirects.

### Reverse Proxy & BFF (`07_`)
- [07_reverse_proxy_yarp_and_bff.md](references/07_reverse_proxy_yarp_and_bff.md): YARP config/code routing, health checks, session affinity, `IHttpForwarder` / `MapForwarder`, transforms, BFF token forwarding, SSRF defense, metrics, K8s ingress, and HTTP.sys delegation.
- [07_reverse_proxy_ocelot.md](references/07_reverse_proxy_ocelot.md): `Ocelot` JSON routing, JWT claim gates, rate limiting, `IDefinedAggregator`, Consul service discovery, and `YARP` trade-offs.

### Third-Party Endpoint Frameworks (`08_`)
- [08_frameworks_fastendpoints.md](references/08_frameworks_fastendpoints.md): REPR slices, FluentValidation, multi-source binding, `DiscoveredTypes.All`, SSE AOT context, `JobQueues`, `FinancialIdempotency`, and silent-failure checks.
- [08_frameworks_carter.md](references/08_frameworks_carter.md): `8.x--10.x` pin, parameterless `ICarterModule`, `IResponseNegotiator`, `DependencyContext` AOT trap, and `MapGroup` migration.
- [08_frameworks_wolverine_http.md](references/08_frameworks_wolverine_http.md): `[WolverineGet/Post]`, `RequireAuthorizeOnAll`, compound `LoadAsync`, `[ConditionalRequest]` ETag, outbox tuples, `JsonPatch` allowlist, and `TypeLoadMode.Static`.
- [08_frameworks_immediate_apis.md](references/08_frameworks_immediate_apis.md): `[Handler]`, `[MapGet/Post/Put]`, `TransformResult`, analyzers, Scalar Dev UI, and source-gen `Mediator` / `Mapperly` pairing.

### Testing, Style & Anti-Patterns (`09_`)
- [09_testing_webapplicationfactory.md](references/09_testing_webapplicationfactory.md): `WebApplicationFactory`, deterministic test auth, `AllowAutoRedirect = false`, `FakeTimeProvider`, and IDOR/validation/proxy tests.
- [09_style_and_antipatterns.md](references/09_style_and_antipatterns.md): Normative RFC 2119 rules, positive replacements, and minimal Bad-to-Good hardening diffs.

### Architecture, Migration & Diagnostics (`10_`)
- [10_architecture_decisions_and_diagnostics.md](references/10_architecture_decisions_and_diagnostics.md): Endpoint/middleware ADR matrix, ADR template, and diagnostic quick reference (`ASPDEPR005`, `ASP00xx`, `RDG001`--`RDG013`, `IL2026`/`IL3050`/`IL2070`).
- [10_delivery_and_aot_migration_checklist.md](references/10_delivery_and_aot_migration_checklist.md): Six-phase delivery and Native AOT migration checklist with approval gates and rollback checks.
- [10_common_task_playbooks.md](references/10_common_task_playbooks.md): End-to-end decision sketches for common ASP.NET Core engineering tasks.

## Bundled Examples

- [examples/README.md](examples/README.md): Index of six original `.NET 8--10` feature skeletons:
  - `minimal_api_versioned_aot/` -- `CreateSlimBuilder`, `MapGroup`, `TypedResults`, `.NET 10` `AddValidation`, `JsonSerializerContext`.
  - `middleware_pipeline_hardened/` -- Canonical order, `KnownIPNetworks`, `IMiddleware`, `IExceptionHandler`, rate limiting.
  - `streaming_file_upload/` -- Bounded `MultipartReader`, `PipeReader` to `Channel`, antiforgery.
  - `yarp_bff_proxy/` -- YARP `MapForwarder`, scrubbing/token transform, health probe config.
  - `webapplicationfactory_integration/` -- Authenticated `WebApplicationFactory` with `FakeTimeProvider`.
  - `fastendpoints_repr_slice/` -- REPR slice, `Validator`, `SerializerContext`.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (no post-`.NET 10` previews).
- [ ] `UseForwardedHeaders` runs first using `KnownIPNetworks` (zero `ASPDEPR005`) with explicit proxy CIDRs and `ForwardLimit`.
- [ ] Middleware sequence matches: `Routing -> Cors -> AuthN -> AuthZ -> Antiforgery -> RateLimiter -> Timeouts -> OutputCache -> Decompression -> Endpoints`.
- [ ] Every mutating route group declares `.RequireAuthorization` (or inherits fail-closed `FallbackPolicy`).
- [ ] Handlers are `static` (or `internal sealed` slices), accept `CancellationToken`, clamp `pageSize`/`ids[]`, and return `Results<...>` unions.
- [ ] `MapOpenApi` / Swagger UI / Scalar UI are restricted to `IsDevelopment` or explicit authorization policies.
- [ ] `ProblemDetails` populates `traceId` from `Activity.Current?.Id ?? TraceIdentifier` and strips `Detail` outside Development.
- [ ] Scoped middleware implements `IMiddleware`; post-`next` header/status writes check `!Response.HasStarted` (or use `Response.OnStarting`).
- [ ] File uploads enforce Kestrel/form byte ceilings, use `Path.GetRandomFileName` outside `wwwroot`, and prohibit DTDs in XML readers.
- [ ] Native AOT builds pass with zero `RDG*`, `IL2026`, `IL3050`, or `IL2070` warnings and zero `[UnconditionalSuppressMessage]` workarounds.
- [ ] `WebApplicationFactory` tests disable `AllowAutoRedirect` and verify `401`, `403`/`404` IDOR, `400` validation, and proxy-header behavior.
- [ ] All code adheres to `internal sealed` defaults, immutable DTOs, and zero unflagged `null!`/`default!`/`!.`.
