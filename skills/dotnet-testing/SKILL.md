---
name: dotnet-testing
description: >-
  Design, write, and stabilize .NET 8-10 automated tests and observability probes
  across TUnit, xUnit v2/v3, Aspire integration tests, Testcontainers, Respawn,
  Playwright, Reqnroll BDD, PactNet contracts, WireMock.Net, Moq, NSubstitute,
  AutoFixture, Bogus, Verify snapshots, FakeTimeProvider, ArchUnitNET, and
  System.IO.Abstractions. USE FOR: unit/integration/E2E/contract test suites, AOT
  source-gen testing, flaky-test elimination, OpenTelemetry sampling, and health
  probes. DO NOT USE FOR: executing strict TDD or TCR step cycles, running Python
  static CI gates, or .NET 11+ previews.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12-14); static guidance and reference skeletons"
metadata:
  style: tech
---

# .NET Testing & Observability Strategy

This skill carries the `.NET 8--10` testing, test-double, contract, E2E, snapshot,
architecture-fitness, and observability probe knowledge. It covers TUnit, xUnit v2/v3,
WebApplicationFactory, Testcontainers and Respawn, Playwright for .NET, Reqnroll/BDD,
PactNet consumer/provider contracts, WireMock.Net, Moq vs NSubstitute and fakes,
AutoFixture and Bogus, `System.IO.Abstractions`, `FakeTimeProvider`, `Verify`,
`ArchUnitNET`, `Stryker .NET`, OpenTelemetry sampling, and Kubernetes health probes.

## How to use this skill

1. Identify the target framework (`net8.0`, `net9.0`, or `net10.0`), existing test
   runner (`TUnit` or `xUnit`), and whether Docker/emulators are available in CI. Read
   the **Target baseline and licensing boundary** and **mental model** below first.
2. Select the single most specific reference from the **Capability index** and read it
   before editing test code or fixtures.
3. Open the matching folder under `examples/` for end-to-end test, fixture, stub-server,
   and contract wiring shapes.
4. Before declaring any testing or observability task done, walk the **Pre-flight checklist**.

Do not mix conflicting runners or opposing TDD schools in one test assembly without
explicit justification. Never replace real SQL constraint or auth checks with EF Core
InMemory fakes.

## Target baseline and licensing boundary

- Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12--14`) exclusively; exclude `.NET 11+`.
- Verify assertion-library licensing: prefer Apache-2.0 `AwesomeAssertions` or MIT
  `Shouldly` (or built-in `TUnit` `Assert.That`) instead of unexpected upgrades to
  commercial `FluentAssertions` v8+.
- Never use `Task.Delay`, `Thread.Sleep`, or ambient `DateTime.UtcNow` in unit tests;
  inject `TimeProvider` and advance `FakeTimeProvider`.
- Keep test-only shortcuts (`EphemeralDataProtectionProvider`, stub handlers, relaxed
  options) strictly inside `*.Tests` assemblies -- never inside production `Program.cs`.
- Bundled examples are static reference skeletons only; do not claim test execution
  without running `dotnet test` in a buildable project with required containers.

## Mental model -- five invariants you must hold

1. **Test real boundaries when boundaries are the risk.** EF Core InMemory skips unique
   indexes, foreign keys, locks, and SQL translation. Use pinned `Testcontainers`
   images (never `:latest`) plus `Respawn` or isolated schemas, and drive HTTP routes
   through `WebApplicationFactory` rather than invoking controller methods directly.
2. **Control time, randomness, and the filesystem.** Flaky tests come from hidden
   ambient inputs. Inject `TimeProvider` (`FakeTimeProvider`), deterministic seeds for
   `Bogus`/`FsCheck`, and `IFileSystem` (`MockFileSystem`) for disk I/O logic.
3. **Prefer one consistent runner and assertion style per assembly.** Mixing `xUnit`
   and `TUnit` or scattering `Moq` and `NSubstitute` in one project fragments fixtures,
   parallelism controls, and analyzer rules.
4. **Mocks prove choreography, not correctness.** Heavy mocking couples tests to
   private structure and hides contract drift. Use real collaborators by default and
   pair mocked outbound ports with contract (`PactNet`), `WireMock.Net`, or real
   integration tests.
5. **Split liveness from readiness and sample telemetry safely.** Wiring a DB-checking
   `/health` endpoint to a Kubernetes `livenessProbe` causes cascading pod restarts.
   Use `/healthz/live` (`_ => false`), `/healthz/ready` (tagged checks), TLS OTLP, and
   ratio/tail sampling in production.

## Capability index

### Testing Strategy, Observability, Health Probes & Architecture
- [01_strategy_arch_decision_matrix.md](references/01_strategy_arch_decision_matrix.md): Choosing unit, integration, contract, E2E, property, and mutation layers.
- [01_strategy_aspire_decision_matrix.md](references/01_strategy_aspire_decision_matrix.md): Aligning Aspire AppHost tests with `Testcontainers` and fast unit suites.
- [01_strategy_know_01_opentelemetry_and_finops_sampling.md](references/01_strategy_know_01_opentelemetry_and_finops_sampling.md): OTLP TLS, explicit source allowlists, and FinOps head/tail sampling.
- [01_strategy_know_02_health_probes_and_graceful_shutdown.md](references/01_strategy_know_02_health_probes_and_graceful_shutdown.md): Split liveness/readiness probes, `preStop`, and `ShutdownTimeout`.
- [01_strategy_know_03_testcontainers_and_webapplicationfactory.md](references/01_strategy_know_03_testcontainers_and_webapplicationfactory.md): Real DB fidelity with `WebApplicationFactory` and container reuse.
- [01_strategy_know_04_faketimeprovider_and_chicago_tdd.md](references/01_strategy_know_04_faketimeprovider_and_chicago_tdd.md): Deterministic clock testing and state-based collaboration principles.
- [01_strategy_know_05_london_bdd_pbt_mutation_and_archunit.md](references/01_strategy_know_05_london_bdd_pbt_mutation_and_archunit.md): Interaction testing, BDD, property-based tests, mutation, and `ArchUnitNET`.
- [01_strategy_know_06_antipatterns_and_flake_diffs.md](references/01_strategy_know_06_antipatterns_and_flake_diffs.md): Flaky sleeps, InMemory DBs, `BREACH` compression, and probe diffs.
- [01_strategy_ref_opentelemetry_finops_health_and_shutdown.md](references/01_strategy_ref_opentelemetry_finops_health_and_shutdown.md): Compact lookup for OTel FinOps, health checks, and graceful drain.
- [01_strategy_ref_testing_pyramid_testcontainers_and_architecture_tests.md](references/01_strategy_ref_testing_pyramid_testcontainers_and_architecture_tests.md): Compact lookup for pyramid ratios, fixtures, and architecture rules.
- [01_strategy_style_style_rules.md](references/01_strategy_style_style_rules.md): RFC 2119 naming, determinism, assertion, and snapshot hygiene rules.
- [01_strategy_obs_phase_checklists.md](references/01_strategy_obs_phase_checklists.md): Observability readiness and production probe checklists.

### TUnit, Modern Assertions, Verify, Property & Mutation Testing
- [02_tunit_01_tunit_fundamentals_and_assertions.md](references/02_tunit_01_tunit_fundamentals_and_assertions.md): `TUnit` `[Test]`, async `await Assert.That(...)`, lifecycle hooks, and AOT support.
- [02_tunit_02_tunit_data_driven_aot_and_parallel.md](references/02_tunit_02_tunit_data_driven_aot_and_parallel.md): `[Arguments]`, `[ClassDataSource]`, parallel limits, and Native AOT execution.
- [02_tunit_03_awesomeassertions_migration_and_fluent.md](references/02_tunit_03_awesomeassertions_migration_and_fluent.md): Migrating cleanly to Apache-2.0 `AwesomeAssertions` or `Shouldly`.
- [02_tunit_04_verify_snapshots_and_email_scrubbing.md](references/02_tunit_04_verify_snapshots_and_email_scrubbing.md): `Verify` `.verified.*` baselines, `.gitignore` for `*.received.*`, and scrubbers.
- [02_tunit_05_bogus_autofixture_and_nsubstitute.md](references/02_tunit_05_bogus_autofixture_and_nsubstitute.md): Deterministic `Bogus` datasets, `AutoFixture`, and `NSubstitute` patterns.
- [02_tunit_06_fscheck_cscheck_property_testing.md](references/02_tunit_06_fscheck_cscheck_property_testing.md): Property-based testing parsers, codecs, and invariants with `FsCheck`/`CsCheck`.
- [02_tunit_07_crap_score_and_stryker_gates.md](references/02_tunit_07_crap_score_and_stryker_gates.md): `ReportGenerator` CRAP risk hotspots and `Stryker .NET` mutation ratchets.
- [02_tunit_08_flaky_skip_and_hallucination_diffs.md](references/02_tunit_08_flaky_skip_and_hallucination_diffs.md): Eliminating empty tests, undocumented `[Skip]`, and fake green assertions.
- [02_tunit_aspire_phase_checklists.md](references/02_tunit_aspire_phase_checklists.md): Adoption checklist for pairing `TUnit` with Aspire integration hosts.

### xUnit v2 / v3
- [03_xunit_xunit.md](references/03_xunit_xunit.md): Core `xUnit` v2/v3 architecture, `[Fact]`/`[Theory]`, and runner differences.
- [03_xunit_patterns.md](references/03_xunit_patterns.md): Fixtures (`IClassFixture`/`ICollectionFixture`), output helpers, and async lifecycle.
- [03_xunit_anti_patterns.md](references/03_xunit_anti_patterns.md): Shared mutable state, blocking `.Result`, constructor I/O, and ordering pitfalls.

### Testcontainers, Respawn & ArchUnitNET
- [04_testcontainers_01_container_builders_and_wait_strategies.md](references/04_testcontainers_01_container_builders_and_wait_strategies.md): Pinned images, readiness wait strategies, and port/network isolation.
- [04_testcontainers_02_webapplicationfactory_and_auth_tests.md](references/04_testcontainers_02_webapplicationfactory_and_auth_tests.md): `WebApplicationFactory` wiring, fake JWT test schemes, and `401`/`403` coverage.
- [04_testcontainers_03_respawn_and_fixture_reuse.md](references/04_testcontainers_03_respawn_and_fixture_reuse.md): Fast shared DB containers with `Respawn` table resets between tests.
- [04_testcontainers_04_migrations_flyway_and_networks.md](references/04_testcontainers_04_migrations_flyway_and_networks.md): Running EF/Flyway migrations once per container fixture and Docker networks.
- [04_testcontainers_05_emulators_messaging_and_cloud.md](references/04_testcontainers_05_emulators_messaging_and_cloud.md): Containerized brokers and cloud emulators (RabbitMQ, LocalStack, Azurite).
- [04_testcontainers_06_archunitnet_layer_and_solid_rules.md](references/04_testcontainers_06_archunitnet_layer_and_solid_rules.md): Executable Clean/Hexagonal/layer dependency rules with `ArchUnitNET`.
- [04_testcontainers_07_archunitnet_runners_and_limitations.md](references/04_testcontainers_07_archunitnet_runners_and_limitations.md): Running `ArchUnitNET` across test runners and static-IL limitations.
- [04_testcontainers_08_antipatterns_and_flake_diffs.md](references/04_testcontainers_08_antipatterns_and_flake_diffs.md): `:latest` tags, missing waits, leaked fixtures, and port-collision diffs.

### E2E, BDD, Contract & HTTP Stub Servers
- [05_playwright_guide.md](references/05_playwright_guide.md): Playwright for .NET locators, web-first assertions, traces, and CI sharding.
- [05_reqnroll_guide.md](references/05_reqnroll_guide.md): Reqnroll Gherkin feature bindings, scenario contexts, hooks, and DI setup.
- [05_bdd_guide.md](references/05_bdd_guide.md): Behavior-driven specification discipline keeping Gherkin declarative and focused.
- [05_pact_guide.md](references/05_pact_guide.md): PactNet consumer-driven contract generation, provider verification, and broker checks.
- [05_wiremock_guide.md](references/05_wiremock_guide.md): WireMock.Net HTTP stubbing, dynamic port allocation, and request verification.

### Test Doubles, Data Builders & Filesystem Abstraction
- [06_moq_guide.md](references/06_moq_guide.md): Moq setup/verification syntax, strict vs loose tradeoffs, and migration to fakes/`NSubstitute`.
- [06_autofixture_guide.md](references/06_autofixture_guide.md): AutoFixture specimen customization, recursion guards, and minimal builder usage.
- [06_io_abstractions_guide.md](references/06_io_abstractions_guide.md): `System.IO.Abstractions` (`IFileSystem` / `MockFileSystem`) for deterministic disk tests.

## Common task playbooks

- **Stand up AOT-friendly `TUnit` + `Testcontainers` tests**: Read `02_tunit_01_tunit_fundamentals_and_assertions.md` and `04_testcontainers_03_respawn_and_fixture_reuse.md`, then inspect `examples/tunit_aspire_testcontainers/`.
- **Add consumer-driven HTTP contracts on `xUnit v3`**: Read `03_xunit_patterns.md` and `05_pact_guide.md`, then inspect `examples/xunit_v3_contract_pact/`.
- **Build reliable Playwright E2E + `WireMock.Net` stub tests**: Read `05_playwright_guide.md` and `05_wiremock_guide.md`, then inspect `examples/playwright_wiremock_e2e/`.
- **Eliminate real-disk flakiness with `MockFileSystem` + `AutoFixture`**: Read `06_io_abstractions_guide.md` and `06_autofixture_guide.md`, then inspect `examples/mockfilesystem_autofixture/`.
- **Split Kubernetes probes and tune OTel sampling**: Read `01_strategy_know_01_opentelemetry_and_finops_sampling.md` and `01_strategy_know_02_health_probes_and_graceful_shutdown.md`.

## Pre-flight checklist before declaring work done

- [ ] Target TFM is `net8.0`, `net9.0`, or `net10.0` (zero `.NET 11+`).
- [ ] Zero `UseInMemoryDatabase` calls where SQL constraints, transactions, or query translation matter.
- [ ] Zero `Task.Delay`, `Thread.Sleep`, or ambient `DateTime.UtcNow`/`DateTime.Now` inside unit tests (`FakeTimeProvider` used).
- [ ] `TUnit` assertions use `await Assert.That(...)` with zero blocking `.Result`/`.Wait()`.
- [ ] Container images use pinned tags/digests (never `:latest`) and explicit readiness wait strategies.
- [ ] `Verify` snapshot tests scrub volatile fields and ignore `*.received.*` in `.gitignore`.
- [ ] Assertion packages respect OSS licensing (`AwesomeAssertions`/`Shouldly` or built-in assertions).
- [ ] `ArchUnitNET` enforces key layer/dependency boundaries in CI rather than relying on docs alone.
- [ ] Production OTLP uses TLS with explicit `AddSource`/`AddMeter` allowlists and ratio/tail sampling (zero PII tags).
- [ ] Kubernetes `livenessProbe` targets `/healthz/live` (`_ => false`); `readinessProbe` targets `/healthz/ready`.

## Conventions used across this skill

- "CRAP" = Change Risk Anti-Patterns score combining cyclomatic complexity and branch coverage.
- "Sut" = System Under Test.
- "Scrubber" = `Verify` rule neutralizing timestamps, GUIDs, ports, or machine paths before snapshot comparison.
- Example files target `.NET 8--10`, omit `null!`/`default!`/`!.`, and pass explicit `CancellationToken`.

## Where to look inside this skill

- `references/` -- 40 category-prefixed deep dives (`01_strategy_*`, `02_tunit_*`, `03_xunit_*`, `04_testcontainers_*`, `05_*`, `06_*`).
- `assets/testing-obs-adr-template.md` and `assets/aspire-test-stack-adr-template.md` -- ADR templates for test stack and observability decisions.
- `examples/README.md` -- index pairing each original `.NET 8--10` example skeleton with its reference doc.
- `examples/tunit_aspire_testcontainers/` -- `TUnit` async assertions with a shared pinned PostgreSQL fixture.
- `examples/xunit_v3_contract_pact/` -- `xUnit v3` client + PactNet consumer contract skeleton.
- `examples/playwright_wiremock_e2e/` -- Playwright web-first E2E test paired with dynamic `WireMock.Net` stubbing.
- `examples/mockfilesystem_autofixture/` -- `IFileSystem` / `MockFileSystem` unit test with deterministic data generation.
