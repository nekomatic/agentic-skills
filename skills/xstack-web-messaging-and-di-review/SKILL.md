---
name: xstack-web-messaging-and-di-review
description: >-
  Read-only Pass 2 critic auditing cross-stack web APIs, message brokers, and
  dependency-injection containers (ASP.NET Core, FastAPI, Spring/Ktor, Kafka,
  RabbitMQ, NATS, Autofac, Scrutor, Dagger, Koin, Dishka). USE FOR: Two-pass reviews
  of missing Outbox/idempotent consumers, unbounded broker prefetch, poison-message
  retry loops, missing CORS/auth/rate-limits, captive DI dependencies, service-
  locator anti-patterns, unclosed scoped lifetimes, missing
  ValidateOnBuild/ValidateScopes, and non-LIFO async disposal. DO NOT USE FOR:
  relational/NoSQL databases or migrations, F# Giraffe syntax, or creating API/DI wiring (use the cross-stack web, messaging, and DI reference).
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Cross-stack (.NET <= 10, JVM, Python, Native C++/Rust); read-only Pass 2 audit (no execution)"
metadata:
  style: review
  domain: databases-web-messaging-and-di
  scope: cross-stack
  read-only: "true"
---

# Cross-Stack Web APIs, Messaging & DI Two-Pass Critic

Distilled from cross-source engineering best practices and official documentation.

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run servers, brokers, or DI codegen tools.
3. **Strict `.NET <= 10` cap**: Flag any post-.NET 10 target moniker.
4. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan
- Inspect HTTP API middleware/auth/timeouts/CORS/rate-limits, message consumers/producers (ack timing, idempotency, Outbox, DLQ, prefetch/backpressure), and DI container registrations (lifetimes, `ValidateOnBuild`/`ValidateScopes`, async disposal, service-locator calls, framework coupling).
- Record hits matching -- in [references/audit-rubric.md](references/audit-rubric.md) with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and evidence.

### Pass 2 -- Verification & Minimal Diff Proposal
- Check compensating controls: transactional Outbox + idempotent Inbox, bounded consumer prefetch + DLQ, explicit `ValidateOnBuild`/`ValidateScopes`, tagged/monotonic DI scopes (`ILifetimeScope`, `Dishka`), async LIFO disposal (`Autofac Disposer`), and compile-time graphs (`Dagger`, `Pure.DI`).
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal unified diffs inline without editing disk.

## Output Contract

```markdown
## Web, Messaging & DI Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Surface: <Web API | Messaging | DI Container>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Anti-Pattern | `Startup.cs:31` | Singleton captures scoped `DbContext` | Inject `IServiceScopeFactory` or align lifetime |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <DI-free manual composition root in Rust/F# kept and why>
```

## Top High-Signal Checks

| Rule | Severity | What Triggers It | Replacement (`BP`) |
| --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Non-idempotent consumer or dual-write DB + broker publish without Outbox | Atomic transactional Outbox + Inbox/idempotent consumer |
| Anti-Pattern | `BLOCK` | Auto-ack before processing completes or infinite poison-message retry loop | Manual ack after commit + capped retries + DLQ |
| Anti-Pattern | `BLOCK` | Wildcard CORS w/ credentials, missing auth, or unbounded HTTP request body | Strict origin allowlist, explicit auth, body/timeout limits |
| Anti-Pattern | `BLOCK` | Captive DI dependency (singleton holding scoped/disposable service) | Enable `ValidateScopes`/`ValidateOnBuild` or `IServiceScopeFactory` |
| Anti-Pattern | `BLOCK` | Unclosed DI child scopes leaking DB connections or non-LIFO teardown | `await using` child scopes + async LIFO disposer |
| Anti-Pattern | `CONCERNS` | Service-locator calls (`GetService`/`get`) hidden inside business logic | Explicit constructor/function injection at composition root |
| Anti-Pattern | `CONCERNS` | Unbounded broker prefetch causing OOM or missing graceful drain on shutdown | Bounded prefetch/concurrency + drain active messages |
| Anti-Pattern | `CONCERNS` | Business logic coupled directly to DI container annotations/attributes | Thin framework adapters; consider DI-free root in Rust/F# |
