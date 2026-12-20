# 01. `IHttpClientFactory`, `SocketsHttpHandler`, Proxies & Streaming

## Contents

- [1. Typed vs. Named Clients & Handler Lifetimes](#1-typed-vs-named-clients--handler-lifetimes)
- [2. Production `SocketsHttpHandler` Tuning & HTTP/2](#2-production-socketshttphandler-tuning--http2)
- [3. Corporate Egress Proxies (`WebProxy`)](#3-corporate-egress-proxies-webproxy)
- [4. Streaming Bodies, Deadlines & Linked Cancellation](#4-streaming-bodies-deadlines--linked-cancellation)
- [5. Socket Exhaustion, Captured Handler & DNS Pitfalls](#5-socket-exhaustion-captured-handler--dns-pitfalls)

## 1. Typed vs. Named Clients & Handler Lifetimes

Prefer **typed clients** (`AddHttpClient<ICatalogApi, CatalogApi>`) for strong
typing, clean DI composition, and straightforward unit testing with stub
handlers. Reserve named clients for multiple dynamic profiles sharing one
generic helper, and keep client names in `internal static class` constants to
prevent magic-string drift.

```csharp
internal static class HttpClientNames
{
    public const string Billing = "billing";
}

builder.Services.AddHttpClient<ICatalogApi, CatalogApi>(client =>
{
    client.BaseAddress = new Uri("https://catalog.internal/");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    ConnectTimeout = TimeSpan.FromSeconds(5),
    AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip,
    AllowAutoRedirect = false,
    UseCookies = false
})
.SetHandlerLifetime(Timeout.InfiniteTimeSpan); // safe because SocketsHttpHandler rotates DNS
```

| Lifetime Mode | DNS Refresh Mechanism | Scope Safety | Use When |
| --- | --- | --- | --- |
| `AddHttpClient` default (`2 min`) | Factory rotates handler pipeline | Safe if handlers are stateless/transient | General ASP.NET Core services |
| `SocketsHttpHandler` + `PooledConnectionLifetime` + `SetHandlerLifetime(Timeout.InfiniteTimeSpan)` | TCP-level socket recycling | Avoids handler rebuild churn and captive cookie drift | High-RPS services and singletons |
| Single `new HttpClient(socketsHandler)` (no factory) | Only via `PooledConnectionLifetime` | Manual `Dispose` required | Short-lived CLIs / minimal AOT hosts without DI |

**Critical rule**: Always instantiate a **fresh** `new SocketsHttpHandler`
inside the `ConfigurePrimaryHttpMessageHandler(() => ...)` lambda. Capturing
an external handler instance breaks rotation and throws
`ObjectDisposedException` when the factory retires the first handler.

Never inject a transient typed client directly into a singleton unless the
handler lifetime is `InfiniteTimeSpan` with `PooledConnectionLifetime` set;
otherwise inject `IHttpClientFactory` into the singleton and call
`CreateClient(...)` per operation.

## 2. Production `SocketsHttpHandler` Tuning & HTTP/2

For high-throughput internal HTTP/2 backends behind L4/L7 proxies, enable
keep-alive pings so half-open NAT connections fail fast instead of hanging
until request timeout.

```csharp
static SocketsHttpHandler CreateProductionSocketsHandler() => new()
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    PooledConnectionIdleTimeout = TimeSpan.FromSeconds(60),
    ConnectTimeout = TimeSpan.FromSeconds(5),
    MaxConnectionsPerServer = 100,
    EnableMultipleHttp2Connections = true,
    KeepAlivePingDelay = TimeSpan.FromSeconds(30),
    KeepAlivePingTimeout = TimeSpan.FromSeconds(10),
    KeepAlivePingPolicy = HttpKeepAlivePingPolicy.Always,
    ResponseDrainTimeout = TimeSpan.FromSeconds(2),
    MaxResponseDrainSize = 1024 * 1024,
    AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip,
    AllowAutoRedirect = false,
    UseCookies = false
};
```

| Property | Recommended Default | Risk If Misconfigured |
| --- | --- | --- |
| `PooledConnectionLifetime` | `1--5` min | `InfiniteTimeSpan` pins stale DNS forever behind cloud/K8s LBs |
| `PooledConnectionIdleTimeout` | `60s` | Too high holds idle FDs; too low causes TLS reconnect churn |
| `ConnectTimeout` | `2--5s` | Default infinite stalls threads on blackholed IPs |
| `MaxConnectionsPerServer` | Explicit bound (e.g., `100`) | Unbounded bursts overwhelm upstream servers |
| `EnableMultipleHttp2Connections` | `true` | Single TCP connection saturates `MAX_CONCURRENT_STREAMS` |
| `UseCookies` | `false` on bearer APIs | `true` bleeds `CookieContainer` state across unrelated callers |
| `AllowAutoRedirect` | `false` on APIs | `true` can follow open redirects, leak headers, or hit metadata SSRF |

## 3. Corporate Egress Proxies (`WebProxy`)

`BypassOnLocal = true` only bypasses loopback and dotless hostnames. Add
explicit `BypassList` regexes for internal cluster FQDNs, and install private
root CAs into the OS/container trust store instead of disabling TLS validation.

```csharp
.ConfigurePrimaryHttpMessageHandler(sp =>
{
    var proxyUrl = sp.GetRequiredService<IConfiguration>()["EgressProxy:Url"];
    var handler = CreateProductionSocketsHandler();

    if (!string.IsNullOrWhiteSpace(proxyUrl))
    {
        handler.Proxy = new WebProxy(proxyUrl, BypassOnLocal: true)
        {
            BypassList = [@"\.internal\.local$", @"\.svc\.cluster\.local$"],
            UseDefaultCredentials = true
        };
    }

    return handler;
});
```

Do not route end-to-end mTLS or DPoP-bound traffic through a TLS-inspecting
MITM proxy (certificate re-signing breaks client-cert/proof binding), and never
hardcode proxy passwords in source code.

## 4. Streaming Bodies, Deadlines & Linked Cancellation

By default, `GetAsync` buffers the entire response body before returning. For
large downloads, pass `HttpCompletionOption.ResponseHeadersRead`, check
`ContentLength`, enforce a hard byte ceiling while copying, and dispose
`HttpResponseMessage` immediately so the pooled connection returns promptly.

```csharp
const long MaxDownloadBytes = 100L * 1024 * 1024;

using var resp = await http.GetAsync(
    $"/artifacts/{Uri.EscapeDataString(artifactId)}",
    HttpCompletionOption.ResponseHeadersRead,
    ct);
resp.EnsureSuccessStatusCode();

if (resp.Content.Headers.ContentLength is > MaxDownloadBytes)
    throw new InvalidDataException("Artifact exceeds maximum allowed size.");

await using var src = await resp.Content.ReadAsStreamAsync(ct);
await CopyBoundedAsync(src, destinationStream, MaxDownloadBytes, ct);
```

For uploads, wrap forward-only or seekable file streams directly in
`StreamContent` (e.g., `bufferSize: 64 * 1024`) instead of loading files with
`File.ReadAllBytesAsync`.

For per-request deadlines, never mutate `HttpClient.Timeout` after the first
send (throws `InvalidOperationException`). Use a linked
`CancellationTokenSource` or a Polly timeout strategy:

```csharp
using var deadlineCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
deadlineCts.CancelAfter(TimeSpan.FromSeconds(5));

using var resp = await http.GetAsync(
    "/status",
    HttpCompletionOption.ResponseHeadersRead,
    deadlineCts.Token);
```

## 5. Socket Exhaustion, Captured Handler & DNS Pitfalls

- **Socket exhaustion (`TIME_WAIT`)**: Never allocate `using var client = new HttpClient()`
  inside request handlers or loops. Use `AddHttpClient<T>`.
- **Captured handler (`ObjectDisposedException`)**: Never instantiate
  `var shared = new SocketsHttpHandler()` outside `ConfigurePrimaryHttpMessageHandler`.
- **Stale DNS**: Never keep `private static readonly HttpClient Shared = new()`
  without a `SocketsHttpHandler` setting `PooledConnectionLifetime`.
- **Leaked socket with `ResponseHeadersRead`**: Always wrap `HttpResponseMessage`
  in `using var resp = ...`.
- **Silent non-ASCII/injection in URIs**: Validate base addresses as absolute
  `https://` URIs without embedded credentials or query strings, and escape
  dynamic path segments with `Uri.EscapeDataString`.
- **Bounded batch requests**: Guard `ids.Count == 0` (return `[]`) and cap batch
  sizes (e.g., `<= 100`) before building query strings.
