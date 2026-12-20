# Spring Boot, Ktor, Arrow-kt, and Coroutines Web Patterns


## Contents

- [Spring Boot AutoConfig and Actuator](#spring-boot-autoconfig-and-actuator)
- [Spring Boot Auto-Config, Actuator Security & Micrometer](#spring-boot-auto-config-actuator-security-micrometer)
- [Error Prone, NullAway, and BigDecimal](#error-prone-nullaway-and-bigdecimal)
- [Error Prone Gates, NullAway & `BigDecimal` Safety](#error-prone-gates-nullaway-bigdecimal-safety)
- [Ktor Plugins and Streaming](#ktor-plugins-and-streaming)
- [Ktor Plugins, Owned `HttpClient` & Streaming `ByteReadChannel`](#ktor-plugins-owned-httpclient-streaming-bytereadchannel)
- [Arrow Raise, Resource, and parMap](#arrow-raise-resource-and-parmap)
- [Arrow-kt `Raise`, LIFO `resourceScope` & Bounded `parMap`](#arrow-kt-raise-lifo-resourcescope-bounded-parmap)
- [Concurrency Models and Hot Paths](#concurrency-models-and-hot-paths)
- [Concurrency Models & Numeric Hot Paths on the JVM](#concurrency-models-numeric-hot-paths-on-the-jvm)
- [Ktor Routing, Auth, Koin, and Testing](#ktor-routing-auth-koin-and-testing)
- [Ktor Routing, `StatusPages`, Auth, Koin DI & `testApplication`](#ktor-routing-statuspages-auth-koin-di-testapplication)
- [Kotlin Coroutines and Flow](#kotlin-coroutines-and-flow)
- [Kotlin Coroutines, `Flow` & `StateFlow` Patterns](#kotlin-coroutines-flow-stateflow-patterns)

## Spring Boot AutoConfig and Actuator

## Spring Boot Auto-Config, Actuator Security & Micrometer

Distilled from cross-source engineering best practices and official documentation.

### Immutable ADTs & Non-Proxied Auto-Configuration

- Model outcomes as Java `sealed interface` + `record` (defensive `List.copyOf`) for exhaustive `switch` checking.
- Always declare `@AutoConfiguration(proxyBeanMethods = false)` (and `@ConditionalOnClass`/`@ConditionalOnMissingBean`) to eliminate CGLIB subclass proxies, improving startup time and GraalVM AOT/CDS compatibility.

### Role-Gated Spring Actuator

Never copy the `exposeall` sample's `EndpointRequest.toAnyEndpoint.permitAll`. Restrict operational endpoints (`/env`, `/heapdump`, `/beans`, `/mappings`) to `ENDPOINT_ADMIN`:

```java
@Bean
SecurityFilterChain actuatorChain(HttpSecurity http) throws Exception {
    return http
        .securityMatcher(EndpointRequest.toAnyEndpoint())
        .authorizeHttpRequests(auth -> auth
            .requestMatchers(EndpointRequest.to("health")).permitAll()
            .anyRequest().hasRole("ENDPOINT_ADMIN"))
        .httpBasic(Customizer.withDefaults())
        .build();
}
```

### Micrometer Cardinality & Shared `WebClient.Builder`

- Route **low-cardinality tags** to metrics + traces, and **high-cardinality tags** (user IDs, raw URLs) to **traces only** to avoid time-series explosions and PII sprawl.
- Configure explicit trace propagation (`ContextPropagatingTaskDecorator` or `spring.reactor.context-propagation=auto`) across `@Async` and reactive hops.
- **`WebClient.Builder` is stateful**: call `.clone` (or inject a fresh builder) per client so headers/auth filters never bleed across unrelated callers. Prefer imperative `RestClient` on Virtual Thread services.

## Error Prone, NullAway, and BigDecimal

## Error Prone Gates, NullAway & `BigDecimal` Safety

Distilled from cross-source engineering best practices and official documentation.

### Essential Error Prone Compile-Time Checks

| Check | Severity | Bug Class Prevented |
| --- | --- | --- |
| `CheckReturnValue` | `ERROR` | Dropped results on immutable/pure methods |
| `FutureReturnValueIgnored` | `ERROR` | Fire-and-forget `CompletableFuture` silently swallowing exceptions |
| `LockNotBeforeTry` | `ERROR` | Throwing expressions between `lock.lock` and `try` causing permanent lock leaks |
| `BigDecimalEquals` | `ERROR` | Scale-sensitive `1.0.equals(1.00) == false` financial mismatches |
| `FloatingPointLiteralPrecision` / `BigDecimalLiteralDouble` | `ERROR` | Lossy binary literals like `new BigDecimal(0.1)` |

Pair with **JSpecify `@Nullable` + `NullAway`** to enforce null safety at compile time across Java services.

### Virtual-Thread-Friendly `ReentrantLock`

```java
lock.lock();
try {
    return performBlockingIo();
} finally {
    lock.unlock();
}
```

Always place `lock.lock` immediately before `try` with zero intervening throwing statements.

### `BigDecimal` Rules (Subject B Link)

- Construct from `String` (`new BigDecimal("0.10")`), never binary `double` literals.
- Compare numeric equality via `a.compareTo(b) == 0`, never `a.equals(b)`.

## Ktor Plugins and Streaming

## Ktor Plugins, Owned `HttpClient` & Streaming `ByteReadChannel`

Distilled from cross-source engineering best practices and official documentation.

### Typed `Plugin` Pipelines & Pooled `HttpClient`

- Build Ktor extensions with strongly typed `Plugin` pipelines keyed by `AttributeKey` rather than reflection magic.
- Own a single pooled `HttpClient` instance per lifecycle/upstream and close it cleanly on shutdown (`client.close`); never instantiate a new `HttpClient` per request (socket exhaustion).

### Safe Optional Receive & Bounded Zero-Copy Streaming

- **Anti-Pattern -- trap**: `call.receive(typeInfo)` internally performs `receiveNullable(typeInfo)!!` (`ktorio/ktor` `ApplicationReceiveFunctions.kt` L147), crashing with `NullPointerException` on empty bodies.
- Use `call.receiveOrNull` with explicit `400 Bad Request` handling, and stream large payloads with bounded reads on `ByteReadChannel` instead of buffering `.toByteArray` on the heap.

```kotlin
suspend fun handleUpload(call: ApplicationCall) {
    val channel: ByteReadChannel = call.receiveChannel()
    processBoundedStream(channel, maxBytes = 4L * 1024 * 1024)
    val meta: UploadMeta? = call.receiveOrNull()
    if (meta == null) {
        call.respond(HttpStatusCode.BadRequest, "Missing metadata")
        return
    }
    call.respond(HttpStatusCode.Accepted)
}
```

## Arrow Raise, Resource, and parMap

## Arrow-kt `Raise`, LIFO `resourceScope` & Bounded `parMap`

Distilled from cross-source engineering best practices and official documentation.

### Capability-Based `Raise` Typed Errors

- Use `Raise` receivers (`context(Raise<OrderError>)` or `Raise<OrderError>.`) for expected domain errors: callers compose unchanged under `either {}`, `effect {}`, or `recover {}` with zero JVM stack-trace capture overhead.
- Reserve concrete `Either` return types for public module/API boundaries.
- Replace Kotlin `!!` assertions with `ensureNotNull(...) { DomainError.NotFound }`.

### Cancellation-Safe LIFO `resourceScope`

```kotlin
sealed interface DomainError { data object NotFound : DomainError }

suspend fun Raise<DomainError>.loadItem(id: String): Item =
    resourceScope {
        val conn = install({ acquireConn() }) { c, _ -> c.closeSuspend() }
        ensureNotNull(conn.find(id)) { DomainError.NotFound }
    }
```

Cleanup executes in reverse (LIFO) order inside `NonCancellable` context on success, exception, or coroutine cancellation.

### Bounded Structured Parallelism (`parMap`)

- Always pass an explicit `concurrency = N` (`Semaphore(N)`) to `parMap` to protect downstream pools; siblings cancel automatically on failure.
- Use `parMapOrAccumulate` to collect all logical errors into `Either` (`NonEmptyList`) instead of aborting on the first failure.
- **Anti-Pattern (`[-]`)**: unbounded `items.parMap { callDb(it) }` amplifies spike traffic into downstream outages.

### Smart Constructors, `zipOrAccumulate` & Effect Boundaries

Distilled from `nw-fp-kotlin`:

- **Validated construction**: Expose `private` constructors with `companion object` factories running inside `Raise<ValidationError>` so invalid domain values cannot be instantiated.
- **Parallel error accumulation**: Use `zipOrAccumulate({... }, {... })` to collect all independent validation failures into a `NonEmptyList` instead of failing fast on the first error.
- **Pure core / imperative shell**: Keep domain rules pure inside `Raise<E>` receivers and push `suspend` I/O, `resourceScope`, and `parMap` to the outer application shell; pair value-object invariants with `kotest-property` generators where helpful.

## Concurrency Models and Hot Paths

## Concurrency Models & Numeric Hot Paths on the JVM

Distilled from cross-source engineering best practices and official documentation.

### Virtual Threads vs Coroutines vs WebFlux (`[ ]` Conditional)

| Model | Best Fit | Watch Out For |
| --- | --- | --- |
| **Java 21+ Virtual Threads (JEP 444)** | Existing imperative Spring MVC / `RestClient` scaling I/O | `synchronized` pins carrier threads across I/O on JDK 21--23 (use `ReentrantLock` until JDK 24 JEP 491); limit `ThreadLocal` bloat |
| **Kotlin Coroutines (`Ktor`/`Arrow`)** | Greenfield Kotlin / Multiplatform, low per-task memory | Explicit `suspend` coloring; never block dispatchers with JDBC/sleep |
| **Reactive WebFlux** | End-to-end Reactor backpressure pipelines | Never mix blocking JDBC directly onto event-loop threads |

### JVM Boxing, Valhalla & Primitive Hot Paths (`[ ]` Conditional)

- Standard business/API code may safely use generic collections (`List`, `Map`) and Kotlin single-field `value class`.
- Until Project Valhalla value classes ship GA, generic JVM collections **box primitives** on the heap, causing GC churn and losing SIMD contiguity.
- For ML, audio DSP, or high-throughput numeric loops, drop down to primitive arrays (`float[]`, `double[]`), `MemorySegment` + **Panama FFM** (`ONNX Runtime`, `DJL`), or native kernels.

## Ktor Routing, Auth, Koin, and Testing

## Ktor Routing, `StatusPages`, Auth, Koin DI & `testApplication`

Distilled from `kotlin-ktor-patterns` and hardened with `03-ktor-plugins-httpclient-and-streaming.md` (: always use `receiveOrNull`, never `receive(typeInfo)!!`).

### Modular `Application.module` & Routing DSL

- Split `Application.module` into focused plugin installers (`configureSerialization`, `configureAuthentication`, `configureStatusPages`, `configureDI`, `configureRouting`) so `testApplication` can compose modules cleanly.
- Extract route groups onto `Route` extensions (`fun Route.userRoutes`) and validate missing/malformed payloads with `call.receiveOrNull<T>` + explicit `400 Bad Request`.

```kotlin
fun Route.userRoutes(userService: UserService) {
    route("/users") {
        get("/{id}") {
            val id = call.parameters["id"]
                ?: return@get call.respond(HttpStatusCode.BadRequest, "Missing id")
            val user = userService.getById(id)
                ?: return@get call.respond(HttpStatusCode.NotFound)
            call.respond(user)
        }
        post {
            val request = call.receiveOrNull<CreateUserRequest>()
                ?: return@post call.respond(HttpStatusCode.BadRequest, "Invalid body")
            call.respond(HttpStatusCode.Created, userService.create(request))
        }
    }
}
```

### `StatusPages`, JWT Auth & Koin DI

- Centralize domain-to-HTTP error mapping in `StatusPages` (`exception<NotFoundException>` -> `404`, `exception<ValidationException>` -> `400`) instead of repeating `try/catch` in routes.
- Configure `Authentication` (`jwt`) with explicit issuer/audience validation and `validate { credential ->... }`.
- Wire `Koin` modules (`singleOf`, `factoryOf`) at startup; keep route handlers thin and inject services via `by inject<UserService>` or constructor/parameter passing.

### Integration Testing with `testApplication`

- Exercise routes end-to-end using `testApplication { application { module }... }` with `createClient { install(ContentNegotiation) { json } }` to verify status codes, serialization, and auth headers without binding real TCP sockets.

## Kotlin Coroutines and Flow

## Kotlin Coroutines, `Flow` & `StateFlow` Patterns

Distilled from `kotlin-coroutines-flows` and paired with `Detekt` coroutine rules (`GlobalCoroutineUsage`, `InjectDispatcher`) in `KSP compose spring ai`.

### Structured Concurrency (`coroutineScope` vs `supervisorScope`)

- Never launch unstructured fire-and-forget work with `GlobalScope`; tie coroutines to a lifecycle scope (`viewModelScope`, Ktor `Application` scope, or `coroutineScope`).
- Use `coroutineScope { async {... } }` when sibling failures should cancel the whole group, and `supervisorScope` when independent child tasks may fail in isolation.
- Inject `CoroutineDispatcher` via constructor (defaulting to `Dispatchers.IO` / `Dispatchers.Default`) so unit tests can substitute `runTest` schedulers.

```kotlin
suspend fun loadDashboard(
    items: suspend () -> List<Item>,
    stats: suspend () -> Stats,
): Dashboard = coroutineScope {
    val itemsDeferred = async { items() }
    val statsDeferred = async { stats() }
    Dashboard(itemsDeferred.await(), statsDeferred.await())
}
```

### `Flow` Operators & `StateFlow` Lifecycle

- Use cold `flow {... }` for on-demand streams and `combine(...)` to merge multiple reactive sources into a single immutable UI/state model.
- Convert cold streams to `StateFlow` with `stateIn(scope, SharingStarted.WhileSubscribed(5_000), initialValue)` so upstream work pauses 5 seconds after the last subscriber leaves (surviving brief UI reconfigurations without leaking).
- Use `debounce(...)`, `distinctUntilChanged`, and `flatMapLatest {... }` on search/filter input streams to cancel stale upstream requests automatically.
