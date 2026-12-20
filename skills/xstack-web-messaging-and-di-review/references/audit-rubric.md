# Cross-Stack Web APIs, Messaging & DI Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: Lost/duplicated financial/domain messages, auth/CORS bypass, captive dependency corruption, or leaked scoped resources.
- **`CONCERNS`**: Service-locator sprawl, unbounded prefetch OOM risk, missing graceful drain, or leaky DI framework coupling.
- **`INFO`**: Compile-time DI (`Dagger`/`Pure.DI`), double-checked singletons (`Koin`), manual composition roots (Rust/F#).

## Rule Catalog

### -- Dual-Write Without Outbox or Non-Idempotent Consumer (`BLOCK`)
- **Look for**: Committing a DB write and then calling `broker.publish` without an atomic Outbox table, or processing at-least-once events without deduplication keys.
- **Fix**: Write domain state + Outbox row in one DB transaction; deduplicate consumers with an idempotent Inbox key.

### -- Auto-Ack Early or Infinite Poison-Message Loop (`BLOCK`)
- **Look for**: Broker auto-ack enabled prior to business completion, or unbounded `requeue=true` loops on malformed messages.
- **Fix**: Ack strictly after durable commit; cap retries with exponential backoff + jitter and route failures to a dead-letter queue (DLQ).

### -- Open CORS, Missing Auth, or Unbounded Bodies (`BLOCK`)
- **Look for**: Wildcard CORS paired with credentials, missing auth middleware on mutating endpoints, or missing request size/timeout caps.
- **Fix**: Explicit origin allowlist, default-deny auth, strict payload limits, and per-route timeouts/rate limits.

### -- Captive DI Dependency (`BLOCK`)
- **Look for**: A singleton service capturing a scoped/request-lived dependency (`DbContext`, `AsyncSession`, `IClientSessionHandle`), or missing `ValidateOnBuild`/`ValidateScopes`.
- **Fix**: Align lifetimes, inject `IServiceScopeFactory` / provider, and enable startup/compile-time graph validation.

### -- Unclosed Child Scopes or Sync-Only Disposal (`BLOCK`)
- **Look for**: Creating `ILifetimeScope` / `Dishka` request containers without `using`/`await using`, or omitting async LIFO disposal for async resources.
- **Fix**: Tie every child scope to deterministic `await using` / `try-finally` with async LIFO teardown (`Autofac Disposer` pattern).

### -- Service-Locator Inside Domain Logic (`CONCERNS`)
- **Look for**: Injecting `IServiceProvider` or calling global `Koin`/`Container.get` inside domain classes instead of declaring explicit parameters.
- **Fix**: Declare explicit constructor/function parameters and resolve once at the composition root.

### -- Unbounded Broker Prefetch or Abrupt Shutdown (`CONCERNS`)
- **Look for**: Unlimited prefetch/concurrent message handlers risking memory exhaustion, or `SIGTERM` dropping in-flight acks.
- **Fix**: Configure bounded prefetch/concurrency matching memory headroom and drain in-flight work on shutdown.

### -- Domain Logic Coupled to DI Framework (`CONCERNS`)
- **Look for**: Core domain classes importing container-specific APIs or reflection scanning magic (`Scrutor`/`FastAPI Depends` leaking deep into domain layers).
- **Fix**: Keep framework adapters thin at the edge; prefer manual composition roots in Rust/F# when graphs are small.

## Pass 2 False-Positive Filters

- Manual DI-free composition root in Rust, F#, or small CLI tools is **CLEAN**.
- `IServiceProvider` used exclusively inside a documented factory/middleware adapter at the host boundary is **CLEAN**.
- `Koin` double-checked singleton initialization is **INFO**.
