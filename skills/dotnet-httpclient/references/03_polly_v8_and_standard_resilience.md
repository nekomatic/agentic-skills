# 03. Polly v8, Standard Resilience, Hedging & Simmy Chaos

> **License Notice**: `App-vNext/Polly` is licensed under **BSD-3-Clause** (not
> MIT). Preserve upstream copyright notices, license text, and no-endorsement
> clauses when distributing code derived from Polly.
> `Microsoft.Extensions.Http.Resilience` is **MIT**.

## Contents

- [1. Canonical 5-Layer Order & Budget Invariants](#1-canonical-5-layer-order--budget-invariants)
- [2. `AddStandardResilienceHandler` & Hedging](#2-addstandardresiliencehandler--hedging)
- [3. Retry Budgets & Startup Validation](#3-retry-budgets--startup-validation)
- [4. Direct Polly v8 Pipelines & Clamped `Retry-After`](#4-direct-polly-v8-pipelines--clamped-retry-after)
- [5. Circuit Breaker, Timeout, Fallback & Rate Limiter](#5-circuit-breaker-timeout-fallback--rate-limiter)
- [6. Custom Proactive & Reactive Strategies](#6-custom-proactive--reactive-strategies)
- [7. Simmy Chaos Injection (Non-Prod Only)](#7-simmy-chaos-injection-non-prod-only)
- [8. Retry-Storm & Non-Idempotent Pitfalls](#8-retry-storm--non-idempotent-pitfalls)

## 1. Canonical 5-Layer Order & Budget Invariants

Wrap outbound calls in this exact outer-to-inner order:

```text
Caller
  -> 1. Rate Limiter / Concurrency Limiter (sheds load before hitting dependency)
  -> 2. Total Request Timeout              (caps entire call including all waits)
  -> 3. Fallback (optional)                (degraded response on open circuit/timeout)
  -> 4. Retry (exponential + jitter)       (re-invokes inner pipeline on transient faults)
  -> 5. Circuit Breaker                    (counts each failed attempt; fails fast)
  -> 6. Attempt Timeout                    (cancels each hung attempt cleanly)
  -> HTTP call / action
```

(When placing `Total Timeout` outside `Fallback` and `Rate Limiter`, queue
waits and fallback work also stay bounded inside the overall caller SLA.)

Two non-negotiable math invariants:
1. `TotalRequestTimeout.Timeout > AttemptTimeout.Timeout * (MaxRetryAttempts + 1)`
   (plus worst-case backoff headroom).
2. `CircuitBreaker.SamplingDuration >= 2 * AttemptTimeout.Timeout`
   (`AddStandardResilienceHandler` throws at startup if violated).

## 2. `AddStandardResilienceHandler` & Hedging

Use `AddStandardResilienceHandler` as the default for HTTP clients registered
via `IHttpClientFactory`:

```csharp
builder.Services.AddHttpClient<IOrderApi, OrderApi>(c =>
        c.BaseAddress = new Uri("https://orders.internal/"))
    .AddStandardResilienceHandler(options =>
    {
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        options.Retry.MaxRetryAttempts = 2;
        options.Retry.UseJitter = true;
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.DisableForUnsafeHttpMethods(); // protect POST/PATCH
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    });
```

Use `AddStandardHedgingHandler` **exclusively for strictly idempotent reads**
(`GET`/`HEAD`) against multi-endpoint read replicas with spare capacity.
Never hedge mutating `POST`/`PUT`/`PATCH` or billed-per-call third-party APIs.

| Workload | `StandardResilienceHandler` | `StandardHedgingHandler` |
| --- | --- | --- |
| Mutating `POST`/`PATCH` without `Idempotency-Key` | Call `DisableForUnsafeHttpMethods` | **NO** (duplicate side effects) |
| Single backend host behind LB | **YES** | Only if parallel dup reads are safe |
| Multi-region / replica read endpoints | Good for hard failures | **YES** (cuts p99 tail latency) |

## 3. Retry Budgets & Startup Validation

Naive per-request retries multiply load `4x` during brownouts. Cap retry
amplification across the client with `HttpRetryBudgetOptions` and concurrency
limiting:

```csharp
var budget = new HttpRetryBudgetOptions
{
    MaxRetryRatio = 0.2,      // at most 20% retry traffic ratio
    MinRetriesPerSecond = 2,  // small baseline allowance on low traffic
    Window = TimeSpan.FromSeconds(10)
};
```

Always bind resilience config with `.ValidateOnStart()` so invalid `0s`
timeouts, `MaxRetryRatio` outside `(0, 1]`, or `SamplingDuration < 2 * AttemptTimeout`
fail immediately at host boot instead of during an outage. Keep
`MaxRetryAttempts <= 2--3` on synchronous user-facing paths.

## 4. Direct Polly v8 Pipelines & Clamped `Retry-After`

Use `ResiliencePipelineBuilder` (non-HTTP queues, DBs, RPC, or custom clamped
`Retry-After` headers). Construct pipelines **once** at startup (singleton or
`AddResiliencePipeline`) and pass `static` state-tuple lambdas to eliminate
closure allocations on hot paths.

Upstream servers can send HTTP-date values, multi-value headers, or huge delays
(e.g., `86400`). Never call `int.Parse(GetValues("Retry-After").Single())`.
Read `response.Headers.RetryAfter` (`Delta` or `Date` against `TimeProvider`)
and clamp to a hard ceiling (15--30 s):

```csharp
static readonly TimeSpan MaxServerRetryDelay = TimeSpan.FromSeconds(30);

static TimeSpan? GetClampedRetryAfter(HttpResponseMessage? response, TimeProvider clock)
{
    var header = response?.Headers.RetryAfter;
    if (header is null) return null;

    TimeSpan? requested = header.Delta
        ?? (header.Date is { } dt ? dt - clock.GetUtcNow() : null);

    if (requested is null || requested.Value <= TimeSpan.Zero) return null;
    return requested.Value > MaxServerRetryDelay ? MaxServerRetryDelay : requested.Value;
}
```

Return `ValueTask.FromResult<TimeSpan?>(null)` from `DelayGenerator` when no
valid hint exists so Polly falls back to exponential backoff with jitter.
Only retry `GET`, `HEAD`, `OPTIONS`, `PUT`, `DELETE`, or `POST` carrying an
explicit `Idempotency-Key` header.

## 5. Circuit Breaker, Timeout, Fallback & Rate Limiter

- Set `MinimumThroughput` high enough (`>= 10--20`) so a single transient blip
  does not open the circuit on low-traffic endpoints.
- Keep `SamplingDuration >= 2 * AttemptTimeout` so slow failures register
  within the sampling window.
- Give `ConcurrencyLimiter` / `RateLimiter` a finite `QueueLimit` so excess
  load sheds fast rather than exhausting memory.
- Fallbacks must never swallow `OperationCanceledException` from caller
  cancellation and must never return stale data from another tenant.

## 6. Custom Proactive & Reactive Strategies

- **Proactive (`ResilienceStrategy`)**: wraps execution regardless of result
  type (timing, slow-call logging, custom bulkhead metrics).
- **Reactive (`ResilienceStrategy<TResult>`)**: inspects `Outcome<TResult>`
  using a predicate to emit metrics or audit counters.
- Always call `.ConfigureAwait(false)` in `ExecuteCore`, inject
  `TimeProvider`, keep hooks non-blocking (counter increment or bounded
  `Channel.TryWrite`), and never swallow caller `OperationCanceledException`.

## 7. Simmy Chaos Injection (Non-Prod Only)

Place Simmy chaos strategies (`AddChaosLatency`, `AddChaosFault`,
`AddChaosOutcome`) **inner** to Retry/CircuitBreaker/Fallback so recovery is
actually exercised. Hard-gate chaos off in Production behind
`!builder.Environment.IsProduction()` AND an authenticated, auditable
`IChaosManager` feature flag (`InjectionRate = 0.0` by default). In unit tests,
use `Delay = TimeSpan.Zero` or `FakeTimeProvider` (zero real `Task.Delay`).

## 8. Retry-Storm & Non-Idempotent Pitfalls

- **Unbounded `Retry-After` / `int.Parse` crash**: throws on HTTP-date and
  stalls worker pools on huge values; always use clamped `headers.RetryAfter`.
- **Retrying unsafe `POST`/`PATCH`**: causes duplicate charges/orders when a
  timeout occurs after commit; always call `DisableForUnsafeHttpMethods`.
- **Outer timeout shorter than retries**: cancels retry attempts mid-flight;
  size `TotalRequestTimeout` above `(MaxRetryAttempts + 1) * AttemptTimeout`.
- **Nested retry multiplication**: caller `3x` * HTTP `3x` * ORM `3x` = **27x**
  load amplification. Retry at one clear ownership layer only.
- **Hedging writes**: never attach `AddStandardHedgingHandler` to mutating
  clients.
