# Testing & Observability Style Rules & Examples (.NET 8--10)

## Contents

1. [Chicago vs. London TDD Consistency](#1-chicago-vs-london-tdd-consistency)
2. [Deterministic Time & HTTP Stubs](#2-deterministic-time--http-stubs)
3. [Testcontainers & WebApplicationFactory](#3-testcontainers--webapplicationfactory)
4. [Specialized Suites, `TUnit`, `Verify`, `CRAP` & `ArchUnitNET`](#4-specialized-suites-tunit-verify-crap--archunitnet)
5. [OpenTelemetry FinOps, Probes & Shutdown](#5-opentelemetry-finops-probes--shutdown)
6. [Pass 2 Verification Checklist](#6-pass-2-verification-checklist)

Source provenance:, and.

## 1. Chicago vs. London TDD Consistency

**Rule `TEST-STYLE-01` (`MUST`)**: Declare one primary school per test project:
- **Chicago (Classical/Detroit -- default)**: Real collaborators; mock only I/O
 boundaries; assert final state/output.
- **London (Mockist outside-in -- opt-in)**: Isolate single class behind mocks;
 assert boundary call contracts (`Received(1)`). Never blend both styles in
 the same domain test class.

```csharp
// Chicago: real policy collaborators, state assertion
var service = new PricingService(new TierDiscountPolicy(), new TaxCalculator());
OrderSummary summary = service.Price(order, CustomerTier.Gold);
Assert.Equal(160m, summary.SubtotalAfterDiscount);
```

## 2. Deterministic Time & HTTP Stubs

**Rule `TEST-STYLE-02` (`MUST`)**: Replace `Task.Delay` and `DateTime.UtcNow`
with `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`). Test
outbound HTTP adapters via a stub `HttpMessageHandler`.

```csharp
var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
var guard = new TokenExpiryGuard(clock);
var issuedAt = clock.GetUtcNow();
clock.Advance(TimeSpan.FromMinutes(6));
Assert.True(guard.IsExpired(issuedAt, TimeSpan.FromMinutes(5)));
```

## 3. Testcontainers & WebApplicationFactory

**Rule `TEST-STYLE-03` (`MUST`)**: Boot pinned container images (never
`:latest`) behind `WebApplicationFactory<Program>` with
`EphemeralDataProtectionProvider`. Reset DB state between tests when reusing
containers via `ICollectionFixture`. Keep test-only shortcuts strictly in
`*.Tests`.

## 4. Specialized Suites, `TUnit`, `Verify`, `CRAP` & `ArchUnitNET`

**Rule `TEST-STYLE-04` (`SHOULD`)**: Isolate specialized test suites cleanly:
- **`TUnit`**: Source-generated, parallel-by-default, Native AOT-friendly runner
 for `.NET 8--10` (avoid mixing with `xUnit` rules inside one project).
- **`AwesomeAssertions` (Apache-2.0) / `Shouldly`**: Default fluent assertion
 choice; audit licensing before adopting commercial `FluentAssertions` v8+.
- **`Verify`**: Snapshot testing for complex DTO/OpenAPI/diagnostic outputs
 (always scrub timestamps, GUIDs, paths, and secrets).
- **`CRAP` prioritization**: Target complex low-coverage methods first rather
 than inflating coverage on trivial properties.
- **`zero-shortcut check` hygiene (`MUST`)**: Reject disabled tests (`Skip =` /
 `[Ignore]`), `Task.Delay` / `Thread.Sleep` waits, `#pragma warning disable`,
 and empty `catch` blocks hiding broken tests.
- **`Reqnroll` / `CsCheck` / `Stryker .NET` / `ArchUnitNET`**: BDD acceptance
 specs, parser/codec round-trip properties, PR/nightly mutation ratchets, and
 Clean/VSA boundary enforcement. Avoid strict auto-revert `TCR` during
 multi-file refactors.

## 5. OpenTelemetry FinOps, Probes & Shutdown

**Rule `TEST-STYLE-05` (`MUST`)**: Export OTLP over TLS/mTLS with
`ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio))` and
`RecordException = false` where exceptions could carry secrets.

```csharp
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddNpgSql(connStr, name: "postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(2));

app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();
```

Align `HostOptions.ShutdownTimeout` with Kubernetes
`terminationGracePeriodSeconds` minus `preStop` sleep. On `.NET 8`, enable
`<GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>` (`DATAS`
is default on `.NET 9`/`10`).

## 6. Pass 2 Verification Checklist

- [ ] One consistent TDD school per project (Chicago default; no mixed mocking rules).
- [ ] Zero `Task.Delay` or `DateTime.UtcNow` inside time-boundary unit tests.
- [ ] Zero sole reliance on `EF Core InMemory` for relational/constraint tests.
- [ ] `Testcontainers` uses pinned tags and resets shared fixture state.
- [ ] `WebApplicationFactory` verifies `401`/`403` and cross-tenant IDOR cases.
- [ ] `ArchUnitNET` enforces namespace boundaries in `dotnet test`.
- [ ] OTel uses TLS OTLP, `ParentBasedSampler`, and zero secret/PII attributes.
- [ ] `/healthz/live` has zero dependency checks; shutdown timeout aligns with K8s.
- [ ] Assertions use `AwesomeAssertions` (Apache-2.0) or `Shouldly` (commercial `FluentAssertions` v8+ cleared).
- [ ] `Verify` snapshots scrub dynamic IDs, timestamps, and secrets.
- [ ] Zero `zero-shortcut check` shortcuts (`[Skip]`, `[Ignore]`, `Task.Delay`, `#pragma`, empty `catch`).
