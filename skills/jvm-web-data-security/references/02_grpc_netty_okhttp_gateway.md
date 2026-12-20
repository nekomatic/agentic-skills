# gRPC-Java, Netty 4.2, OkHttp, Spring Cloud Gateway, and Micronaut


## Contents

- [Transport and Edge Overview](#transport-and-edge-overview)
- [gRPC-Java, Netty 4.2, OkHttp, Spring Cloud Gateway & Micronaut](#grpc-java-netty-42-okhttp-spring-cloud-gateway-micronaut)
- [gRPC Deadlines, mTLS, and Streams](#grpc-deadlines-mtls-and-streams)
- [gRPC-Java: Deadlines, mTLS, `CallCredentials` & Bi-Di Streams](#grpc-java-deadlines-mtls-callcredentials-bi-di-streams)
- [Netty 4.2 ByteBuf and TLS](#netty-42-bytebuf-and-tls)
- [Netty `4.2`: `ByteBuf` Lifecycle, `CompositeByteBuf` & TLS `1.3`](#netty-42-bytebuf-lifecycle-compositebytebuf-tls-13)
- [OkHttp Singleton Pooling](#okhttp-singleton-pooling)
- [`OkHttp`: Singleton Pooling, `newBuilder` & Timeouts](#okhttp-singleton-pooling-newbuilder-timeouts)
- [Gateway Rate Limiting and Micronaut](#gateway-rate-limiting-and-micronaut)
- [Spring Cloud Gateway & `Micronaut 5.3.x`](#spring-cloud-gateway-micronaut-53x)
- [Quick Reference Summary](#quick-reference-summary)
- [JVM Web, gRPC, Netty & Security](#jvm-web-grpc-netty-security)

## Transport and Edge Overview

## gRPC-Java, Netty 4.2, OkHttp, Spring Cloud Gateway & Micronaut

Source basis: (`grpc-java @ 0eb540b`, `netty @ 12b80b9`, `okhttp @ eaf0ced`, `spring-cloud-gateway @ 051690c`, `micronaut-core @ 2170736`, all `Apache-2.0`).

### gRPC-Java Reliability & Security

- **Per-call deadlines**: Always invoke `stub.withDeadlineAfter(timeout, unit)` and catch `StatusRuntimeException` to inspect `DEADLINE_EXCEEDED`. Remaining deadline budget propagates automatically across downstream gRPC hops.
- **mTLS transport**: Construct `TlsChannelCredentials.newBuilder` with `trustManager(caFile)` (plus `keyManager(cert, key)` for mutual TLS).
- **Anti-patterns**: Never ship `InsecureChannelCredentials.create` or sample `.overrideAuthority("foo.test.google.fr")` overrides in production; both break transport confidentiality or SAN hostname verification.
- **Secrets vs metadata**: Use `CallCredentials` for secret bearer tokens (enforces TLS transport guarantees). Reserve `ClientInterceptor` (`SimpleForwardingClientCall`) for non-secret correlation, trace, or routing headers.
- **Bi-directional streaming**: Coordinate async `StreamObserver` callbacks (`onNext`/`onError`/`onCompleted`), invoke `requestObserver.onError(e)` on runtime failures, and bound `CountDownLatch.await(timeout, unit)` so stalled streams cannot leak threads.

### Netty 4.2 Memory & TLS

- **Reference-counted buffers**: `AbstractReferenceCountedByteBuf` deallocates pooled/direct memory when `RefCnt` reaches zero. Always release unconsumed buffers via `ReferenceCountUtil.release(msg)` in a `try/finally` block. Run `-Dio.netty.leakDetection.level=PARANOID` in CI.
- **Zero-copy framing**: Use `ByteBufAllocator.compositeBuffer` (`CompositeByteBuf`) with a bounded `maxNumComponents` to combine headers and payloads without copying while preventing unbounded component growth.
- **TLS context builder**: Use `SslContextBuilder.forServer(...)` / `forClient` with explicit `.protocols("TLSv1.3", "TLSv1.2")`. Close caller-provided `InputStream` instances immediately after `build` to prevent file descriptor leaks.

### OkHttp Singleton Client

- Maintain a single shared `OkHttpClient` so `ConnectionPool` (default 5 idle connections / 5 minutes) and `Dispatcher` thread pools are reused.
- Derive per-endpoint timeout or interceptor overrides via `sharedClient.newBuilder` with explicit `connectTimeout`, `readTimeout`, `writeTimeout`, and `callTimeout`.
- **Anti-pattern**: Creating `new OkHttpClient` per request exhausts sockets and threads under load.

### Spring Cloud Gateway & Micronaut 5.3.x

- **Gateway rate limiting**: Keep `denyEmptyKey = true` (`403 FORBIDDEN`) on `RequestRateLimiterGatewayFilterFactory` so requests missing tenant/user keys fail closed.
- **Gateway TokenRelay**: `TokenRelayGatewayFilterFactory` carries two upstream TODOs (`L69`, `L92`) around empty-principal handling and `Mono.defer` wrapping -- test anonymous and expired-token paths explicitly.
- **Micronaut 5.3.x**: Evaluates DI at compile time via `BeanDefinition<T>` metadata paired with Netty `EventLoopGroup` (`NioIoHandler`) and `QuicSslContext`, eliminating runtime reflection proxies where fast startup or low RSS matters.

## gRPC Deadlines, mTLS, and Streams

## gRPC-Java: Deadlines, mTLS, `CallCredentials` & Bi-Di Streams

Distilled from cross-source engineering best practices and official documentation.

### Deadlines, mTLS & `CallCredentials`

```java
ChannelCredentials creds = TlsChannelCredentials.newBuilder()
    .trustManager(caCertFile)
    .keyManager(clientCertFile, clientKeyFile)
    .build();
ManagedChannel channel = Grpc.newChannelBuilder("api.example.com:443", creds).build();
GreeterGrpc.GreeterBlockingStub stub = GreeterGrpc.newBlockingStub(channel)
    .withDeadlineAfter(1500, TimeUnit.MILLISECONDS);
```

- Always set per-call `withDeadlineAfter(...)` and handle `DEADLINE_EXCEEDED` so remaining budgets propagate downstream.
- Pass secret bearer tokens through **`CallCredentials`** (enforces TLS transport). Reserve **`ClientInterceptor`** for non-secret correlation/trace/tenant metadata only.
- **Anti-Pattern**: never ship `InsecureChannelCredentials.create` or `.overrideAuthority("foo.test.google.fr")` (plaintext / breaks SAN hostname verification).

### Bounded Bi-Directional `StreamObserver`

- Implement `onNext`, `onError`, and `onCompleted` explicitly.
- Cancel outbound calls via `requestObserver.onError(e)` on runtime failures.
- Bound `CountDownLatch.await(...)` with explicit timeouts so stalled streams never leak threads.

## Netty 4.2 ByteBuf and TLS

## Netty `4.2`: `ByteBuf` Lifecycle, `CompositeByteBuf` & TLS `1.3`

Distilled from cross-source engineering best practices and official documentation.

### Reference-Counted `ByteBuf` Safety

```java
try {
    processFrame(buf);
} finally {
    ReferenceCountUtil.release(buf);
}
```

- Always release unconsumed direct/pooled `ByteBuf` instances in `try/finally` (including early-return and exception paths).
- Run CI tests with **`-Dio.netty.leakDetection.level=PARANOID`** to expose off-heap direct-memory leaks immediately.

### Bounded Zero-Copy `CompositeByteBuf` & TLS `1.3`

- Aggregate protocol headers and bodies zero-copy with `ByteBufAllocator.compositeBuffer` using an explicit **`maxNumComponents`** bound so arrays cannot grow unboundedly.
- Configure `SslContextBuilder` explicitly with `.protocols("TLSv1.3", "TLSv1.2")` to block TLS downgrade attacks.
- Close caller-provided certificate/key `InputStream`s immediately after `build` to prevent FD leaks.

## OkHttp Singleton Pooling

## `OkHttp`: Singleton Pooling, `newBuilder` & Timeouts

Distilled from cross-source engineering best practices and official documentation.

### Reuse One Shared `OkHttpClient`

- `OkHttpClient` owns a `ConnectionPool` (default 5 idle / 5 min) and `Dispatcher` thread pool.
- **Anti-Pattern**: constructing `new OkHttpClient` per HTTP request exhausts OS sockets and threads under load.
- Derive per-service timeout or interceptor variants via **`sharedClient.newBuilder`** (shares the underlying pool and dispatcher cleanly).

### Explicit Timeout Configuration (Kotlin)

```kotlin
val sharedClient: OkHttpClient = OkHttpClient.Builder()
    .connectTimeout(Duration.ofSeconds(3))
    .readTimeout(Duration.ofSeconds(10))
    .writeTimeout(Duration.ofSeconds(10))
    .callTimeout(Duration.ofSeconds(15))
    .build()

val shortClient: OkHttpClient = sharedClient.newBuilder()
    .callTimeout(Duration.ofSeconds(2))
    .build()
```

Always close response bodies (`response.use {... }`) so connections return to the pool promptly.

## Gateway Rate Limiting and Micronaut

## Spring Cloud Gateway & `Micronaut 5.3.x`

Distilled from cross-source engineering best practices and official documentation.

### Fail-Closed Gateway Rate Limiting

- Keep **`denyEmptyKey = true`** (`403 FORBIDDEN`) on `RequestRateLimiterGatewayFilterFactory`.
- Setting `denyEmptyKey = false` fails open whenever a tenant/user key resolver returns empty, allowing unauthenticated/malformed traffic to bypass rate limits entirely.

### `TokenRelayGatewayFilterFactory` Caveats

- Upstream `TokenRelay` carries edge cases around empty principals and `Mono.defer` wrapping.
- Always write explicit integration tests covering **anonymous requests**, **expired tokens**, and **missing refresh sessions** at gateway routes.

### `Micronaut 5.3.x` Compile-Time DI

- Consider `Micronaut` when low RSS, fast startup, or GraalVM native images outweigh Spring Boot's larger ecosystem.
- Compile-time `BeanDefinition` eliminates runtime reflection proxies and pairs directly with Netty `EventLoopGroup` (`NioIoHandler`) and `QuicSslContext`.

## Quick Reference Summary

## JVM Web, gRPC, Netty & Security

### 1. Spring Security, Gateway & Micronaut (,)

- Use OAuth2 JWT + `@EnableMethodSecurity` (never self-invoke `@PreAuthorize` methods inside the same bean).
- Use BFF Auth Code + CSRF protection for browser apps; disable CSRF **only** on pure stateless bearer-token APIs.
- Keep `Spring Cloud Gateway` rate-limiting **`denyEmptyKey = true`** (fail-closed) and audit `TokenRelay` edge cases.
- Use `Micronaut 5.3.x` compile-time `BeanDefinition` + Netty/QUIC when fast startup/GraalVM Native matters.

### 2. gRPC-Java, Netty 4.2 & OkHttp (--, --)

- Set explicit gRPC deadlines, use **`TlsChannelCredentials`** mTLS + `CallCredentials` (never `InsecureChannelCredentials` or `.overrideAuthority`), and bound bi-di `StreamObserver` flow control.
- Restrict gRPC `ClientInterceptor` metadata injection to non-secret headers.
- On **Netty `4.2`**, release every `ByteBuf` via `ReferenceCountUtil.release`, cap `CompositeByteBuf` sizes, and enforce TLS `1.3`/`1.2` (close TLS `InputStream`s deterministically).
- Share a singleton **`OkHttpClient`** and customize per-call timeouts with `.newBuilder`.
