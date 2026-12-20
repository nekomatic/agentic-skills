# JVM Web, Networking, gRPC, Netty 4.2 & Security

- **Domain**: `jvm-ecosystem` (Domain 27, Stage 3 -- Doc 1/4)
- **Target Scope**: Java `21+` & Kotlin JVM (`Spring Security`, `grpc-java`, `Netty 4.2`, `OkHttp`, `Spring Cloud Gateway`, `Micronaut 5.3.x`)
- **Side**: Server / Client / Edge Gateway / Transport
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-030/01` (`P01`--`P14`)
- **License Hygiene**: All six inspected upstream repositories are **`Apache-2.0`**. All Java/Kotlin snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when building or auditing JVM HTTP/gRPC services, edge API
gateways, Netty `4.2` transport pipelines, `OkHttp` clients, or Spring Security
OAuth2/OIDC filter chains. It pairs closely with Domain 19 (`multi-language-engineering/java-and-kotlin-jvm.md`)
for Virtual Threads, `Error Prone`/`NullAway`, and `BigDecimal` hygiene.

### Framework & Transport Selection Matrix

| Concern | Spring Security + Cloud Gateway | `grpc-java` | `Netty 4.2` | `OkHttp` (Kotlin/JVM) | `Micronaut 5.3.x` |
| --- | --- | --- | --- | --- | --- |
| **DI / Wiring** | Runtime filter chain | Builder / stub interceptors | Pipeline handler chain | Shared `OkHttpClient` + `newBuilder()` | Compile-time `BeanDefinition` |
| **Auth / Token** | `BearerTokenAuthenticationFilter` / `TokenRelay` | `CallCredentials` / `ClientInterceptor` | `SslContext` + custom handler | App / network `Interceptor` | Declarative filters / security |
| **TLS / mTLS** | Container / Reactor Netty TLS | `TlsChannelCredentials` | `SslContextBuilder` (`TLSv1.3`, `TLSv1.2`) | Built-in TLS / custom socket factory | Netty `SslContext` / `QuicSslContext` |
| **Zero-Copy / Pool** | Reactor Netty buffers | Managed HTTP/2 `ManagedChannel` | `CompositeByteBuf` + `RefCnt` | `ConnectionPool` (5 idle / 5 min default) | Netty `EventLoopGroup` (`NioIoHandler`) |
| **Backpressure / Limits** | `RequestRateLimiter` (`denyEmptyKey=true`) | Deadlines + `StreamObserver` | Explicit ref-count & flush | `Dispatcher` + call timeouts | Non-blocking event loops |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

Total: **14 decisions** (`7` `[+]` Best Practices, `3` `[ ]` Conditional Patterns, `4` `[-]` Anti-Patterns).

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Configure Spring Security OAuth2 Resource Server JWT with explicit issuer/audience validation, stateless sessions, and `@EnableMethodSecurity` | `[P1/P2/P4]` Defense-in-depth AuthN/AuthZ with explicit advice ordering (`offset` vs. `@Transactional`) (`P01`, `P03`) |
| `BP-02` | `[+]` | Use OAuth2/OIDC Authorization Code (`OAuth2LoginConfigurer`) for server-side BFF sessions and preserve CSRF protection on cookie endpoints | `[P2]` Keeps tokens out of browser storage and blocks cross-site request forgery (`P02`, `P04`) |
| `BP-03` | `[+]` | Enforce per-call gRPC deadlines (`withDeadlineAfter`), mTLS (`TlsChannelCredentials`), and `CallCredentials` for bearer secrets | `[P1/P2/P5]` Propagates remaining time across hops, enforces TLS verification, protects bearer tokens (`P05`, `P07`, `P08`) |
| `BP-04` | `[+]` | Handle gRPC bi-di `StreamObserver` errors cleanly (`onError`/`onCompleted`) with bounded waits | `[P1/P3]` Prevents leaked threads, stalled streams, and dangling client calls (`P09`) |
| `BP-05` | `[+]` | Pair every Netty `4.2` `ByteBuf` with `ReferenceCountUtil.release` in `try/finally`, bound `CompositeByteBuf`, and set TLS `1.3`/`1.2` explicitly | `[P2/P3]` Prevents direct-memory leaks, unbounded framing arrays, and TLS downgrade (`P10`--`P12`) |
| `BP-06` | `[+]` | Reuse a single singleton `OkHttpClient` (deriving variants via `newBuilder()`) with explicit read/write/call timeouts | `[P1/P3/P5]` Shares `ConnectionPool` and `Dispatcher`, eliminating per-request socket/thread exhaustion (`P13`) |
| `BP-07` | `[+]` | Keep Spring Cloud Gateway `denyEmptyKey = true` (`403`) on rate limiters and verify `TokenRelay` edge cases | `[P2/P5]` Fails closed on missing tenant/user keys and relays OAuth2 tokens reactively (`P14`) |
| `CP-01` | `[ ]` | Choose `Micronaut 5.3.x` compile-time `BeanDefinition` + Netty HTTP/QUIC for low-memory / AOT-friendly services | `[P3/P4/P5]` Eliminates runtime reflection proxies; smaller ecosystem than Spring Boot (`P14`) |
| `CP-02` | `[ ]` | Disable CSRF *only* on strictly stateless bearer-token APIs (never globally on cookie-authenticated endpoints) | `[P2]` Avoids pointless token checks on pure APIs while protecting browser sessions (`P04`) |
| `CP-03` | `[ ]` | Use gRPC `ClientInterceptor` for correlation/trace metadata rather than secret credentials | `[P2/P4]` Clean cross-cutting propagation without risking token leakage over plaintext channels (`P08`) |
| `AP-01` | `[-]` | Shipping `InsecureChannelCredentials.create()` or `.overrideAuthority("foo.test.google.fr")` in production gRPC clients | `[P2]` Exposes traffic in plaintext and breaks SAN hostname verification (`P06`, `P07`) |
| `AP-02` | `[-]` | Creating a new `OkHttpClient()` per HTTP request or omitting call/read/write timeouts | `[P1/P3]` Exhausts sockets/threads and hangs workers indefinitely under upstream stalls (`P13`) |
| `AP-03` | `[-]` | Skipping `ReferenceCountUtil.release` on Netty `ByteBuf`s or leaving `SslContextBuilder` `InputStream`s open | `[P1/P3]` Leaks off-heap direct memory and file descriptors under load (`P10`, `P12`) |
| `AP-04` | `[-]` | Setting `denyEmptyKey = false` on gateway rate limiters or relying on self-invoked `@EnableMethodSecurity` methods | `[P2]` Fails open for missing rate-limit keys and bypasses Spring proxy security advice (`P03`, `P14`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Spring Security OAuth2 Resource Server & `@EnableMethodSecurity`
- **Why Best Practice**: `OAuth2ResourceServerConfigurer` (`P01`) wires `BearerTokenAuthenticationFilter` for JWT/opaque validation. Pair with explicit issuer/audience validation, stateless sessions, and `@EnableMethodSecurity` (`P03`, using `offset` since 6.3 so security advice orders cleanly with `@Transactional`).
- **Why Not Alternatives**: Ad-hoc manual JWT parsing skips clock-skew, key-rotation, and exception-translation safeguards.

### `[+] BP-02`: BFF Authorization Code Login & Default CSRF Protection
- **Why Best Practice**: `OAuth2LoginConfigurer` (`P02`) keeps access/refresh tokens server-side (Authorization Code Grant + `OidcSessionRegistry`). `CsrfConfigurer` (`P04`) enables `CsrfFilter` by default on cookie-authenticated endpoints.
- **Why Not Alternatives**: Storing OAuth tokens in browser `localStorage` expands XSS blast radius; disabling CSRF globally breaks cookie session security.

### `[+] BP-03`: gRPC Deadlines, mTLS & `CallCredentials`
- **Why Best Practice**: Set `withDeadlineAfter(...)` per call (`P05`) so remaining budget propagates downstream and handle `DEADLINE_EXCEEDED`. Use `TlsChannelCredentials` (`P07`) with `trustManager` (and `keyManager` for mTLS) removing any sample `.overrideAuthority(...)`. Pass secret bearer tokens via `CallCredentials` (`P08`) so gRPC enforces TLS transport requirements.
- **Why Not Alternatives**: Unbounded RPCs cascade thread exhaustion; raw metadata interceptors do not enforce transport encryption for secrets.

```java
// Original minimal gRPC-Java deadline + mTLS client snippet
ChannelCredentials creds = TlsChannelCredentials.newBuilder()
    .trustManager(caCertFile)
    .keyManager(clientCertFile, clientKeyFile)
    .build();
ManagedChannel channel = Grpc.newChannelBuilder("api.example.com:443", creds).build();
GreeterGrpc.GreeterBlockingStub stub = GreeterGrpc.newBlockingStub(channel)
    .withDeadlineAfter(1500, TimeUnit.MILLISECONDS);
```

### `[+] BP-04`: Bounded gRPC Bi-Directional `StreamObserver`
- **Why Best Practice**: Handle `onNext`/`onError`/`onCompleted` explicitly (`P09`), cancel outbound requests via `requestObserver.onError(e)` on runtime errors, and bound `CountDownLatch.await(...)` with timeouts so stalled streams never leak threads.

### `[+] BP-05`: Netty `4.2` `ByteBuf` Lifecycle, `CompositeByteBuf` & TLS `1.3`
- **Why Best Practice**: Release unconsumed direct/pooled `ByteBuf` instances with `ReferenceCountUtil.release(msg)` in `try/finally` (`P10`) and run `-Dio.netty.leakDetection.level=PARANOID` in CI. Aggregate protocol headers/bodies zero-copy via `ByteBufAllocator.compositeBuffer()` with bounded `maxNumComponents` (`P11`). Configure `SslContextBuilder` (`P12`) explicitly with `.protocols("TLSv1.3", "TLSv1.2")` and close caller-provided `InputStream`s immediately after `build()`.

```java
// Original minimal Netty 4.2 ByteBuf safe release pattern
try {
    processFrame(buf);
} finally {
    ReferenceCountUtil.release(buf);
}
```

### `[+] BP-06`: Singleton `OkHttpClient` with Explicit Timeouts
- **Why Best Practice**: Keep one shared `OkHttpClient` (`P13`) so `ConnectionPool` (default 5 idle / 5 min) and `Dispatcher` thread pools are reused across requests. Derive per-call timeout/interceptor overrides via `client.newBuilder()`, tuning `connectTimeout`, `readTimeout`, `writeTimeout`, and `callTimeout` explicitly.

```kotlin
// Original minimal OkHttp singleton + per-call override (Kotlin)
val sharedClient: OkHttpClient = OkHttpClient.Builder()
    .connectTimeout(Duration.ofSeconds(3))
    .readTimeout(Duration.ofSeconds(10))
    .callTimeout(Duration.ofSeconds(15))
    .build()

val shortClient: OkHttpClient = sharedClient.newBuilder()
    .callTimeout(Duration.ofSeconds(2))
    .build()
```

### `[+] BP-07`: Fail-Closed Gateway Rate Limiting & Token Relay
- **Why Best Practice**: Keep `denyEmptyKey = true` (`403 FORBIDDEN`) on `RequestRateLimiterGatewayFilterFactory` (`P14`) so missing tenant/user keys fail closed. Note `TokenRelayGatewayFilterFactory` carries two upstream `TODO`s (`L69`, `L92`) around empty-principal handling and `Mono.defer()` wrapping -- test anonymous/expired-token paths explicitly.

### `[ ] CP-01`: `Micronaut 5.3.x` Compile-Time DI & Netty/QUIC
- **Apply Only When**: Low memory, fast startup, or GraalVM native image friendliness outweigh Spring Boot's larger ecosystem (`P14`).
- **Do NOT Apply When**: Team relies heavily on Spring-only starters or legacy servlet integrations.
- **Why Conditional**: Compile-time `BeanDefinition<T>` eliminates runtime reflection and pairs directly with Netty `EventLoopGroup` (`NioIoHandler`) and `QuicSslContext`.

### `[ ] CP-02`: Disabling CSRF on Pure Stateless Bearer APIs
- **Apply Only When**: Endpoints accept *only* `Authorization: Bearer` headers and never read authentication cookies.
- **Do NOT Apply When**: Any browser cookie session participates in request authentication (`P04`).

### `[ ] CP-03`: gRPC `ClientInterceptor` for Non-Secret Metadata
- **Apply Only When**: Injecting trace, correlation, or tenant-routing headers (`SimpleForwardingClientCall`, `P08`).
- **Do NOT Apply When**: Carrying secret bearer tokens (use `CallCredentials` instead -- `BP-03`).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Plaintext gRPC & Overridden TLS Authority
- **What It Looks Like**: `InsecureChannelCredentials.create()` (`DeadlineClient.java` L75-L78, `P06`) or `.overrideAuthority("foo.test.google.fr")` (`HelloWorldClientTls.java` L92, `P07`).
- **Why It Is a Bad Practice**: Sends RPC payloads in plaintext and disables real SAN hostname verification.
- **Replace With**: `BP-03` (`TlsChannelCredentials` with real CA trust and matching server hostname).

### `[-] AP-02`: Per-Request `OkHttpClient()` & Missing Timeouts
- **What It Looks Like**: Instantiating `new OkHttpClient()` inside controllers/loops or relying on unbounded call timeouts (`P13`).
- **Why It Is a Bad Practice**: Allocates a new `ConnectionPool` and `Dispatcher` thread pool per call, exhausting sockets and memory.
- **Replace With**: `BP-06` (singleton `OkHttpClient` + `newBuilder()`).

### `[-] AP-03`: Unreleased Netty `ByteBuf`s & Unclosed TLS Streams
- **What It Looks Like**: Dropping retained `ByteBuf` references on early returns (`P10`) or leaking `InputStream`s passed to `SslContextBuilder` (`P12`).
- **Why It Is a Bad Practice**: Exhausts off-heap direct memory and OS file descriptors silently.
- **Replace With**: `BP-05` (`try/finally { ReferenceCountUtil.release(buf); }`, close streams right after `build()`, `PARANOID` leak detection in CI).

### `[-] AP-04`: Fail-Open Rate Limiters & Self-Invoked Security Proxies
- **What It Looks Like**: `denyEmptyKey = false` on gateway rate limiters (`P14`) or calling `@PreAuthorize` methods via `this.helper()` inside the same Spring bean (`P03`).
- **Why It Is a Bad Practice**: Bypasses tenant rate limits on missing keys and bypasses Spring AOP security interceptors on self-invocation.
- **Replace With**: `BP-07` (`denyEmptyKey = true`) and extract secured operations into a separate Spring bean.

---

## 5. Production Hardening & Review Checklist

- [ ] **Spring Security**: OAuth2 JWT issuer/audience validated, stateless sessions on APIs, `@EnableMethodSecurity` advice `offset` verified, CSRF enabled for cookie auth (`BP-01`, `BP-02`, `CP-02`).
- [ ] **gRPC Security & Reliability**: Per-call `withDeadlineAfter`, `TlsChannelCredentials` (zero `InsecureChannelCredentials`, zero `.overrideAuthority`), `CallCredentials` for bearer tokens, bounded `StreamObserver` waits (`BP-03`, `BP-04`, `AP-01`).
- [ ] **Netty `4.2`**: `ReferenceCountUtil.release` in `try/finally`, `-Dio.netty.leakDetection.level=PARANOID` in CI, bounded `CompositeByteBuf` `maxNumComponents`, `TLSv1.3`/`TLSv1.2`, closed TLS `InputStream`s (`BP-05`, `AP-03`).
- [ ] **OkHttp**: Singleton `OkHttpClient` reused via `newBuilder()` with explicit connect/read/write/call timeouts (`BP-06`, `AP-02`).
- [ ] **Gateway & Micronaut**: `denyEmptyKey = true` (`403`), `TokenRelay` empty-principal/expired-token tests, `Micronaut` evaluated where AOT/low-RAM matters (`BP-07`, `CP-01`, `AP-04`).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-030/01` (`P01`--`P14`)
