# JVM Ecosystem: KSP, Analyzers, Testing, OpenTelemetry, Compose UI & AI/MCP

- **Domain**: `jvm-ecosystem` (Domain 27, Stage 3 -- Doc 4/4)
- **Target Scope**: JVM (Java `21+` / Kotlin `2.x`) -- KSP & `KotlinPoet`, `NullAway` + JSpecify, `Detekt` coroutines, `JUnit 5`, `Testcontainers`, `OpenTelemetry Java`, `Compose Multiplatform`, `Spring AI`, and `MCP Java SDK`
- **Side**: Build/Codegen, Analyzers, Testing, Observability, Desktop UI & AI/MCP Services
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-033/01` (`P01`--`P10`), `INV-034/01` (`P01`--`P08`)
- **Cross-Links**: [`java-and-kotlin-jvm.md`](../idioms/java-and-kotlin.md) (Subject C)

---

## 1. Context & When to Apply

Use this guide when hardening JVM build-time code generation, static safety
gates, integration tests, telemetry boundaries, cross-platform desktop UIs, and
LLM/MCP integrations. All `10` underlying repositories are permissive OSS
(`Apache-2.0`, `MIT`, `EPL-2.0`) and inspected strictly read-only. Snippets
below are minimal, **original** illustrations.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Incremental KSP `CodeGenerator.createNewFile` with `Dependencies(aggregating)` | `INV-033` `P01` | Isolating `aggregating = false` rebuilds only changed files (`P3/P4`). |
| `BP-02` | `[+]` | Type-safe source generation via `KotlinPoet` builders | `INV-033` `P03` | Guarantees valid imports, escaping, and nullability markers (`P1/P4`). |
| `BP-03` | `[+]` | `NullAway` JSpecify mode (`@NullMarked` + `@Nullable`) | `INV-033` `P04` | Fast compile-time null-safety across Java boundaries (`P1/P2/P3`). |
| `BP-04` | `[+]` | `Detekt` coroutine rules (`GlobalCoroutineUsage`, `InjectDispatcher`) | `INV-033` `P05`/`P06` | Prevents leaked global scopes and makes `runTest` deterministic (`P1/P4`). |
| `BP-05` | `[+]` | Composable JUnit 5 lifecycle callbacks (`@ExtendWith`) | `INV-033` `P07` | Replaces brittle deep abstract test base-class hierarchies (`P4/P5`). |
| `BP-06` | `[+]` | Ephemeral `Testcontainers` integration tests on real engines | `INV-033` `P08` | Eliminates drift between in-memory fakes and production DBs/brokers (`P1/P5`). |
| `BP-07` | `[+]` | Library dependency strictly on `opentelemetry-api` | `INV-033` `P10` | Keeps sampling, batching, and OTLP exporters strictly in the host (`P4/P5`). |
| `BP-08` | `[+]` | Compose Multiplatform `shared/` UI + native packaging/signing pipeline | `INV-034` `P01`/`P02` | Isolates thin platform shells and catches signing/notarization early (`P4/P5`). |
| `BP-09` | `[+]` | `Spring AI` `ChatClient` + `ObservationRegistry` + `defaultAdvisors` | `INV-034` `P03`--`P05` | Unifies LLM tracing, separates `call()` vs `stream()`, centralizes guardrails (`P1/P2/P5`). |
| `BP-10` | `[+]` | MCP Java SDK `McpServer.async` streamable vs `sync` stateless transports | `INV-034` `P06`/`P07` | Fits reactive streaming and sticky-session-free horizontal scaling (`P1/P3/P5`). |
| `CP-01` | `[ ]` | `Testcontainers` reuse in local dev loops vs clean ephemeral CI | `INV-033` `P09` | Speeds local iteration; never enable reuse in shared CI isolation (`P1/P5`). |
| `CP-02` | `[ ]` | Pinning MCP Java SDK `server` vs `modern/server` package surface | `INV-034` `P08` | Transitional dual package surface; pin version and review release notes (`P4/P5`). |
| `AP-01` | `[-]` | Using `Dependencies.ALL_FILES` in incremental KSP processors | `INV-033` `P02` | Forces full invalidation on every source edit, erasing incremental wins (`P3`). |
| `AP-02` | `[-]` | `GlobalScope.launch`/`async` & hardcoded `Dispatchers.IO`/`Default` | `INV-033` `P05`/`P06` | Leaks coroutines past caller lifetimes and breaks deterministic tests (`P1/P4`). |
| `AP-03` | `[-]` | Raw string-concatenated codegen & OTel SDK coupling in libraries | `INV-033` `P03`/`P10` | Emits broken/injection-prone sources and locks consumers to one exporter (`P2/P4`). |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+] BP-01`: Incremental KSP `Dependencies` (`google/ksp @ f06db5a`)
- **Why Best Practice**: Passing `Dependencies(aggregating = false, sourceFile)` to `codeGenerator.createNewFile(...)` tells KSP a generated file depends on exactly one source file (isolating mode), matching Roslyn `IIncrementalGenerator` semantics. Reserve `aggregating = true` strictly for processors combining multiple inputs into a single registry output.
- **Why Not Alternatives**: `Dependencies.ALL_FILES` triggers full processor invalidation on any unrelated edit (`AP-01`).

### `[+] BP-02`: Structured Codegen via `KotlinPoet` (`square/kotlinpoet @ 8edf5f0`)
- **Why Best Practice**: `KotlinPoet` builders manage imports, identifier escaping, indentation, and Kotlin nullability markers automatically, eliminating malformed output and subtle string-interpolation bugs (`AP-03`).
- **Why Not Alternatives**: Hand-rolled string templates drift when packages, keywords, or generics change.

### `[+] BP-03`: `NullAway` + JSpecify Null-Safety (`uber/NullAway @ 8d96759`)
- **Why Best Practice**: Enabling `NullAway` JSpecify mode (`@NullMarked` package boundaries + `org.jspecify.annotations.Nullable`) brings low-overhead compile-time null-safety to Java codebases comparable to C# `<Nullable>enable</Nullable>`.
- **Why Not Alternatives**: Heavy SMT static analyzers slow every compile; unannotated Java leaks NPEs into Kotlin and service boundaries.

### `[+] BP-04`: `Detekt` Coroutine Hygiene (`detekt/detekt @ c4a2073`)
- **Why Best Practice**: Enforce `GlobalCoroutineUsage` and `InjectDispatcher` in CI so coroutines stay bound to structured lifetimes and accept an injected `CoroutineDispatcher` (defaulting to `Dispatchers.IO` / `Dispatchers.Default`) for deterministic `runTest` scheduling.
- **Why Not Alternatives**: Manual code review misses leaked `GlobalScope` launches and untestable hardcoded dispatchers (`AP-02`).

### `[+] BP-05`: Composable JUnit 5 Extension Callbacks (`junit-team/junit5 @ f94bf3e`)
- **Why Best Practice**: Implement focused `BeforeAllCallback` / `BeforeEachCallback` / `AfterEachCallback` / `AfterAllCallback` extensions composed with `@ExtendWith` so test capabilities mix orthogonally without fragile inheritance trees.
- **Why Not Alternatives**: Monolithic `AbstractIntegrationTest` base classes couple unrelated suites to every fixture.

### `[+] BP-06`: Ephemeral `Testcontainers` Integration Tests (`testcontainers-java @ d11cd85`)
- **Why Best Practice**: Exercise real databases and brokers via `GenericContainer` / `ComposeContainer` so SQL dialect, transaction, and serialization bugs surface before production.
- **Why Not Alternatives**: In-memory fakes diverge silently from production engines.

### `[+] BP-07`: Vendor-Neutral `opentelemetry-api` Separation (`opentelemetry-java @ 759962a`)
- **Why Best Practice**: Libraries depend solely on `opentelemetry-api` (`trace`, `metrics`, `logs`, `baggage`, `PropagatedSpan`), leaving SDK lifecycle, sampling, batching, and OTLP exporter wiring to the application host.
- **Why Not Alternatives**: Bundling `opentelemetry-sdk` in shared libraries creates dependency conflicts and hardcodes exporter costs (`AP-03`).

### `[+] BP-08`: Compose Multiplatform `shared/` Module & Native Signing (`compose-multiplatform @ 68f7214`)
- **Why Best Practice**: Keep composables, state holders, and resources inside `shared/`, leaving thin `desktopApp` / `androidApp` / `iosApp` entrypoints. Wire native installer packaging and macOS signing/notarization into CI early rather than at launch.
- **Why Not Alternatives**: Late packaging discovery stalls desktop releases on certificate, entitlement, and notarization failures.

### `[+] BP-09`: `Spring AI` Observable `ChatClient` & Advisors (`spring-ai @ 2d24f3c`)
- **Why Best Practice**: Construct `ChatClient.builder(chatModel, observationRegistry, ...)` with Micrometer/OTel observability enabled, use `call()` vs reactive `stream()` explicitly, and centralize RAG context, memory, logging, and safety checks inside `defaultAdvisors` / `AdvisorParams`.
- **Why Not Alternatives**: Ad-hoc prompt string concatenation scatters telemetry and skips consistent safety guardrails.

### `[+] BP-10`: MCP Java SDK Async Streamable & Stateless Transports (`java-sdk @ dbb9092`)
- **Why Best Practice**: Use `McpServer.async(McpStreamableServerTransportProvider)` for reactive streamable HTTP servers and `McpServer.sync(McpStatelessServerTransport)` for horizontally scaled stateless deployments without sticky sessions.
- **Why Not Alternatives**: Stateful session-bound servers hinder autoscaling and rolling restarts.

```kotlin
// Original minimal example: isolating KSP output + KotlinPoet + injected dispatcher
class SampleService(private val ioDispatcher: CoroutineDispatcher = Dispatchers.IO) {
    suspend fun load(id: String): String = withContext(ioDispatcher) { id }
}
// In KSP processor:
// codeGenerator.createNewFile(Dependencies(aggregating = false, sourceFile), pkg, name)
```

```java
// Original minimal example: Spring AI ChatClient with ObservationRegistry & default advisor
ChatClient client = ChatClient.builder(chatModel, observationRegistry)
        .defaultAdvisors(guardrailAdvisor)
        .build();
String reply = client.prompt().user(userInput).call().content();
```

### `[ ] CP-01`: `Testcontainers` Reuse in Local Dev Only (`INV-033` `P09`)
- **Apply Only When**: Local developer inner loops with slow container startup.
- **Do NOT Apply When**: CI/CD pipelines, multi-tenant runners, or schema-migration tests requiring pristine state.
- **Why Conditional**: Trades strict isolation for faster local feedback loops.

### `[ ] CP-02`: MCP Java SDK `server` vs `modern/server` Surface (`INV-034` `P08`)
- **Apply Only When**: Integrating `modelcontextprotocol/java-sdk` during its transitional API window.
- **Do NOT Apply When**: Unpinned dynamic version ranges (`+`/`LATEST`).
- **Why Conditional**: Pin exact SDK versions and audit release notes before migrating between `server` and `modern/server`.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

- **`[-] AP-01` (`Dependencies.ALL_FILES` in KSP)**: Disables incremental compilation across the entire module (`google/ksp @ f06db5a`, `CodeGenerator.kt` L225). **Replace With**: Explicit `Dependencies(aggregating = false, source)` for 1:1 generators or scoped `aggregating = true` source lists.
- **`[-] AP-02` (`GlobalScope` & Hardcoded Dispatchers)**: Leaks background work beyond caller cancellation and makes coroutine tests flaky (`detekt/detekt @ c4a2073`, `GlobalCoroutineUsage.kt`, `InjectDispatcher.kt`). **Replace With**: Structured `CoroutineScope` + injected `CoroutineDispatcher`.
- **`[-] AP-03` (Raw String Codegen & Library OTel SDK Coupling)**: Introduces syntax/escaping defects and forces transitive exporter dependencies onto consumers (`square/kotlinpoet`, `opentelemetry-java`). **Replace With**: `KotlinPoet` builders and `opentelemetry-api`-only library deps.

---

## 5. Production Hardening & Review Checklist

- [ ] KSP processors declare minimal `Dependencies(aggregating = false/true, sources...)` (zero `ALL_FILES`).
- [ ] Generated Kotlin code uses `KotlinPoet` builders (zero raw template concatenation).
- [ ] Java modules run `NullAway` in JSpecify mode with `@NullMarked` package boundaries.
- [ ] Kotlin CI enforces `Detekt` `GlobalCoroutineUsage` and `InjectDispatcher`.
- [ ] Integration suites compose JUnit 5 `@ExtendWith` callbacks and run clean ephemeral `Testcontainers` in CI.
- [ ] Shared libraries depend strictly on `opentelemetry-api` (no SDK/exporter deps).
- [ ] Compose Multiplatform apps isolate `shared/` UI and automate native packaging/signing early.
- [ ] `Spring AI` `ChatClient` wires `ObservationRegistry`, `defaultAdvisors`, and explicit `call()` vs `stream()`.
- [ ] `MCP Java SDK` version is pinned; stateless deployments use `McpStatelessServerTransport`.

---

## 6. Source Citations

- Rubric: [`../methodology.md`](../../methodology.md)
- Stage 2 Evidence: `INV-033/01`, `INV-034/01`
- Cross-Domain: [`java-and-kotlin-jvm.md`](../idioms/java-and-kotlin.md)
