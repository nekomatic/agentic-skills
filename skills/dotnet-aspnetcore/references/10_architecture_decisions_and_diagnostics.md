# 10. Architecture Decisions & Runtime Diagnostics (.NET 8--10)

Use the decision matrices when selecting an endpoint style or hosting model,
record choices in a concise ADR, and consult the diagnostic table when triaging
compiler or runtime errors.

## 1. Application Model & Framework ADR Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Note |
| --- | --- | --- | --- | --- |
| Minimal APIs + `MapGroup` + `AddValidation` | `< 25--30` endpoints, greenfield, low lock-in, Native AOT | Strict 1-class-per-endpoint required across 100+ routes | Ad-hoc layout without folder conventions | First-class `.NET 10`, RDG/AOT ready |
| `Immediate.Apis` | `30+` endpoints needing zero-reflection REPR + analyzers | Teams needing only vanilla ASP.NET docs | Extra generator convention | MIT, strong AOT fit |
| `FastEndpoints` | `30+` endpoints needing built-in FluentValidation, processors, jobs, idempotency | Tiny services where extra surface adds bloat | Larger framework surface | MIT, AOT via `DiscoveredTypes.All` |
| `WolverineFx.Http` | Service already runs Wolverine durable messaging / outbox | Strict single-file AOT or dislike of implicit method names | Onboarding friction (`Load`, `Validate`) | Use `TypeLoadMode.Static` in prod |
| `Carter` (`8.x--10.x` pinned) | Maintaining existing JIT Carter apps | Greenfield `.NET 10` or Native AOT | `DependencyContext` reflection breaks trimming | Pin strictly `<= 10.x` |
| MVC Controllers | Large legacy suites, OData, complex MVC formatters | Ultra-lean Native AOT microservices | Higher allocation footprint vs. Minimal APIs | Supported `.NET 8/9/10` |

## 2. Middleware, Culture & DI ADR Matrix

| Option | Apply When | Do NOT Apply When | Key Risk |
| --- | --- | --- | --- |
| Convention Middleware | Stateless, singleton-only deps, non-strict AOT | Scoped deps in ctor or branching around auth | Captive dependency crash |
| Factory `IMiddleware` | Needs scoped DI services per request | Forgot to register middleware type in DI | `InvalidOperationException` at runtime |
| `InvariantGlobalization = true` | Headless internal APIs using ASCII/invariant formats | Localized currencies, dates, or collation | Silent locale bugs / Turkish-I |
| `Pure.DI` | Extreme cold-start / strict AOT wanting compile-time DI | Heavy third-party dynamic `IServiceCollection` usage | Higher setup complexity |

## 3. Minimal ADR Template

```markdown
# ADR-NNN: <Short Title>
- **Status**: Proposed | Accepted | Superseded
- **Target TFM**: net8.0 | net9.0 | net10.0
- **Hosting Mode**: JIT | Native AOT (TLS: Kestrel | Trusted Ingress)

## Decision & Rationale
<Chosen option from matrix and why.>

## Rejected Alternatives & Anti-Patterns
- <Option rejected and specific risk (e.g., Carter under PublishAot).>

## Consequences & Verification
- <Required CI checks, rollback trigger, and smoke test.>
```

## 4. Common Build & Runtime Diagnostics Quick Reference

| Diagnostic / Symptom | Likely Cause | Fix |
| --- | --- | --- |
| `ASPDEPR005` | Obsolete `ForwardedHeadersOptions.KnownNetworks` on `.NET 10` | Replace with `KnownIPNetworks` + `System.Net.IPNetwork.Parse(...)` |
| `ASP0000` | Calling `BuildServiceProvider` from app code | Inject dependencies cleanly via DI instead of manual containers |
| `ASP0014` | Suggests top-level route registrations (`app.Map*`) | Replace `UseEndpoints` with top-level `Map*` calls |
| `ASP0016` | Returning a value from `RequestDelegate` | Write directly to `HttpContext.Response` or return `IResult` on Minimal API |
| `ASP0018` | Unused route parameter in Minimal API handler | Remove unused `{param}` or bind it explicitly |
| `ASP0019` | Using `IHeaderDictionary.Add` (throws on duplicate key) | Use indexer (`Headers["X-Name"] = val`) or `Headers.Append` |
| `ASP0022` / `ASP0023` | Duplicate or conflicting route pattern | Disambiguate route template, verb, or constraint |
| `ASP0024` | Multiple `[FromBody]` parameters on one handler | Combine into one request `sealed record` |
| `ASP0025` | `AddAuthorizationBuilder` pattern improvement | Chain policies on `AddAuthorizationBuilder()` |
| `RDG001`--`RDG003` | Non-static lambda or dynamic parameter in RDG | Use concrete `static` handler methods with explicit types |
| `RDG004`--`RDG006` | Custom binder missing `BindAsync` / `IParsable<T>` | Add static `TryParse` or `BindAsync` |
| `RDG010`--`RDG013` | Anonymous object or unsupported generic return type | Return named `sealed record` listed in `JsonSerializerContext` |
| `IL2026` / `IL3050` / `IL2070` | Reflection or dynamic code breaking trim / Native AOT | Replace with source generators (`STJ`, `Mapperly`, `Mediator`, `Immediate.Apis`) |
| `401` on valid JWT | `UseAuthorization` before `UseAuthentication`, or wrong claim mapping | Fix middleware order; set `MapInboundClaims = false` and claim types |
| `302` HTML instead of `401` | Cookie auth redirects `/api` calls | Return `401`/`403` in `OnRedirectToLogin`/`OnRedirectToAccessDenied` |
| `InvalidOperationException: Response already started` | Post-`next` header/status mutation | Move into `Response.OnStarting` or guard with `!Response.HasStarted` |
| `Cannot consume scoped service from singleton` | Scoped `DbContext` injected in convention middleware ctor | Implement `IMiddleware` and register `AddScoped<T>()` |
| `MissingMetadataException` in prod AOT | Suppressed `IL2026`/`IL3050` or missing `[JsonSerializable]` | Register DTO + `ProblemDetails` in `JsonSerializerContext`; remove suppressions |
