# ADR-NNN: Java 21+ / Kotlin JVM Service Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Runtime**: Java `21+` | Kotlin `2.x` (JVM)
- **Scope**: Framework | Concurrency | Error Model | Static Gates | Numerics

## Context & Decision Drivers

- Primary language (Java 21+ / Kotlin / mixed): `<fill>`
- Workload profile (I/O-bound / streaming / CPU-heavy): `<fill>`
- Existing Spring / Ktor / enterprise starter investments: `<fill>`
- Strict numerical precision needs (`BigDecimal` / IEEE-754): `<fill>`

## Considered Options

1. `<Framework: Spring Boot (proxyBeanMethods=false) vs. Ktor>`
2. `<Concurrency: Virtual Threads (JEP 444) vs. Kotlin Coroutines vs. WebFlux>`
3. `<Errors: Arrow Raise<E> / Sealed Records vs. Exceptions>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: All Java builds MUST enforce Error Prone (`CheckReturnValue`, `FutureReturnValueIgnored`, `LockNotBeforeTry`, `BigDecimalEquals`, `FloatingPointLiteralPrecision`); Kotlin code MUST avoid `!!`.
- **REQ-02 (Where)**: WHERE Virtual Threads perform I/O under locks, the code MUST use `ReentrantLock` rather than pinning `synchronized` blocks.
- **REQ-03 (Ubiquitous)**: Actuator management endpoints MUST require explicit admin authorization (never `permitAll`), and Micrometer tags MUST stay low-cardinality.
- **REQ-04 (Ubiquitous)**: DTOs MUST be immutable (`record` / `data class` with `val`), and internal helpers MUST remain package-private / `internal`.

## Sign-Off Gate

- [ ] User confirmed framework (`Spring Boot` vs. `Ktor`) and concurrency model.
- [ ] User confirmed typed-error convention and static-analysis gates.
- [ ] Ready to hand off (`jvm-java-kotlin-engineering` / `jvm-java-kotlin-knowledge`).
