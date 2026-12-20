# JUnit 5, Kotest, MockK, Testcontainers, and OpenTelemetry

## Testing and OpenTelemetry Overview

## JUnit 5 Extensions, Testcontainers & OpenTelemetry API Separation

Source basis: (`junit-team/junit5 @ f94bf3e` `EPL-2.0`, `testcontainers/testcontainers-java @ d11cd85` `MIT`, `open-telemetry/opentelemetry-java @ 759962a` `Apache-2.0`).

### Composable JUnit 5 Extensions

- Implement focused `BeforeAllCallback`, `BeforeEachCallback`, `AfterEachCallback`, and `AfterAllCallback` extensions composed via `@ExtendWith(...)`.
- Avoid deep monolithic `AbstractIntegrationTest` inheritance hierarchies that couple unrelated test suites to every fixture, container, and Spring context.

### Ephemeral Testcontainers Integration Tests

- Verify persistence queries, SQL dialects, transactions, Kafka serialization, and migrations against real engines via `GenericContainer` or `ComposeContainer`.
- Avoid relying solely on in-memory fakes (such as H2 standing in for PostgreSQL) because dialect, locking, and constraint behavior diverges silently.
- **Conditional reuse**: Container reuse (`withReuse(true)`) is acceptable **only** in local developer inner loops for slow-booting engines. Never enable reuse in shared CI/CD pipelines or migration tests that require pristine database state.

### OpenTelemetry API vs SDK Separation

- Shared libraries and reusable modules must depend **strictly on `opentelemetry-api`** (`trace`, `metrics`, `logs`, `baggage`, `PropagatedSpan`).
- Leave SDK initialization, sampling strategy, batch processors, resource attributes, and OTLP exporter wiring exclusively to the application composition root / host.
- **Anti-pattern**: Bundling `opentelemetry-sdk` or exporter dependencies inside shared libraries causes transitive version conflicts and locks consumers into hardcoded telemetry backends and costs.

### Checklist

- [ ] Test helpers use composable JUnit 5 `@ExtendWith` callbacks instead of deep base classes.
- [ ] CI runs clean ephemeral `Testcontainers` against real engines (reuse disabled in CI).
- [ ] Reusable libraries depend solely on `opentelemetry-api` (zero SDK/exporter deps).

## JUnit 5, Testcontainers, and OTel API

## `JUnit 5`, `Testcontainers` & `opentelemetry-api` Split

Distilled from cross-source engineering best practices and official documentation.

### Composable `JUnit 5` Extensions

- Implement focused `BeforeAllCallback` / `BeforeEachCallback` / `AfterEachCallback` / `AfterAllCallback` extensions composed via **`@ExtendWith`**.
- Replaces brittle deep `AbstractIntegrationTest` inheritance hierarchies with orthogonal, reusable fixtures.

### `Testcontainers`: Clean CI vs Local Reuse

- Exercise real databases and brokers via `GenericContainer` / `ComposeContainer` so SQL dialect, tx, and wire-format bugs surface before prod.
- Allow container **reuse** only in slow local developer inner loops; **never** enable reuse in shared CI runners or migration tests requiring pristine state.

### Shared Library Telemetry Split

- Libraries depend **strictly** on `opentelemetry-api` (`trace`, `metrics`, `logs`, `baggage`, `PropagatedSpan`).
- Keep `opentelemetry-sdk`, sampling, batching, and OTLP exporter wiring strictly inside the application host.

## Kotest, MockK, Turbine, and Kover

## Kotlin Testing: `Kotest`, `MockK` & `Kover` Coverage

Distilled from `kotlin-testing` to complement `03-junit5-testcontainers-and-otel-api.md`.

### `Kotest` Spec Styles & Assertions

- Pick one consistent `Kotest` spec style per module (`StringSpec` for flat unit specs, `FunSpec` for grouped contexts, `BehaviorSpec` for `given`/`when`/`then` BDD specs) and use expressive matchers (`shouldBe`, `shouldBeSuccess`, `shouldBeFailure`).
- Use `kotest-property` (`checkAll`) for invariant-heavy parsers, validators, and numeric/codec round-trips.

```kotlin
class EmailValidatorTest : StringSpec({
    "valid email returns success" {
        validateEmail("user@example.com").shouldBeSuccess("user@example.com")
    }
    "blank email returns failure" {
        validateEmail("").shouldBeFailure()
    }
})
```

### `MockK` & Coroutine Stubbing

- Prefer fakes or real `Testcontainers` for persistence/brokers; use `MockK` (`mockk<Dep>`, `every`, `coEvery` for `suspend` functions, `slot<T>`, `coVerify`) at narrow external service boundaries.
- Test `Flow` emissions deterministically with `runTest` and `Turbine` (`flow.test { awaitItem; cancelAndIgnoreRemainingEvents }`) rather than `Thread.sleep`.

### `Kover` Coverage Gates

- Configure `kotlinx-kover` (`./gradlew koverHtmlReport koverVerify`) to enforce module coverage thresholds while excluding generated code (`*Generated*`, `di/*`, `ApplicationKt`).
