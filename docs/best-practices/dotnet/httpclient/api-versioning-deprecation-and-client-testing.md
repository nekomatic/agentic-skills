# API Versioning, Deprecation & C# Client Testing (<= .NET 10)

- **Domain**: `httpclient`
- **Target Scope**: API versioning lifecycle, RFC 8594 `Sunset` headers, client-side deprecation telemetry, `WebApplicationFactory<Program>`, `Testcontainers`, `FakeTimeProvider`, `Refit` `IApiResponse<T>`, and chaos testing on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+`)
- **Side**: Server + C# Client Pair & Automated Test Harnesses
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-001/01`, `INV-002/03`, `INV-003/03`, `INV-005/01`, `INV-005/04`

## 1. Context & When to Apply

Apply this guide when evolving versioned HTTP APIs safely without surprising C# consumers, retiring deprecated endpoints on schedule, building deterministic unit and integration tests for ASP.NET Core endpoints and typed `HttpClient` adapters, and validating resilience pipelines under controlled fault injection.

**Version & Licensing Notes**:
- All patterns target `.NET 8`--`.NET 10`. `FakeTimeProvider` lives in `Microsoft.Extensions.TimeProvider.Testing` (MIT, `dotnet/extensions`). `Testcontainers` (MIT) is referenced for external consumer projects; **never** run Docker/Testcontainers inside this research repository.
- Upstream `net11.0` targets in `dotnet/eShop`, `reactiveui/refit`, and `App-vNext/Polly` are excluded. `Polly.Simmy` is BSD-3-Clause; `Asp.Versioning.Http` and `Refit` are MIT.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `Asp.Versioning.Http` + RFC 8594 `Sunset` & `Link` Headers | Ops, Maintainability, Security | `eShop` `CatalogApi.cs`, `INV-005/04` P09 (`INV-001/01` P01) |
| BP-02 | `[+]` | C# Client `DeprecationWarningHandler` (Path-Only Logging) | Ops, Security (No Query Leak) | `INV-005/04` P09 |
| BP-03 | `[+]` | `WebApplicationFactory<Program>` + `DelegatingHandler` + `EphemeralDataProtectionProvider` | Correctness, Concurrency (Parallel Safe) | `TodoApp` `TodoApplication.cs`, `Testcontainers` (`INV-001/01` P08, `INV-005/04` P05) |
| BP-04 | `[+]` | Deterministic Testing via `FakeTimeProvider` & `StubHttpMessageHandler` | Correctness, Performance, Security | `dotnet/extensions` `FakeTimeProvider.cs`, `CleanArchitecture` (`INV-005/01` P07, `INV-005/04` P06) |
| BP-05 | `[+]` | `Refit` `IApiResponse<T>` Error Discrimination & Response Disposal | Correctness, Performance (No Leaks) | `Refit` `Responses.cs` L77-L79/L115-L141 (`INV-002/03` P07) |
| CP-01 | `[ ]` | `Testcontainers` Real DB vs. SQLite In-Memory in `WebApplicationFactory` | Fidelity vs. CI Speed/Docker | `TodoApp` `TodoApplication.cs`, `Testcontainers` `WeatherForecastTest.cs` (`INV-001/01` P08, `INV-005/04` P05) |
| CP-02 | `[ ]` | `Polly.Simmy` Chaos Injection (Gated to Non-Prod / Feature Flags) | Ops/Resilience vs. Self-DoS | `Polly` `samples/Chaos/Program.cs` (`INV-002/03` P10) |
| CP-03 | `[ ]` | `RestService.ForGenerated<T>` Standalone Client Wrapper (CLIs/Tests) | AOT/Simplicity vs. DNS Pooling | `Refit` `NativePeopleClient.cs` (`INV-003/03` P09) |
| AP-01 | `[-]` | Silent Breaking Changes & Unretired Vulnerable `v1` Endpoints | Security, Ops/Lifecycle | `INV-005/04` P09 |
| AP-02 | `[-]` | Logging Full Query Strings in Deprecation or Error Telemetry | Security (Token/PII Leak) | `INV-005/04` P09, `INV-005/03` P10 |
| AP-03 | `[-]` | Test-Only Password/Token Shortcuts Leaking into Production Startup | Security (Auth Bypass) | `TodoApp` `TodoApplication.cs` L44-L52 & `TokenService.cs` (`INV-001/01` P08) |
| AP-04 | `[-]` | EF Core `InMemory` Fake DB & Flaky `Task.Delay` / `DateTime.UtcNow` Tests | Correctness (False Confidence) | `INV-005/04` gap matrix & P05/P06 |
| AP-05 | `[-]` | Un-gated `Simmy` Chaos in Production & Undisposed `IApiResponse<T>` | Security (Self-DoS), Performance | `Polly` `Chaos/Program.cs`, `Refit` `Responses.cs` (`INV-002/03` P07/P10) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: `Asp.Versioning.Http` + RFC 8594 `Sunset` & `Link` Headers

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Explicit `AssumeDefaultVersionWhenUnspecified = false` forces clients to opt into a contract version intentionally rather than silently drifting onto a new major version.
  2. *Security*: Deprecated endpoints carry an explicit retirement schedule so unpatched legacy contracts are removed cleanly instead of lingering as forgotten attack surface.
  3. *Performance & Memory*: Lightweight route-group filter adds negligible per-request overhead.
  4. *Maintainability & AOT*: Standard RFC 8594 (`Sunset`) and `Link: rel="successor-version"` headers compose cleanly with `MapGroup` and OpenAPI multi-version documents.
  5. *Ops, Licensing & Cost*: MIT `Asp.Versioning.Http`; pairs with OpenTelemetry metrics counting traffic per version before returning `410 Gone`.
- **Why Not Alternatives**: Breaking existing fields in place crashes downstream C# clients silently; leaving deprecated endpoints undocumented delays consumer migrations indefinitely.

```csharp
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(2, 0);
    options.AssumeDefaultVersionWhenUnspecified = false;
    options.ReportApiVersions = true; // emits api-supported-versions / api-deprecated-versions
});

var v1 = app.MapGroup("/api/v1/orders")
    .HasDeprecatedApiVersion(1, 0)
    .RequireAuthorization()
    .AddEndpointFilter(async (ctx, next) =>
    {
        ctx.HttpContext.Response.Headers["Sunset"] = "Wed, 30 Jun 2027 00:00:00 GMT";
        ctx.HttpContext.Response.Headers.Append("Link", "</api/v2/orders>; rel=\"successor-version\"");
        return await next(ctx);
    });
```

### BP-02: C# Client `DeprecationWarningHandler` (Path-Only Logging)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Intercepts every response uniformly in the `IHttpClientFactory` pipeline without cluttering typed client methods.
  2. *Security*: Logs `request.RequestUri?.GetLeftPart(UriPartial.Path)` strictly -- stripping query strings so API keys, SAS tokens, or PII never leak into CI/staging logs (`INV-005/04` P09).
  3. *Performance & Memory*: Fast `Headers.TryGetValues` check allocates nothing when headers are absent.
  4. *Maintainability & AOT*: Transient `DelegatingHandler` works for both standard typed `HttpClient` and `Refit` clients.
  5. *Ops, Licensing & Cost*: Surfaces deprecation warnings months before sunset dates break production traffic.
- **Why Not Alternatives**: Relying solely on email release notes misses internal microservice consumers; logging full `request.RequestUri` leaks sensitive query strings.

```csharp
public sealed class DeprecationWarningHandler(ILogger<DeprecationWarningHandler> logger)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var response = await base.SendAsync(request, ct);
        if (response.Headers.TryGetValues("Sunset", out var sunset))
        {
            logger.LogWarning(
                "API endpoint {Path} is deprecated; Sunset={Sunset}",
                request.RequestUri?.GetLeftPart(UriPartial.Path),
                string.Join(",", sunset));
        }
        return response;
    }
}
```

### BP-03: `WebApplicationFactory<Program>` + `DelegatingHandler` + `EphemeralDataProtectionProvider`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Exercises the real ASP.NET Core routing, middleware ordering, authZ policies, validation, and serialization pipeline in-process. `EphemeralDataProtectionProvider` prevents filesystem key-ring contention across parallel test hosts (`TodoApplication.cs`, `INV-001/01` P08).
  2. *Security*: Test-only auth handlers and relaxed options stay strictly isolated inside test assemblies -- never leaking into production `Program.cs`.
  3. *Performance & Memory*: In-process `TestServer` avoids TCP loopback overhead and runs orders of magnitude faster than spawning external web servers per test.
  4. *Maintainability & AOT*: `CreateDefaultClient(new TestAuthHandler(...))` creates clean per-user clients for testing IDOR / cross-tenant isolation directly.
  5. *Ops, Licensing & Cost*: Built-in `Microsoft.AspNetCore.Mvc.Testing` (MIT); supports `IAsyncDisposable` cleanup.
- **Why Not Alternatives**: Calling controller/handler methods directly skips middleware ordering, model binding, JSON converters, and `[Authorize]` filters, missing real production bugs.

```csharp
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public HttpClient CreateUserClient(string userId, string role = "User") =>
        CreateDefaultClient(new TestAuthHeaderHandler(userId, role));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        });
    }

    private sealed class TestAuthHeaderHandler(string userId, string role) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            request.Headers.Add("X-Test-User", userId);
            request.Headers.Add("X-Test-Role", role);
            return base.SendAsync(request, ct);
        }
    }
}
```

### BP-04: Deterministic Testing via `FakeTimeProvider` & `StubHttpMessageHandler`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Eliminates flaky `Task.Delay` and wall-clock `DateTime.UtcNow` race conditions when testing token expiry, `Retry-After`, sliding windows, or rate limits (`FakeTimeProvider.cs`, `INV-005/04` P06; `CleanArchitecture` `TimeProvider.System`, `INV-005/01` P07).
  2. *Security*: Allows exact boundary tests of JWT `exp`, lockout windows, and replay expiration without weakening real timeouts or adding test backdoors to prod code.
  3. *Performance & Memory*: Tests run in microseconds instead of sleeping real seconds/minutes.
  4. *Maintainability & AOT*: First-party `.NET 8--10` `TimeProvider` abstraction with zero heavy mocking frameworks required.
  5. *Ops, Licensing & Cost*: Cuts flaky CI reruns and speeds developer feedback loops.
- **Why Not Alternatives**: Real `Task.Delay(TimeSpan.FromSeconds(5))` inflates CI runtime and still flakes under CPU contention; `DateTime.UtcNow` static calls are untestable without fragile shims.

```csharp
var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
var cache = new SlidingTokenCache(clock, TimeSpan.FromMinutes(5));
cache.Set("tok-1");

clock.Advance(TimeSpan.FromMinutes(4));
Assert.True(cache.TryGet(out _));

clock.Advance(TimeSpan.FromMinutes(2));
Assert.False(cache.TryGet(out _));

public sealed class StubHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct) =>
        respond(req, ct);
}
```

### BP-05: `Refit` `IApiResponse<T>` Error Discrimination & Response Disposal

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Explicitly separates transport errors (`IsReceived == false`), HTTP non-2xx errors (`IsSuccessStatusCode == false`), and JSON deserialization failures on HTTP 200 (`IsSuccessStatusCode == true && !IsSuccessful`, `Refit` `Responses.cs` L115-L141, `INV-002/03` P07).
  2. *Security*: Avoids leaking raw upstream error HTML/bodies into downstream API responses or exceptions.
  3. *Performance & Memory*: `using var response = ...` deterministically releases underlying HTTP streams and socket buffers (`Responses.cs` L77-L79).
  4. *Maintainability & AOT*: Non-throwing control flow integrates cleanly with `ErrorOr<T>` / `Result<T, E>` without exception-driven hot paths.
  5. *Ops, Licensing & Cost*: Enables accurate retry/alert classification (transport timeout vs. `404` vs. broken contract schema).
- **Why Not Alternatives**: Catching generic `ApiException` lumps schema regressions, network drops, and legitimate `404` responses into one catch block and risks leaking undisposed response streams.

```csharp
using var response = await inventoryApi.GetItemAsync(id, ct);
if (response.IsSuccessful && response.Content is not null)
{
    return response.Content;
}
if (response.StatusCode == HttpStatusCode.NotFound)
{
    return null;
}

logger.LogWarning(
    "Inventory call failed: Received={Received} Status={Status}",
    response.IsReceived,
    response.StatusCode);
throw new InvalidOperationException("Upstream inventory request failed.");
```

### CP-01: `Testcontainers` Real DB vs. SQLite In-Memory in `WebApplicationFactory`

- **Apply Only When**: Use **`Testcontainers`** (shared via `IClassFixture` / `ICollectionFixture` + `Respawn` resets) for high-fidelity CI integration tests verifying real PostgreSQL/SQL Server SQL dialect, migrations, unique constraints, collation, and row locking (`INV-005/04` P05). Use **in-memory SQLite** (`TodoApplication.cs`, `INV-001/01` P08) only for rapid local smoke tests when Docker is unavailable and SQL dialect parity is not under test.
- **Do NOT Apply When**: Running Docker/Testcontainers inside this static-only research workspace, using `:latest` mutable container tags, starting a fresh container per `[Fact]`, or assuming SQLite proves PostgreSQL/SQL Server concurrency behavior.
- **Why Conditional**: Trades CI container startup time and Docker dependency against production database fidelity.

```csharp
// Pin explicit container tag (never :latest); share via IClassFixture + Respawn.
private readonly PostgreSqlContainer _postgres =
    new PostgreSqlBuilder("postgres:16.4-alpine").Build();
```

### CP-02: `Polly.Simmy` Chaos Injection (Gated to Non-Prod / Feature Flags)

- **Apply Only When**: Running controlled resilience drills in staging/load-test environments or behind strictly authenticated, auditable feature flags (`IChaosManager`) to verify retry, circuit-breaker, and timeout behavior (`INV-002/03` P10).
- **Do NOT Apply When**: Leaving chaos handlers enabled unconditionally or controllable by unauthenticated callers in production (self-inflicted DoS!).
- **Why Conditional**: Simmy exposes real failure modes before incidents occur, yet adds runtime strategy overhead and outage risk if misconfigured.

```csharp
if (!builder.Environment.IsProduction())
{
    httpClientBuilder.AddResilienceHandler("chaos", (b, ctx) =>
    {
        var chaos = ctx.ServiceProvider.GetRequiredService<IChaosManager>();
        b.AddChaosLatency(new ChaosLatencyStrategyOptions
        {
            EnabledGenerator = args => chaos.IsEnabledAsync(args.Context),
            Latency = TimeSpan.FromSeconds(3)
        });
    });
}
```

### CP-03: `RestService.ForGenerated<T>` Standalone Client Wrapper (CLIs/Tests)

- **Apply Only When**: Writing short-lived Native AOT CLI tools or unit-test harnesses without a Generic Host / DI container (`Refit` `NativePeopleClient.cs`, `INV-003/03` P09), disposing the owned `HttpClient` cleanly via `IDisposable`.
- **Do NOT Apply When**: Running inside ASP.NET Core or long-lived worker hosts (prefer DI `AddRefitGeneratedClient<T>` on `IHttpClientFactory` so DNS/handler pooling and resilience apply).
- **Why Conditional**: Keeps standalone CLI binaries lean and zero-reflection, but sacrifices `IHttpClientFactory` handler rotation and standard resilience middleware unless manually wired onto `SocketsHttpHandler`.

```csharp
public sealed class StandaloneApiClient(Uri baseAddress) : IDisposable
{
    private readonly HttpClient _http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }) { BaseAddress = baseAddress };

    public IInventoryApi Api { get; } =
        RestService.ForGenerated<IInventoryApi>(_http, InventoryJsonContext.Default);

    public void Dispose() => _http.Dispose();
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: Silent Breaking Changes & Unretired Vulnerable `v1` Endpoints

- **What It Looks Like**: Renaming/removing JSON properties on an existing route without incrementing version, or adding `v2` while leaving `v1` live indefinitely with no `Sunset` header, metrics, or retirement date.
- **Why It Is a Bad Practice**: Violates Ops/Lifecycle and Security. Silent changes break deployed C# clients in production; orphaned `v1` endpoints bypass newer security controls and expand patch/audit surface (`INV-005/04` P09).
- **Replace With**: Version explicitly with `Asp.Versioning.Http`, emit `api-deprecated-versions` + RFC 8594 `Sunset` / `Link` headers, track `v1` traffic, and sunset on schedule (BP-01).

### AP-02: Logging Full Query Strings in Deprecation or Error Telemetry

- **What It Looks Like**: Logging `request.RequestUri?.ToString()` inside `DeprecationWarningHandler`, exception handlers, or HTTP logging middleware.
- **Why It Is a Bad Practice**: Violates Security (CWE-532). Query strings frequently hold accidental tokens, emails, or tenant filters that persist permanently in centralized log storage (`INV-005/04` P09, `INV-005/03` P10).
- **Replace With**: Log `request.RequestUri?.GetLeftPart(UriPartial.Path)` only (BP-02) and enable `Microsoft.Extensions.Http.Diagnostics` redaction.

### AP-03: Test-Only Password/Token Shortcuts Leaking into Production Startup

- **What It Looks Like**: Putting relaxed Identity password rules (`RequiredLength = 1`, all complexity flags `false`), `EphemeralDataProtectionProvider`, or direct `BearerTokenProtector.Protect(ticket)` token minting in shared startup code rather than strictly inside test assemblies.
- **Why It Is a Bad Practice**: Violates Security. `davidfowl/TodoApp` `Todo.Api.Tests/TodoApplication.cs` L44-L52 & `TokenService.cs` L31-L34 legitimately isolate these inside the test project (`INV-001/01` P08); copying them into production disables credential strength and session persistence across restarts.
- **Replace With**: Keep all overrides strictly inside `WebApplicationFactory<Program>.ConfigureWebHost` in `*.Tests` projects (BP-03).

### AP-04: EF Core `InMemory` Fake DB & Flaky `Task.Delay` / `DateTime.UtcNow` Tests

- **What It Looks Like**: Relying exclusively on EF Core's `InMemory` database provider to test repository queries, or calling `DateTime.UtcNow` and `await Task.Delay(...)` inside expiration/retry tests.
- **Why It Is a Bad Practice**: Violates Correctness & Performance. EF Core `InMemory` ignores foreign keys, transactions, raw SQL, collation, and constraint checks, letting real production bugs pass CI (`INV-005/04` gap matrix). Wall-clock sleeps inflate build times and flake under CI load.
- **Replace With**: Inject `TimeProvider` + `FakeTimeProvider` (BP-04) and run repository/API integration tests against pinned `Testcontainers` databases (CP-01).

### AP-05: Un-gated `Simmy` Chaos in Production & Undisposed `IApiResponse<T>`

- **What It Looks Like**: Registering `AddChaosLatency`/`AddChaosFault` without environment/auth gates, or awaiting `IApiResponse<T>` methods without `using` disposal.
- **Why It Is a Bad Practice**: Violates Security (self-inflicted outage/DoS) and Performance (leaked response streams/sockets; `Polly` `Chaos/Program.cs` and `Refit` `Responses.cs` L77-L79, `INV-002/03` P07/P10).
- **Replace With**: Gate Simmy strictly to non-production or authenticated flags (CP-02) and always wrap `IApiResponse<T>` in `using` (BP-05).

## 5. Production Hardening & Review Checklist

- `[ ]` `AddApiVersioning` sets `ReportApiVersions = true` and `AssumeDefaultVersionWhenUnspecified = false`.
- `[ ]` Deprecated routes emit RFC 8594 `Sunset` and `Link: rel="successor-version"` headers, and traffic is tracked via OpenTelemetry before returning `410 Gone`.
- `[ ]` C# clients register `DeprecationWarningHandler` logging `GetLeftPart(UriPartial.Path)` only (no query strings).
- `[ ]` `WebApplicationFactory<Program>` tests configure `EphemeralDataProtectionProvider` and test both authorized and unauthorized/cross-tenant (IDOR) paths.
- `[ ]` Test-only shortcuts (relaxed password options, fake token minters) exist strictly inside `*.Tests` assemblies, never in production code.
- `[ ]` Critical DB integration tests use pinned `Testcontainers` images (never `:latest`, never EF `InMemory` alone for SQL/constraint verification).
- `[ ]` Time-dependent code injects `TimeProvider` (`TimeProvider.System` in prod, `FakeTimeProvider` in tests); zero `Task.Delay` flakiness in unit tests.
- `[ ]` `Refit` `IApiResponse<T>` callers dispose responses with `using` and distinguish `IsReceived`, `IsSuccessStatusCode`, and `IsSuccessful`.
- `[ ]` `Polly.Simmy` chaos strategies are strictly gated off in Production (or behind authenticated, audited feature flags).
- `[ ]` Standalone `RestService.ForGenerated<T>` wrappers are reserved for CLIs/tests and dispose their owned `HttpClient`.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-001` `eShop` Versioning & `TodoApp` `WebApplicationFactory`: `INV-001/01` (`01-rest-minimal-apis-and-sse.md`)
- `INV-002` `Refit` `IApiResponse<T>` & `Polly.Simmy` Chaos: `INV-002/03` (`03-code-simplifying-and-fluent-frameworks.md`)
- `INV-003` `Refit` Standalone Native AOT Client: `INV-003/03` (`03-native-aot-publish-and-ecosystem-support.md`)
- `INV-005` `TimeProvider.System` (`CleanArchitecture`): `INV-005/01` (`01-design-patterns-and-solid-in-aspnetcore.md`)
- `INV-005` `Testcontainers`, `FakeTimeProvider` & API Deprecation: `INV-005/04` (`04-production-gaps-cost-observability-testing-and-lifecycle.md`)
