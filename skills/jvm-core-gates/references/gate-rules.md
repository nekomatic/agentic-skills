# Java & Kotlin (JVM) Gate Rules

Distilled from cross-source engineering best practices and official documentation.
( Doc 2/4: `spring-boot`, `error-prone`, `ktor`, `arrow`, all Apache-2.0).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `JVM001` | `ERROR` | `EndpointRequest.toAnyEndpoint` paired with `.permitAll` | Exposes `/env`, `/heapdump`, `/beans`, and `/mappings` without authentication | Restrict Actuator endpoints to `.hasRole("ENDPOINT_ADMIN")`; permit only `health` explicitly (Best Practice, Anti-Pattern) |
| `JVM002` | `ERROR` | Kotlin non-null assertion `!!` or Ktor `call.receive(typeInfo)` | Turns expected empty or nullable payloads into runtime `NullPointerException` 500s | Use `receiveOrNull<T>`, safe calls, `requireNotNull`, or Arrow `Raise<E>` (Best Practice, Best Practice, Anti-Pattern) |
| `JVM003` | `ERROR` | `new BigDecimal(<double_literal>)` or `BigDecimal` equality check via `.equals(` | Binary float literals embed rounding noise; `1.0.equals(1.00)` is `false` | Construct from `String` and compare with `.compareTo(...) == 0` (Best Practice, Anti-Pattern) |
| `JVM004` | `ERROR` | `lock.lock` not immediately followed by `try {`, or `synchronized` wrapping blocking I/O on Virtual Threads | Gap expressions leak locks permanently; `synchronized` pins JDK 21--23 Virtual Thread carriers | Place `lock.lock` right before `try {... } finally { lock.unlock; }` using `ReentrantLock` (Best Practice, Trade-Off, Anti-Pattern) |
| `JVM005` | `ERROR` | Arrow `parMap {` / `parMapOrAccumulate {` without explicit `concurrency =` cap | Unbounded fan-out overwhelms downstream databases and HTTP services | Pass `parMap(concurrency = N)` (Best Practice, Anti-Pattern) |
| `JVM006` | `WARN` | `@AutoConfiguration` or `@Configuration` omitting `proxyBeanMethods = false` | Forces CGLIB runtime subclass proxies, hurting startup and GraalVM AOT/CDS | Declare `proxyBeanMethods = false` (Best Practice) |
| `JVM007` | `WARN` | Discarded `CompletableFuture.runAsync`/`supplyAsync` call or mutating shared `WebClient.Builder` without `.clone` | Silently swallows async exceptions; stateful builder leaks headers across callers | Retain/handle returned futures; call `.clone` before mutating builders (Best Practice, Anti-Pattern, Anti-Pattern) |
| `JVM008` | `WARN` | Boxed `List<Double>`/`List<Float>` collections in numeric code, or build file missing `errorprone` plugin | Boxing hurts GC and SIMD contiguity; omitting Error Prone drops compile-time gates | Use primitive arrays / Panama FFM on hot paths; enable Error Prone + NullAway (Trade-Off, Best Practice) |

## Configuration Options

`assets/jvm-java-kotlin-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level regex checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
