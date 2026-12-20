# Testing Pyramid, Testcontainers & Architecture Tests (.NET 8-10)

Reference distilled from.

## Best Practices (`[+]`)

- **Best Practice -- `Testcontainers` + `WebApplicationFactory<Program>`**: Exercises real middleware, routing, authZ policies, validation, and real PostgreSQL/Redis/RabbitMQ containers (MIT; pin image tags like `postgres:17-alpine`, never `:latest`).
- **Best Practice -- `FakeTimeProvider` + Stub `HttpMessageHandler`**: Sub-millisecond zero-flake unit tests for JWT expiry, lockout windows, retry backoff, and outbound HTTP contracts at the `SendAsync` boundary.
- **Best Practice -- `TNG/ArchUnitNET` Executable Layer Gates**: Apache-2.0 `dotnet test` assertions blocking forbidden namespace dependencies (e.g., `Domain -> Infrastructure`) automatically in CI.
- **Best Practice -- Compile-Time Roslyn Gates**: Run `BannedApiAnalyzers` (`RS0030`), `PublicApiAnalyzers`, `VSTHRD002`/`100`/`110`, and `Meziantou.Analyzer` (`MA0040`/`MA0074`/`MA0009`) as CI errors with zero runtime cost.
- **Best Practice -- Classical (`Chicago`/`Detroit`) State-Based Testing Default**: Verify observable outputs/state against real in-process collaborators, mocking only slow/non-deterministic external I/O boundaries. Survives refactors and catches real collaboration defects.
- **Best Practice -- Modern `.NET 8-10` Verification Ecosystem (`TUnit`, `AwesomeAssertions`, `Verify`, `CRAP`)**:
 - **`TUnit`**: Source-generated, Native AOT-friendly runner (`[Arguments]`, `[MethodDataSource]`, `[NotInParallel]`) complementing `xUnit v3`.
 - **`AwesomeAssertions`**: Apache-2.0 drop-in alternative to commercial `FluentAssertions` v8+. Always verify exact API names (avoid stale v5.x hallucinated names).
 - **`Verify`**: Snapshot testing for structured JSON/OpenAPI/email contracts with deterministic scrubbing of GUIDs and timestamps.
 - **`CRAP` Score**: Prioritize tests where cyclomatic complexity intersects uncovered branches (never game coverage with `[Skip]` or empty asserts).

## Conditional Choices (`[ ]`)

| Option | Apply Only When | Do NOT Apply When |
| --- | --- | --- |
| Shared Container Fixture (Trade-Off) | Large suites amortizing DB startup via `ICollectionFixture` + `Respawn` / tx rollback | Global mutable singletons/schemas without clean reset |
| Contract Snapshot Tests (Trade-Off) | Public NuGet/OpenAPI/versioned JSON contracts | Volatile HTML/logs containing un-scrubbed IDs/timestamps/secrets |
| Specialized Testing Schools (Trade-Off) | `London` mocks on thin external adapters; `Reqnroll` BDD for stakeholder API specs; `CsCheck`/`FsCheck` PBT on parsers/codecs; `Stryker .NET` mutation ratchets; opt-in R-G-R / `TCR` | Mixing `Chicago` & `London` inside one project; running `Stryker .NET` per save; strict `TCR` auto-revert on multi-file agentic refactors |
| `BenchmarkDotNet` (Trade-Off) | Measuring real CPU/allocation regressions with `[MemoryDiagnoser]`, baseline comparison, and returning computed values (`Consumer`) | Micro-benchmarking I/O noise or Debug builds without dead-code elimination guards |

## Anti-Patterns (`[-]`)

- **Anti-Pattern -- `EF Core InMemory` as Sole DB Test**: Misses foreign keys, unique constraints, transactions, SQL collation, RLS, and LINQ translation errors.
- **Anti-Pattern -- `DateTime.UtcNow` + `Task.Delay` Unit Tests**: Slow, flaky CI failures under load.
- **Anti-Pattern -- Skipping ASP.NET Core Middleware / Auth Pipeline**: Direct handler calls miss missing `[Authorize]`, route bugs, and JSON binding defects.
- **Anti-Pattern -- Prose-Only Architecture Docs**: Wiki diagrams rot silently without `ArchUnitNET` gates.
- **Anti-Pattern -- Over-Mocked Interaction Tests & Mixing TDD Schools**: Tautological mocks shatter on refactors and drift from real collaborators.

## Minimal Snippets (.NET 8-10)

```csharp
// Classical (Chicago) state-based test + ArchUnitNET dependency gate
[Fact]
public void ApplyDiscount_GoldMember_ReturnsExpectedTotal()
{
    var service = new PricingService(new TierDiscountPolicy(), new TaxCalculator());
    var summary = service.Price(new Order([new LineItem("BK-1", 100m, 2)]), CustomerTier.Gold);
    Assert.Equal(160m, summary.SubtotalAfterDiscount);
}

Types().That().ResideInNamespaceMatching("^MyApp\\.Domain")
    .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching("^MyApp\\.Infrastructure"))
    .Check(arch);
```
