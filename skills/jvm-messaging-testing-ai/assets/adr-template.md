# ADR-NNN: JVM Messaging, Testing, Codegen & AI/MCP Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Runtime**: JVM (Java `21+` / Kotlin `2.x`) | Native Image / Panama FFM: `<fill>`
- **Scope**: Messaging | Resilience | Workflows/Actors | Codegen/Gates | Testing/OTel | Compose | AI/MCP

## Context & Decision Drivers

- Event/workflow profile (`Kafka` / `Temporal` / `Pekko` / `Agrona`): `<fill>`
- Static analysis & codegen needs (`KSP` / `KotlinPoet` / `NullAway` / `Detekt`): `<fill>`
- Testing & telemetry boundaries (`JUnit 5` / `Testcontainers` / `OTel`): `<fill>`
- UI or AI/MCP surface (`Compose Multiplatform` / `Spring AI` / `MCP Java SDK`): `<fill>`

## Considered Options

1. `<Messaging/Workflow: Kafka manual+DLQ / Temporal / Pekko / Agrona>`
2. `<Build & Quality: KSP isolating + KotlinPoet / NullAway JSpecify / Detekt coroutines>`
3. `<UI & AI: Compose shared/ + signing / Spring AI ChatClient / MCP async vs stateless>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: `Kafka` producers MUST enable idempotence with `acks=all` and bounded `max.in.flight`; consumers MUST use manual commits, `CooperativeStickyAssignor`, `read_committed`, and DLQ recovery.
- **REQ-02 (Where)**: WHERE `Temporal` or `Pekko` is used, workflows MUST isolate all non-determinism in activities, and actors MUST use typed `Behavior[T]` with bounded `restartWithBackoff`.
- **REQ-03 (Ubiquitous)**: `KSP` processors MUST declare minimal `Dependencies(aggregating = false/true, sources...)` (never `ALL_FILES`) using `KotlinPoet`; CI MUST run `NullAway` JSpecify mode and `Detekt` coroutine rules.
- **REQ-04 (Ubiquitous)**: CI `Testcontainers` MUST run ephemeral (local-only reuse); shared libraries MUST depend strictly on `opentelemetry-api`.
- **REQ-05 (Where)**: WHERE `Compose Multiplatform`, `Spring AI`, or `MCP Java SDK` is used, UI lives in `shared/` with early signing CI, `ChatClient` wires `ObservationRegistry` + `defaultAdvisors`, and the MCP SDK version is pinned.

## Sign-Off Gate

- [ ] User confirmed messaging, resilience, workflow determinism, and low-latency design.
- [ ] User confirmed KSP/analyzer gates, testing/OTel separation, Compose packaging, and AI/MCP transports.
- [ ] Ready to hand off to implementation.
