# .NET Testing & Mutation Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `TEST001` | `ERROR` | Anti-Pattern | `UseInMemoryDatabase` in test code | Replace with `Testcontainers` real DB + `WebApplicationFactory` |
| `TEST002` | `WARN` | Anti-Pattern | `Task.Delay` in tests | Inject `TimeProvider` and advance `FakeTimeProvider` |
| `TEST003` | `WARN` | Anti-Pattern | `DateTime.UtcNow` / `DateTime.Now` in tests | Use `FakeTimeProvider` with fixed starting timestamp |
| `TEST004` | `WARN` | Anti-Pattern | `Thread.Sleep` in tests | Replace with deterministic signal or `FakeTimeProvider` |
| `TEST005` | `WARN` | Anti-Pattern | Mockist `.Received` interaction check | Confirm repo consistently follows London TDD rather than mixing with Chicago TDD |
| `TEST006` | `WARN` | Best Practice | Test file with no obvious assertion tokens | Ensure every test verifies observable behavior or state |
| `TEST007` | `WARN` | Best Practice | `FluentAssertions` v8+ commercial-license reference in `.csproj`/`.props` | Confirm commercial license or migrate to Apache-2.0 `AwesomeAssertions` |
| `TEST008` | `WARN` | Best Practice | `TUnit` `[Test]` using blocking `.Result` / `.Wait` instead of `await Assert.That(...)` | Use async `await Assert.That(...)` to preserve `TUnit` concurrency |
| `TEST009` | `WARN` | Trade-Off | `Verify` snapshot (`Verifier.Verify`) missing scrubbing note or `.received.` file committed | Add scrubbers for dynamic timestamps/GUIDs and ignore `*.received.*` in `.gitignore` |
| `TEST010` | `WARN` | Best Practice | Test suite uses `OpenCover` / `coverlet` without `CRAP` risk-hotspot report config | Pair coverage with `ReportGenerator` CRAP score thresholds to surface untested complex code |

## Modern Testing & Quality Ecosystem

- **`TUnit`**: Source-generated, Native-AOT-friendly async-first test framework (`[Test]`, `[Arguments]`, `ClassDataSource`).
- **`AwesomeAssertions`**: Apache-2.0 drop-in fork alternative to commercially licensed `FluentAssertions` v8+.
- **`Verify`**: Snapshot testing for serialized DTOs, HTTP responses, and API surfaces (commit `*.verified.*`, ignore `*.received.*`).
- **`CRAP` Score**: Combines cyclomatic complexity with test coverage (`ReportGenerator` Risk Hotspots) to prioritize refactor/test debt.

## Mutation Testing (`Stryker .NET`)

Copy `assets/stryker-config.json` to your test root to run differential mutation testing on core domain projects (adjust thresholds to ratchet up over time).
