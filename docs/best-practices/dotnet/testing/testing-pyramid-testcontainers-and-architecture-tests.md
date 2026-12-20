# Testing Pyramid, Testcontainers & Architecture Tests (<= .NET 10)

- **Domain**: `observability-and-testing`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (no `.NET 11`-only APIs or monikers)
- **Side**: C# Server Integration Tests (`WebApplicationFactory`), Unit Tests (`FakeTimeProvider`), Client Tests & CI Architecture Gates
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-005/04`, `INV-005/01`, `INV-007/02`, `INV-010/03`, `INV-013/03`, `INV-013/04`

## 1. Context & When to Apply

Apply these practices when designing the automated test strategy for ASP.NET Core services, EF Core data layers, C# HTTP/gRPC clients, and Clean Architecture codebases: combining fast deterministic unit tests (`FakeTimeProvider`, fake `HttpMessageHandler`), real-dependency integration tests (`Testcontainers` + `WebApplicationFactory<Program>`), and executable architectural/API CI gates (`TNG/ArchUnitNET`, `BannedApiAnalyzers`, `Meziantou`/threading analyzers).

**Core tension:** Fake databases (`EF Core InMemory`) miss real SQL constraints, transactions, and concurrency errors; `Task.Delay` time tests make CI slow and flaky; and architectural drift erodes Clean Architecture/SOLID boundaries silently unless enforced by automated tests and Roslyn analyzers.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | `Testcontainers` + `WebApplicationFactory<Program>` | Real SQL/broker behavior | Tests real auth/policies | Fixture container reuse | Clean CI integration | MIT; Docker-based | `INV-005/04` P05 |
| `BP-02` | `[+]` | `FakeTimeProvider` + Stub `HttpMessageHandler` | Zero-flake determinism | Tests JWT/lockout expiry | Sub-ms unit execution | Built-in `.NET 8+` | Massive CI speed gain | `INV-005/04` P06; `INV-005/01` P07 |
| `BP-03` | `[+]` | `TNG/ArchUnitNET` Layer & SOLID Boundary Tests | Blocks forbidden deps | Isolates infra/auth | Runs in `dotnet test` | Self-documenting rules | Apache-2.0 | `INV-007/02` P07 |
| `BP-04` | `[+]` | CI Roslyn Gates (`BannedApiAnalyzers`, `VSTHRD*`, `MA*`) | Catches deadlocks/bugs | Blocks banned APIs/ReDoS | Compile-time only | Zero runtime cost | Stops regressions early | `INV-007/02` P02-P06 |
| `BP-05` | `[+]` | Classical (`Chicago`/`Detroit`) State-Based Testing Default | Verifies real state | Exercises real rules | Fast on pure domain | Refactor-resilient | Fewer broken mock tests | `INV-010/03` Family A |
| `BP-06` | `[+]` | Modern `.NET 8--10` Verification: `TUnit`, `AwesomeAssertions`, `Verify`, `CRAP` & `Aspire.Hosting.Testing` | Source-gen & full-stack | Scrubbed snapshots | Parallel, low-overhead | OSS Apache-2.0 / MIT | Avoids FA v8 commercial | `INV-013/03`, `04` |
| `CP-01` | `[ ]` | Test-Class Container Reuse (`IClassFixture`/`ICollectionFixture`) | Needs clean DB reset | Watch cross-test leaks | Much faster suites | Shared fixture boilerplate | Cuts CI minutes | `INV-005/04` P05 |
| `CP-02` | `[ ]` | Snapshot / Approval Tests on Serialized Contracts | Catches accidental diffs | Scrub secrets/timestamps | Fast local diff | Noisy if overused | Needs review discipline | `INV-007/02` P03 (API surface parity) |
| `CP-03` | `[ ]` | Specialized Schools (`London`, `Reqnroll`, `CsCheck`, `Stryker.NET`, R-G-R/`TCR`) | Strong niche guarantees | Tests edge/auth contracts | Mutation/BDD slower | Separate opt-in suites | Pick one TDD school | `INV-010/03` Family A |
| `CP-04` | `[ ]` | `BenchmarkDotNet` Statistical & Allocation Rigor | Prevents noisy conclusions | Guard prod hot paths | `[MemoryDiagnoser]` | Separate release project | Baseline CI tracking | `INV-013/03`, `04` |
| `AP-01` | `[-]` | `EF Core InMemory` as Sole DB Integration Test | Misses SQL/tx/locks | Skips RLS/constraints | Fast but lying | False confidence | Prod-only outages | `INV-005/04` (testing pyramid gap) |
| `AP-02` | `[-]` | `DateTime.UtcNow` + `Task.Delay` in Unit Tests | Flaky timing failures | Hard to test expiry | Slow CI pipelines | Brittle under load | Wasted retry CI runs | `INV-005/04` P06 |
| `AP-03` | `[-]` | Mocking `HttpClient` Internals or Skipping Real Middleware | Misses routing/headers | Auth bypass untested | Shallow unit only | Tight mock coupling | Broken prod contracts | `INV-005/04` P05, P06 |
| `AP-04` | `[-]` | Prose-Only Architecture Docs (No Automated Gate) | Silent layer violations | Infra leaks into domain | N/A | Rapid code rot | Expensive rewrites | `INV-007/02` P07 |
| `AP-05` | `[-]` | Over-Mocked Interaction Tests & Mixing TDD Schools | False-green mock drift | Misses real policy bugs | Mock setup noise | Shatters on refactor | Conflicting suite rules | `INV-010/03` Family A |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` Real-Dependency Integration Tests (`Testcontainers` + `WebApplicationFactory`)

- **Why Best Practice**: Exercises the **actual** ASP.NET Core middleware, routing, authentication, validation, and real PostgreSQL/Redis/RabbitMQ containers via `Testcontainers` + `WebApplicationFactory<Program>`. Catches SQL syntax, unique constraint, transaction, and auth-policy bugs before merge (`Correctness`/`Security`). MIT-licensed (`testcontainers-dotnet @ 149eea7`), deterministic, and isolated per run (`Ops`).
- **Why Not Alternatives**: `EF Core InMemory` ignores relational constraints, transactions, raw SQL, and JSON columns (`AP-01`). Shared staging DBs break parallel CI runs and leak state across PRs.

```csharp
// Original .NET 8-10 WebApplicationFactory + Testcontainers PostgreSQL fixture
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    public Task InitializeAsync() => _pg.StartAsync();
    public new Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseNpgsql(_pg.GetConnectionString()));
        });
    }
}
```

### `BP-02` `[+]` Deterministic Unit Tests (`FakeTimeProvider` + Stub `HttpMessageHandler`)

- **Why Best Practice**: Advances time instantaneously using `Microsoft.Extensions.Time.Testing.FakeTimeProvider` (zero `Task.Delay`) and intercepts outbound HTTP cleanly at the `HttpMessageHandler.SendAsync` boundary (verifying URI, method, headers, and status handling without mocking non-virtual `HttpClient` methods). Yields sub-millisecond, zero-flake tests for token expiry, retry backoff, and rate-limit windows (`Correctness`/`Security`/`Performance`/`Ops`).
- **Why Not Alternatives**: Real `DateTime.UtcNow` + `Task.Delay` produces flaky tests under CI CPU contention (`AP-02`).

```csharp
// Original .NET 8-10 FakeTimeProvider + stub HttpMessageHandler unit test pattern
var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
var tokenCache = new TokenExpiryGuard(time);
Assert.False(tokenCache.IsExpired(issuedAt: time.GetUtcNow(), ttl: TimeSpan.FromMinutes(5)));

time.Advance(TimeSpan.FromMinutes(6));
Assert.True(tokenCache.IsExpired(issuedAt: time.GetUtcNow() - TimeSpan.FromMinutes(6), ttl: TimeSpan.FromMinutes(5)));
```

### `BP-03` `[+]` Executable Architecture Gates (`TNG/ArchUnitNET`)

- **Why Best Practice**: Encodes Clean Architecture and SOLID rules (e.g., `Domain` never depends on `Infrastructure` or `AspNetCore`; controllers/endpoints never depend directly on `DbContext` if prohibited) as normal `dotnet test` assertions using `TNG/ArchUnitNET` (Apache-2.0). Fails PRs automatically on layer erosion (`Maintainability`/`Security`/`Correctness`) with zero runtime overhead.
- **Why Not Alternatives**: Markdown architecture diagrams rot silently within months once new contributors bypass layers under deadline pressure (`AP-04`).

```csharp
// Original ArchUnitNET Clean Architecture dependency gate
IArchitecture arch = new ArchLoader().LoadAssemblies(typeof(Order).Assembly, typeof(AppDbContext).Assembly).Build();
IObjectProvider<IType> domain = Types().That().ResideInNamespaceMatching("^MyApp\\.Domain").As("Domain");
IObjectProvider<IType> infra = Types().That().ResideInNamespaceMatching("^MyApp\\.Infrastructure").As("Infrastructure");

Types().That().Are(domain)
    .Should().NotDependOnAny(infra)
    .Check(arch);
```

### `BP-04` `[+]` Compile-Time Quality & Security Roslyn Analyzers

- **Why Best Practice**: Pairs integration tests with build-breaking static analyzers (`BannedApiAnalyzers` `RS0030` banning `DateTime.Now`/`Thread.Sleep`, `PublicApiAnalyzers` `RS0016`-`RS0037` tracking breaking API changes, `Microsoft.VisualStudio.Threading.Analyzers` `VSTHRD002`/`100`/`110` catching sync-over-async deadlocks, and `Meziantou.Analyzer` `MA0040`/`MA0074`/`MA0009` enforcing `CancellationToken` forwarding, culture safety, and regex timeouts). Catches defects at compile time with zero runtime/test cost (`Performance`/`Security`/`Maintainability`).
- **Why Not Alternatives**: Discovering sync-over-async deadlocks or missing `CancellationToken`s only under production load or sporadic QA reviews.

### `BP-05` `[+]` Classical (`Chicago`/`Detroit`) State-Based Testing Default

- **Why Best Practice**: Tests observable return values and state changes using **real** in-process collaborators, mocking only slow, non-deterministic, or external I/O boundaries (payment gateways, email providers, clocks via `FakeTimeProvider`). Delivers higher **Correctness** (exercises real collaboration bugs), **Security** (verifies real business/auth rules rather than stubbed `true` returns), **Maintainability** (internal helper refactors do not break assertions), **Performance** (sub-millisecond on pure domain cores), and lower **Ops/Cost** (far fewer brittle test rewrites than mockist suites; `INV-010/03` Family A).
- **Why Not Alternatives**: Mocking every internal collaborator (`London` default across domain classes) duplicates production call graphs inside test code, shatters on harmless refactors, and stays green even when real collaborator contracts diverge (`AP-05`).

```csharp
// Original .NET 8-10 Classical (Chicago) state-based domain test
[Fact]
public void ApplyDiscount_GoldMember_ReturnsExpectedTotal()
{
    var service = new PricingService(new TierDiscountPolicy(), new TaxCalculator());
    var order = new Order([new LineItem(Sku: "BK-1", UnitPrice: 100m, Quantity: 2)]);

    OrderSummary summary = service.Price(order, CustomerTier.Gold);

    Assert.Equal(160m, summary.SubtotalAfterDiscount);
    Assert.Equal(CustomerTier.Gold, summary.AppliedTier);
}
```

### `BP-06` `[+]` Modern `.NET 8--10` Verification: `TUnit`, `AwesomeAssertions`, `Verify`, `CRAP` & `Aspire.Hosting.Testing`

- **Why Best Practice**: `INV-013/03` and `INV-013/04` highlight five high-signal `.NET 8--10` verification upgrades across community suites:
  - **`TUnit`** (`39` `SKILL.md` hits): Source-generated test discovery and Native AOT-ready execution without reflection overhead (`Performance`/`Maintainability`/`AOT`).
  - **`AwesomeAssertions` (Apache-2.0) / `Shouldly`**: Drop-in OSS alternatives avoiding the commercial licensing shift introduced in `FluentAssertions` v8+ (`Ops/Licensing`).
  - **`Verify`** (`9` hits): Structured snapshot testing with automatic scrubbing of GUIDs, timestamps, and secrets (`Correctness`/`Security`).
  - **`CRAP` Score** (`12` hits): Combines cyclomatic complexity (`CC`) and uncovered code ratio (`CRAP = CC^2 * (1 - cov)^3 + CC`) to prioritize high-risk functions for `Testcontainers` / `Stryker.NET` effort (`Ops/Cost`).
  - **`Aspire.Hosting.Testing`**: Boots real multi-service `AppHost` topologies in integration tests (`DistributedApplicationTestingBuilder`) with service discovery and health readiness (`Correctness`/`Security`).
- **Why Not Alternatives**: Sticking blindly with commercial `FluentAssertions` v8+ creates unexpected licensing exposure; chasing raw 100% line coverage ignores high-complexity untested branches caught immediately by `CRAP`.

```csharp
// Original .NET 8-10 Aspire.Hosting.Testing + deterministic verification sketch
var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MyApp_AppHost>();
await using var app = await appHost.BuildAsync();
await app.StartAsync();

using var client = app.CreateHttpClient("api");
await app.ResourceNotifications.WaitForResourceHealthyAsync("api");
var resp = await client.GetAsync("/healthz/ready");
resp.EnsureSuccessStatusCode();
```

### `CP-01` `[ ]` Shared Test-Container Reuse (`ICollectionFixture` + State Reset)

- **Apply Only When**: Integration suites with dozens of tests need to amortize Postgres/RabbitMQ container startup time, **and** every test cleans up or isolates rows (unique IDs, transaction rollback, or `Respawn` reset).
- **Do NOT Apply When**: Tests mutate global singleton state, roles, or schemas without reset -- causes order-dependent flakes.
- **Why Conditional**: Cuts CI minutes significantly (`Ops/Cost`/`Performance`), traded against stricter test-isolation discipline (`Correctness`).

### `CP-02` `[ ]` Contract / Public API Surface Approval Snapshots

- **Apply Only When**: Shipping public NuGet libraries, OpenAPI specs, or versioned JSON DTOs where unintended field renames/removals break external clients (`PublicApiAnalyzers` + snapshot tests).
- **Do NOT Apply When**: Fast-moving internal views containing dynamic IDs, timestamps, or raw secrets (scrub dynamic fields first).
- **Why Conditional**: High signal for contract stability (`Maintainability`), brittle if used without scrubbing or applied to volatile HTML/log output.

### `CP-03` `[ ]` Specialized Testing Schools (`London`, `Reqnroll`, `CsCheck`, `Stryker.NET`, R-G-R/`TCR`)

- **Apply Only When**:
  - **Mockist (`London` Outside-In)**: Designing thin external-adapter orchestrators (e.g., outbound payment/webhook clients) where verifying exact boundary call contracts (`Received(1)`) is the primary requirement.
  - **`ATDD`/`BDD` (`Reqnroll`)**: Aligning non-technical stakeholders, QA, and developers on API-level executable `Given/When/Then` business acceptance specs.
  - **Property-Based Testing (`CsCheck`/`FsCheck`)**: Validating algebraic/round-trip invariants (`decode(encode(x)) == x`) on parsers, codecs, and pricing/math kernels (`INV-009`).
  - **Mutation Testing (`Stryker.NET`)**: Running differential PR or nightly ratchets on critical domain cores to catch shallow 100%-coverage illusions.
  - **Gated `Red-Green-Refactor` (`obra/superpowers`) / `TCR` (`test && commit || revert`)**: Opt-in discipline workflows when forcing strict micro-step increments on small, deterministic tasks.
- **Do NOT Apply When**:
  - Mixing `Chicago` and `London` mock rules inside the same unit-test project without explicit folder/boundary separation.
  - Running `Stryker.NET` on every local save (high CPU time) or using `Reqnroll` for low-level utility helpers (glue rot).
  - Enabling strict auto-revert `TCR` on multi-file agentic refactors where temporary red states are expected.
- **Why Conditional**: Each school trades execution time, glue maintenance, or cognitive friction (**Performance**, **Maintainability**, **Ops/Cost**) for targeted **Correctness** and **Security** guarantees that classical state-based tests alone do not catch (`INV-010/03` Family A).

### `CP-04` `[ ]` `BenchmarkDotNet` Statistical & Allocation Rigor

- **Apply Only When**: Profiling CPU- or allocation-sensitive `.NET 8--10` hot paths (parsers, serializers, pooled buffers, middleware) in a dedicated **`Release`** benchmark project with `[MemoryDiagnoser]`, warmup iterations, and realistic input sizes (`INV-013/03`, `INV-013/04`).
- **Do NOT Apply When**: Running ad-hoc `Stopwatch` timings inside Debug `dotnet test` units, or chasing micro-optimizations without a baseline target.
- **Why Conditional**: Delivers statistically sound ns/op and allocated-bytes regressions (`Performance`/`Correctness`), traded against multi-minute benchmark runtime and dedicated CI hardware noise variance (`Ops/Cost`).

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` `EF Core InMemory` as the Primary Integration Test Database

- **What It Looks Like**: Swapping `UseNpgsql` / `UseSqlServer` for `UseInMemoryDatabase` in `WebApplicationFactory` integration tests (`INV-005/04`).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Security** -- ignores foreign keys, unique constraints, transactions, SQL collation, row-level security, and LINQ-to-SQL translation errors that explode only in production.
- **Replace With**: Real containerized DB via `Testcontainers` + `WebApplicationFactory<Program>` (`BP-01`).

### `AP-02` `[-]` `DateTime.UtcNow` & `Task.Delay` Timing Assertions

- **What It Looks Like**: Calling `await Task.Delay(TimeSpan.FromSeconds(5))` in unit tests to verify expiry/debounce/retry logic against real wall clock (`INV-005/04` P06).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Ops/Cost** -- slows test runs dramatically and flakes unpredictably on busy CI agents.
- **Replace With**: Inject `TimeProvider` and test with `FakeTimeProvider.Advance(...)` (`BP-02`).

### `AP-03` `[-]` Skipping ASP.NET Core Middleware / Auth Pipeline in Tests

- **What It Looks Like**: Unit-testing controller/endpoint methods directly in C# without going through `WebApplicationFactory` HTTP routing, model binding, filters, CORS, or authZ policies.
- **Why It Is a Bad Practice**: Violates **Security** and **Correctness** -- misses missing `[Authorize]` attributes, broken route templates, wrong status codes, and malformed JSON deserialization.
- **Replace With**: Drive end-to-end HTTP assertions through `WebApplicationFactory<Program>.CreateClient()` (`BP-01`).

### `AP-04` `[-]` Prose-Only Architecture Boundaries

- **What It Looks Like**: Documenting Clean Architecture / layering rules solely in wiki diagrams with no `ArchUnitNET` or analyzer enforcement (`INV-007/02` P07).
- **Why It Is a Bad Practice**: Violates **Maintainability** -- infrastructure/EF/HTTP dependencies leak into domain projects silently, turning future refactors into rewrites.
- **Replace With**: Executable `ArchUnitNET` dependency assertions in CI (`BP-03`).

### `AP-05` `[-]` Over-Mocked Interaction Tests & Mixing Opposing TDD Schools

- **What It Looks Like**: Mocking every internal service/policy with `NSubstitute`/`Moq` and asserting exact internal method call counts inside domain tests, or blending contradictory `Chicago` ("use real collaborators") and `London` ("mock every collaborator") rules inside one test suite or agent skill (`INV-010/03` Family A).
- **Why It Is a Bad Practice**: Violates **Correctness**, **Security**, **Maintainability**, and **Ops/Cost** -- tests mirror implementation details (shattering on harmless refactors), pass tautologically even when real collaborators drift out of sync, and cause inconsistent contributor/agent behavior.
- **Replace With**: Default to Classical (`Chicago`) state-based tests (`BP-05`), and isolate any opt-in `London`, `Reqnroll`, `CsCheck`, or `Stryker.NET` suites cleanly behind explicit boundaries (`CP-03`).

## 5. Production Hardening & Review Checklist

- [ ] Integration tests boot real containerized dependencies (`Testcontainers`) through `WebApplicationFactory<Program>` (`BP-01`).
- [ ] Negative authZ (`401`/`403`) and validation (`400`/`422`) paths are tested via real HTTP requests (`AP-03`).
- [ ] Zero `EF Core InMemory` reliance for relational/transaction/constraint verification (`AP-01`).
- [ ] Time-sensitive unit tests inject `FakeTimeProvider` with zero `Task.Delay` sleeps (`BP-02`, `AP-02`).
- [ ] Clean Architecture / namespace boundaries are enforced by `ArchUnitNET` inside `dotnet test` (`BP-03`).
- [ ] `BannedApiAnalyzers`, `VSTHRD*`, and `MA0040`/`MA0074`/`MA0009` run as CI errors (`BP-04`).
- [ ] Domain and application unit tests default to Classical (`Chicago`) state-based assertions, mocking only external I/O boundaries (`BP-05`, `AP-05`).
- [ ] Specialized suites (`London`, `Reqnroll`, `CsCheck`, `Stryker.NET`, R-G-R/`TCR`) are strictly separated and scoped without conflicting rules (`CP-03`).
- [ ] Shared container fixtures isolate/reset state so tests stay order-independent (`CP-01`).
- [ ] Verify OSS assertion licensing (`AwesomeAssertions` Apache-2.0 / `Shouldly` instead of commercial `FluentAssertions` v8+), scrub dynamic secrets in `Verify` snapshots, and track high-`CRAP` methods (`BP-06`).
- [ ] Measure hot-path performance in a dedicated `Release` `BenchmarkDotNet` project with `[MemoryDiagnoser]` -- never `Stopwatch` inside Debug tests (`CP-04`).

## 6. Source Citations

- `INV-005/04`: INV-005/04: Production Gaps -- Cost, Observability, Testing & Lifecycle (`testcontainers/testcontainers-dotnet @ 149eea7`, `WebApplicationFactory`, `FakeTimeProvider`)
- `INV-005/01`: INV-005/01: Design Patterns & SOLID in ASP.NET Core (`TimeProvider`, `IApplicationDbContext`)
- `INV-007/02`: INV-007/02: Roslyn Analyzers, API Restrictions & Code Quality (`TNG/ArchUnitNET @ 65245f6`, `BannedApiAnalyzers`, `PublicApiAnalyzers`, `VSTHRD*`, `Meziantou.Analyzer`)
- `INV-010/03`: INV-010/03: Engineering, Testing, Systems & Visual Design Style Skills (`Chicago` vs. `London` TDD, `Reqnroll`, `CsCheck`/`FsCheck`, `Stryker.NET`, `obra/superpowers` R-G-R, `TCR`)
- `INV-013/03`: INV-013/03: Roslyn, Generators, AOT & Modern Testing Audit (`TUnit`, `Verify`, `BenchmarkDotNet`, `Aspire.Hosting.Testing`, `CRAP`)
- `INV-013/04`: INV-013/04: Cross-Style Gap Analysis & Enrichment Blueprint (`AwesomeAssertions` vs. FluentAssertions v8)
- [5-Pillar Stage 3 Methodology](../../methodology.md)
