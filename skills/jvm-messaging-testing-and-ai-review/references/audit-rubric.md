# JVM Messaging, Resilience, Testing, Compose & AI/MCP Audit Rubric

## Severity Rules

- **`BLOCK`**: Lost/duplicated domain messages, retry-storm outages, unsandboxed AI tool execution, or leaked prompts/secrets in telemetry.
- **`CONCERNS`**: Broken Resilience4j stacking, bogus JMH numbers, broken KSP incremental builds, flaky sleep tests, or Compose recomposition bugs.
- **`INFO`**: Clean dead-letter routing, `Blackhole.consume`, `Testcontainers`, `LaunchedEffect`, read-only MCP tools.

## Rule Catalog

### -- Early Auto-Commit or Missing Idempotency (`BLOCK`)
- **Look for**: Kafka `enable.auto.commit=true` or RabbitMQ auto-ack enabled before DB persistence completes; missing deduplication key.
- **Fix**: Ack/commit strictly after durable write and deduplicate via Inbox/idempotency key; route poison messages to DLQ.

### -- Unbounded / Non-Idempotent Retries (`BLOCK`)
- **Look for**: Retrying `POST`/payment/write calls without idempotency keys, or retries lacking exponential backoff + jitter + max attempts.
- **Fix**: Limit retries to idempotent operations with capped attempts, jittered backoff, and circuit breaking.

### -- Unsandboxed AI/MCP Tools or Prompt Leakage (`BLOCK`)
- **Look for**: Executing arbitrary shell/SQL/URLs from LLM tool arguments, or logging full prompts/PII/API keys into OTel spans or console logs.
- **Fix**: Enforce strict parameter schemas + allowlists outside the model and disable sensitive prompt logging in production.

### -- Misordered Resilience4j Decorators (`CONCERNS`)
- **Look for**: `Retry` stacked without a `CircuitBreaker` or `TimeLimiter`, or `Bulkhead` omitted around slow downstream dependencies.
- **Fix**: Order decorators intentionally (`Retry` -> `CircuitBreaker` -> `RateLimiter` -> `Bulkhead` -> `TimeLimiter`).

### -- Bogus `JMH` Microbenchmarks (`CONCERNS`)
- **Look for**: Timing code with `System.nanoTime` loops, ignoring return values (dead-code elimination), or running `forks = 0` without warmup.
- **Fix**: Return computed values or pass to `Blackhole.consume`; configure JVM forks and warmup iterations.

### -- Incorrect KSP Incremental `Dependencies` (`CONCERNS`)
- **Look for**: Using `Dependencies.ALL_FILES` unnecessarily or omitting originating `KSFile` references from generated outputs.
- **Fix**: Specify precise `aggregating` vs isolating `Dependencies` for sound incremental compilation.

### -- Flaky `Thread.sleep` Tests (`CONCERNS`)
- **Look for**: Fixed `Thread.sleep(...)` assertions in unit/integration tests or shared mutable DB/container state between test classes.
- **Fix**: Use injected clocks, `Awaitility` condition waits, and isolated `Testcontainers` fixtures.

### -- Side Effects Inside `@Composable` Body (`CONCERNS`)
- **Look for**: Launching network calls, mutating external state, or allocating non-remembered controllers directly during composition.
- **Fix**: Hoist state to state-holders/ViewModels and wrap side effects in keyed `LaunchedEffect`/`DisposableEffect`.

## Pass 2 False-Positive Filters

- `Retry` wrapping strictly idempotent read-only queries with jitter and circuit breaker is **CLEAN**.
- `aggregating = true` KSP processor legitimately collecting all annotated types into one registry file is **INFO**.
- `Testcontainers` reusing immutable read-only reference fixtures across a suite is **CLEAN**.
