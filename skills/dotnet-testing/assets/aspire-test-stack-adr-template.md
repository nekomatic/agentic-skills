# ADR-NNN: Aspire Orchestration, Test Stack & Reactive/Monadic Boundary

- **Status**: Proposed (awaiting user sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Scope**: Local Orchestration | Test Runner & Assertions | Reactive / Result Boundary

## Context & Decision Drivers

- Team topology (`.NET`-centric vs. polyglot): `<fill>`
- Native AOT test requirement (Yes / No): `<fill>`
- Commercial package license policy (`FluentAssertions` v8+ allowed?): `<fill>`
- Stream semantics (event push vs. backpressured queue): `<fill>`

## Considered Options

1. `<Orchestration: Aspire AppHost vs. Docker Compose>`
2. `<Testing: TUnit + AwesomeAssertions + Verify vs. xUnit v3 + Shouldly>`
3. `<Reactive/Result: R3 vs. Rx .NET | ErrorOr/Dunet vs. custom LINQ monad vs. OneOf/FluentResults>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: All integration tests targeting orchestrated resources MUST resolve endpoints via `Aspire` service discovery or dynamic Testcontainers ports (zero hardcoded `localhost` ports).
- **REQ-02 (Ubiquitous)**: All assertion libraries MUST comply with the repository's OSS license policy (prefer `AwesomeAssertions` or `Shouldly` over unapproved commercial licenses).
- **REQ-03 (Event-Driven)**: WHEN a `Verify` snapshot captures dynamic IDs, timestamps, or auth tokens, the test harness MUST scrub them deterministically before comparing or committing `.verified.*` artifacts.
- **REQ-04 (Where)**: WHERE a stream requires bounded backpressure between producer and consumer, the design MUST use `Channel.CreateBounded<T>` rather than push-only `R3` or `Rx .NET`.
- **REQ-05 (Ubiquitous)**: Each bounded context MUST commit to exactly one expected-error representation (`ErrorOr`, `Dunet`, `OneOf`, `FluentResults`, or a documented custom LINQ monad).

## Sign-Off Gate

- [ ] User confirmed orchestration choice (`Aspire` vs. Compose) and isolation model.
- [ ] User confirmed test runner, assertion license, and `Verify` scrubber policy.
- [ ] User confirmed single reactive and result/monad convention per bounded context.
- [ ] Ready to hand off (`dotnet-aspire-and-modern-csharp` / `dotnet aspire` / `TUnit and modern testing` / `r3 reactive extensions`).
