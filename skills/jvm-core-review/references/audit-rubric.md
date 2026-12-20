# Java & Kotlin (JVM) Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: Exposed operational secrets, cross-client header leaks, NPE crashes, dropped async failures, lock leaks, or monetary precision bugs.
- **`CONCERNS`**: Virtual-thread carrier pinning, unbounded fan-out, metric cardinality explosion, proxy overhead, or boxing GC churn.
- **`INFO`**: Clean `sealed interface` ADTs, `Raise<E>` typed errors, LIFO `resourceScope`, `ByteReadChannel` streaming.

## Rule Catalog

### -- Exposed Spring Actuator Endpoints (`BLOCK`)
- **Look for**: `EndpointRequest.toAnyEndpoint` paired with `.permitAll` (copied from `exposeall` sample).
- **Compensating control**: Narrowly allowing `/actuator/health` liveness/readiness only while locking all other endpoints.
- **Fix**: Require `.hasRole("ENDPOINT_ADMIN")` on `toAnyEndpoint`.

### -- Stateful Shared `WebClient.Builder` Mutation (`BLOCK`)
- **Look for**: Mutating injected `WebClient.Builder` headers, auth filters, or `baseUrl` in shared services.
- **Fix**: Call `.clone` or inject a fresh builder per client; prefer imperative `RestClient` on Virtual-Thread services.

### -- Ktor `receive(typeInfo)!!` & Unchecked Nullability (`BLOCK`)
- **Look for**: `!!` operators in Kotlin handlers, `call.receive(typeInfo)` on optional bodies, or Java code missing JSpecify `@Nullable` + `NullAway`.
- **Fix**: Use `receiveOrNull<T>` with explicit `400` response, `Raise<E>` typed errors, and `NullAway`.

### -- Ignored Futures & `LockNotBeforeTry` Gaps (`BLOCK`)
- **Look for**: Uncaptured `CompletableFuture`/`ListenableFuture` returns, or throwing expressions between `lock.lock` and `try`.
- **Fix**: Enable Error Prone `CheckReturnValue`, `FutureReturnValueIgnored`, and `LockNotBeforeTry`.

### -- `BigDecimal.equals` & `new BigDecimal(double)` (`BLOCK`)
- **Look for**: Using `.equals` to compare monetary `BigDecimal` values (`1.0 != 1.00`), or constructing `new BigDecimal(0.1)`.
- **Fix**: Use `String` constructors and `compareTo(...) == 0` gated by Error Prone `BigDecimalEquals` / `FloatingPointLiteralPrecision`.

### -- `synchronized` Carrier Pinning on Virtual Threads (`CONCERNS`)
- **Look for**: Blocking HTTP/JDBC/sleep calls inside `synchronized` blocks on JDK 21--23 Virtual Threads.
- **Compensating control**: JDK 24+ (JEP 491) removes monitor pinning.
- **Fix**: Replace with `ReentrantLock` immediately before `try-finally`.

### -- Unbounded `parMap` & High-Cardinality Metrics (`CONCERNS`)
- **Look for**: `items.parMap {... }` without `concurrency = N`, user/request IDs in Micrometer metric tags, or missing `ContextPropagatingTaskDecorator`.
- **Fix**: Pass explicit `concurrency = N`; send high-cardinality tags to traces only; enable async context propagation.

### -- `proxyBeanMethods = true` & Boxed Numeric Hot Loops (`CONCERNS`)
- **Look for**: `@Configuration` omitting `proxyBeanMethods = false`, or ML/DSP inner loops iterating over boxed `List<Double>`/`List<Float>`.
- **Fix**: Set `proxyBeanMethods = false`; use primitive arrays or `MemorySegment` / Panama FFM for numeric kernels.

## Pass 2 False-Positive Filters

- Public `/actuator/health` behind explicit matcher while other endpoints require `ENDPOINT_ADMIN` is **CLEAN**.
- `List<Double>` in low-volume CRUD DTOs is **INFO**, not `CONCERNS`.
- One-off `HttpClient` closed via `use {}` in a CLI tool is **CLEAN**.
