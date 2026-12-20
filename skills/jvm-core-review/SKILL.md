---
name: jvm-core-review
description: >-
  Read-only Pass 2 critic auditing Java 21+ (Spring Boot, Error Prone, Virtual
  Threads) and Kotlin (Ktor, Arrow-kt, IntelliJ Swing) code. USE FOR: Two-pass
  reviews of Actuator permitAll exposure, WebClient.Builder mutation,
  proxyBeanMethods bloat, high-cardinality metric tags, Ktor receive!! NPEs,
  discarded CompletableFuture returns, LockNotBeforeTry gaps, synchronized pinning,
  BigDecimal.equals, unbounded parMap, and Swing EDT violations. DO NOT USE FOR:
  F#/.NET reviews, C/C++/Rust reviews, or building new Spring/Ktor services.
license: MIT
allowed-tools: Read Grep Glob
compatibility: Java 21+ and Kotlin JVM (Spring Boot, Error Prone, Ktor, Arrow-kt, IntelliJ Swing); read-only Pass 2 audit with no execution.
metadata:
  style: review
  read-only: "true"
---

# Java 21+ & Kotlin JVM Core Two-Pass Critic

Read-only Pass 2 reviewer for core Java 21+ and Kotlin JVM services, libraries,
and IntelliJ Swing UI components. Pairs with the core JVM engineering guidance
and static gate scanner.

## Core safety and read-only rules

1. **Do not modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run `mvn`, `gradle`,
   `java`, or `kotlinc`.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before
   finalizing Pass 1 and Pass 2. For Spring and Kotlin refactoring reviews, also inspect
   [references/spring-kotlin-refactoring-checklist.md](references/spring-kotlin-refactoring-checklist.md).

## Two-pass review protocol

### Pass 1 -- Defect scan

- Inspect Spring `@Configuration`, `SecurityFilterChain`, Micrometer meters, and
  `WebClient.Builder` usage.
- Inspect Java `Lock` / `synchronized`, `CompletableFuture`, `BigDecimal`, and
  `ScopedValue` / `ThreadLocal` boundaries.
- Inspect Kotlin `!!` assertions, Ktor `receive` / `HttpClient` / `ByteReadChannel`,
  Arrow `Raise` / `Resource` / `parMap`, and Swing EDT / `ModalityState` / `Disposer`
  lifecycle handling.
- Record hits with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and
  observed evidence.

### Pass 2 -- Verification and minimal diff proposal

- Confirm compensating controls: `@AutoConfiguration(proxyBeanMethods = false)`,
  `.hasRole("ENDPOINT_ADMIN")`, Error Prone + NullAway enabled, `ReentrantLock` acquired
  immediately before `try/finally`, `receiveOrNull`, `resourceScope`, bounded
  `parMap(concurrency = N)`, and EDT-safe `render(state)`.
- Filter intentional safe exceptions (for example, public `/actuator/health` probes).
- Emit a verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal inline unified diffs
  without editing files on disk.

## Output contract

```markdown
## JVM Core Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Stack: <Spring Boot | Ktor | Arrow-kt | Java 21+ Core | IntelliJ Swing>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Actuator RBAC | `SecurityConfig.java:19` | `toAnyEndpoint().permitAll()` | Gate Actuator with `.hasRole("ENDPOINT_ADMIN")` |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <public `/actuator/health` probe kept and why>
```

## Top high-signal checks

| Severity | What triggers it | Preferred replacement |
| --- | --- | --- |
| `BLOCK` | Spring Actuator `toAnyEndpoint().permitAll()` exposing `/env` or `/heapdump` | Restrict to `.hasRole("ENDPOINT_ADMIN")` |
| `BLOCK` | Mutating shared `WebClient.Builder` across unrelated callers | `.clone()` per client or use `RestClient` |
| `BLOCK` | Ktor `receive(typeInfo)` / Kotlin `!!` / missing Java `@Nullable` + `NullAway` | `receiveOrNull`, `Raise`, `NullAway` |
| `BLOCK` | Discarded `CompletableFuture` or `lock.lock()` separated from `try/finally` | `FutureReturnValueIgnored` + `LockNotBeforeTry` |
| `BLOCK` | `BigDecimal.equals` or `new BigDecimal(double)` binary literal loss | `compareTo(...) == 0` + `String` constructors |
| `BLOCK` | Swing widget read/write off EDT or blocking I/O on EDT | Move work off EDT; marshal `render(state)` back |
| `CONCERNS` | `synchronized` around blocking I/O on JDK 21-23 Virtual Threads | `ReentrantLock` immediately before `try/finally` |
| `CONCERNS` | Unbounded `parMap` fan-out or high-cardinality Micrometer metric tags | `parMap(concurrency = N)`; trace-only high-card tags |
| `CONCERNS` | Default `proxyBeanMethods = true` or boxed `List<Double>` hot loops | `proxyBeanMethods = false`; primitive arrays / FFM |
