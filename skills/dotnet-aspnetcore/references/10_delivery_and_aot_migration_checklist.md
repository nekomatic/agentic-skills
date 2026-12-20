# 10. Delivery & Native AOT Migration Checklist (.NET 8--10)

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback](#phase-6-sign-off--rollback)

## Phase 1: Discover

- `[ ]` Confirm TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` targets or APIs).
- `[ ]` Map all three pipeline boundaries: `RequestDelegate`, `ConnectionDelegate`, and `PipeReader`/`PipeWriter`.
- `[ ]` Record existing middleware sequence (`UseForwardedHeaders`, `UseCors`, `UseAuthentication`, `UseAuthorization`, `UseAntiforgery`, `UseRateLimiter`, `UseOutputCache`).
- `[ ]` Flag `.NET 10` obsoletions: `KnownNetworks` (`ASPDEPR005`) and custom `JsonConverter`s assuming contiguous `ValueSpan`.
- `[ ]` Inventory captive scoped deps, static mutable middleware fields, sync `ReadToEnd`, `HttpContext` captures, and unawaited `Task.Run`.
- `[ ]` Audit every `MapGroup` for missing `.RequireAuthorization` or `FallbackPolicy`.
- `[ ]` Inventory Native AOT blockers: `Scrutor.Scan`, `Carter`, `AutoMapper`, reflection `MediatR`, `Newtonsoft.Json`, MVC Controllers, and EF Core.
- `[ ]` Verify licenses (MIT / Apache-2.0) for third-party endpoint, mapper, and mediator packages.

## Phase 2: Plan

- `[ ]` Record approval if route contracts, global `UnmappedMemberHandling.Disallow`, REPR frameworks, or `InvariantGlobalization` are changing.
- `[ ]` Document exact canonical middleware sequence (never rely on implicit insertion when CORS/caching/rate limiting exist).
- `[ ]` Record exact ingress proxy CIDRs (`KnownIPNetworks`) and `ForwardLimit`.
- `[ ]` Select validation strategy (`.NET 10` `AddValidation` + `[ValidatableType]` or `IEndpointFilterFactory`).
- `[ ]` Select versioning strategy (`Asp.Versioning.Http`, `AssumeDefaultVersionWhenUnspecified = false`, `ReportApiVersions = true`).
- `[ ]` Select error strategy (`AddProblemDetails` + ordered `IExceptionHandler` + W3C `traceId`).
- `[ ]` Decide JIT vs. Native AOT explicitly (stay JIT if EF Core-heavy; otherwise `CreateSlimBuilder` + RDG + `JsonSerializerContext`).
- `[ ]` Record rollback image/tag, branch, and abort thresholds before editing code.

## Phase 3: Implement

- `[ ]` Configure `ForwardedHeadersOptions` with `KnownIPNetworks` (`System.Net.IPNetwork.Parse(...)`) and exact `ForwardLimit`.
- `[ ]` Convert scoped middleware to factory-activated `IMiddleware` reading `IOptions<T>`.
- `[ ]` Move post-`next` header/status writes to `Response.OnStarting` or guard with `!context.Response.HasStarted`.
- `[ ]` Keep Kestrel `MaxRequestBodySize` active with `AddRequestDecompression`; map `InvalidDataException`/`InvalidOperationException` to `400`.
- `[ ]` Convert endpoints to `MapGroup`, `.RequireAuthorization`, `.RequireRateLimiting`, `static` handlers, and `Results<...>` unions.
- `[ ]` Clamp `pageSize <= 100` and cap batch `ids[] <= 100`.
- `[ ]` Use `AddEndpointFilterFactory` parameter lookup and structured logging templates.
- `[ ]` Null `ProblemDetails.Detail` outside Development; attach real `Activity.Current?.Id ?? TraceIdentifier`.
- `[ ]` Replace sync reads with `DeserializeAsync`/`PipeReader`; move background jobs to bounded `Channel` + `IServiceScopeFactory`.
- `[ ]` Register every request, response, SSE, `ProblemDetails`, and `HttpValidationProblemDetails` type in `JsonSerializerContext`.

## Phase 4: Verify

- `[ ]` Build cleanly on target `net8.0`/`net9.0`/`net10.0` with zero `ASPDEPR005`, `RDG*`, `IL2026`, `IL3050`, or `IL2070` warnings.
- `[ ]` Run `WebApplicationFactory` (`AllowAutoRedirect = false`) verifying `401`, IDOR `403`/`404`, and `400` validation paths.
- `[ ]` Test `[ValidatableType]`, nullable value types, cross-assembly DTOs, and unmapped JSON properties.
- `[ ]` Test malformed/oversized compressed requests return `400` without crashing.
- `[ ]` Confirm `ValidateScopes = true` and `ValidateOnBuild = true` pass.
- `[ ]` Verify CORS preflight `OPTIONS` and trusted vs. untrusted `X-Forwarded-For`/`X-Forwarded-Proto`.
- `[ ]` If AOT enabled, publish for target RID (`dotnet publish -c Release -r <rid>`) and smoke-test `200` and `400` responses against the real binary.

## Phase 5: Hardening

- `[ ]` Confirm zero unflagged `null!`/`default!`/`!.`, `internal sealed` defaults, and immutable DTOs.
- `[ ]` Confirm `MapOpenApi`, Swagger UI, and Scalar UI are gated to `IsDevelopment()` or authorization policies.
- `[ ]` Confirm `CreateSlimBuilder` hosts configure explicit TLS or verified ingress termination.
- `[ ]` Confirm `<InvariantGlobalization>true</InvariantGlobalization>` is enabled only when zero locale-sensitive needs exist.
- `[ ]` Confirm zero `[DisableRequestSizeLimit]` attributes on public or compressed routes.
- `[ ]` Confirm zero `UseDeveloperExceptionPage` calls exposed outside Development.

## Phase 6: Sign-Off & Rollback

- `[ ]` Verify previous working image tag / rollback command in deployment manifest.
- `[ ]` Configure alerts for sudden `400`/`401`/`403`/`5xx` spikes, CORS failures, and redirect loops.
- `[ ]` Document changed files, verified TFM, warning count (`0`), unresolved waivers, and rollback steps.
