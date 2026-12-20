# 05. `Flurl.Http` Hardening & Safe Migration

> **Native AOT & Greenfield Guidance**: `Flurl.Http` (`tmenier/Flurl`, MIT;
> targets `netstandard2.0` / `net6.0`, consumed on `.NET 8/9/10`) is convenient
> for existing JIT applications, but its built-in serializer and dynamic APIs
> are not marked `IsAotCompatible`. For greenfield or Native AOT `.NET 8--10`
> services, prefer `IHttpClientFactory` + typed `HttpClient` or source-generated
> `Refit`.

## Contents

- [1. Safe `Url` Builder & SSRF Guards](#1-safe-url-builder--ssrf-guards)
- [2. DI `IFlurlClientCache` vs. Static `FlurlHttp`](#2-di-iflurlclientcache-vs-static-flurlhttp)
- [3. `SocketsHttpHandler`, Redirects & Middleware](#3-socketshttphandler-redirects--middleware)
- [4. Multipart Uploads & Bounded Downloads](#4-multipart-uploads--bounded-downloads)
- [5. Scoped `CookieSession` & Custom `ISerializer`](#5-scoped-cookiesession--custom-iserializer)
- [6. Errors, Events & `HttpTest` Isolation](#6-errors-events--httptest-isolation)
- [7. `TryAdd` Startup Race & Global State Pitfalls](#7-tryadd-startup-race--global-state-pitfalls)

## 1. Safe `Url` Builder & SSRF Guards

Build URLs via `AppendPathSegment` and `SetQueryParams` (never string
interpolation) so `/`, `?`, `&`, `#`, and Unicode encode properly. Use
`NullValueHandling.Remove` for optional filter parameters; pass arrays to
`SetQueryParam` for repeated keys (`?tag=a&tag=b`).

Validate `parsed.Scheme == "https"` and an explicit host allowlist before
calling `AppendPathSegment` on any user- or config-supplied base URL. Do not
put bearer tokens or secrets into query parameters where proxies log them.

## 2. DI `IFlurlClientCache` vs. Static `FlurlHttp`

Pre-configure **all** named clients synchronously at host startup in a DI
singleton `IFlurlClientCache`. Never call static `"https://...".GetJsonAsync`
global extensions or `new FlurlClient(url)` per request.

```csharp
builder.Services.AddSingleton<IFlurlClientCache>(_ => new FlurlClientCache()
    .Add("orders", "https://orders.internal", cb => cb
        .WithTimeout(TimeSpan.FromSeconds(15))
        .WithSettings(s =>
        {
            s.Redirects.Enabled = false;
            s.Redirects.AllowSecureToInsecure = false;
            s.Redirects.ForwardAuthorizationHeader = false;
            s.Redirects.ForwardHeaders = false;
        })
        .UseSocketsHttpHandler(h =>
        {
            h.PooledConnectionLifetime = TimeSpan.FromMinutes(2);
            h.PooledConnectionIdleTimeout = TimeSpan.FromSeconds(60);
            h.ConnectTimeout = TimeSpan.FromSeconds(5);
            h.EnableMultipleHttp2Connections = true;
            h.AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip;
            h.UseCookies = false;
            h.AllowAutoRedirect = false;
        })));
```

| Mode | Parallel Test Isolation | Multi-Tenant Safety | Verdict |
| --- | --- | --- | --- |
| DI singleton `IFlurlClientCache` (startup-configured) | `[+]` Clean per-host | `[+]` Explicit named clients | Retain if already invested |
| Static `FlurlHttp.Clients` global cache | `[-]` Cross-test collisions | `[-]` Global header bleed | Avoid in services/libraries |
| `new FlurlClient(url)` per request | `[-]` Socket exhaustion | `[-]` Leaks connections | Never |

## 3. `SocketsHttpHandler`, Redirects & Middleware

Flurl reimplements redirect handling in managed code (`RedirectSettings`).
Keep `h.AllowAutoRedirect = false` on `SocketsHttpHandler`, and on Flurl
enforce `s.Redirects.Enabled = false` for strict internal APIs (or at minimum
`MaxAutoRedirects = 3`, `AllowSecureToInsecure = false`,
`ForwardAuthorizationHeader = false`, and `ForwardHeaders = false`).

Attach tracing, idempotency, or bearer-token `DelegatingHandler`s via
`cb.AddMiddleware(...)` without replacing Flurl's internal
`SocketsHttpHandler`.

## 4. Multipart Uploads & Bounded Downloads

- Send `Idempotency-Key` explicitly on JSON `POST` mutations.
- Upload files via `PostMultipartAsync` using a `Stream` and sanitized
  `Path.GetFileName(localPath)` rather than buffering byte arrays.
- **`DownloadFileAsync` and `GetBytesAsync` have no built-in byte ceiling.**
  For untrusted or variable-size downloads, send with
  `HttpCompletionOption.ResponseHeadersRead`, check `ContentLength`, and copy
  through a bounded stream helper with `cancellationToken: ct`.

## 5. Scoped `CookieSession` & Custom `ISerializer`

- Keep `UseCookies = false` on shared pooled clients. Isolate stateful login
  flows inside a `using var session = new CookieSession(_client);` -- never
  store a mutable `CookieJar` in a static field shared across users.
- Replace Flurl's default serializer with a custom `ISerializer` wrapping
  `JsonSerializerOptions` (`MaxDepth = 32`, `.NET 10`
  `AllowDuplicateProperties = false`, `JsonSerializerContext`) when trimming or
  strict parsing is needed. Throw cleanly on unexpected `null` deserialization.

## 6. Errors, Events & `HttpTest` Isolation

- Use `.AllowHttpStatus("404")` for expected `4xx` statuses.
- Catch `FlurlHttpTimeoutException` and `FlurlHttpException` separately, and
  surface only status codes (`ex.StatusCode ?? 502`) -- never return raw
  `await ex.GetResponseStringAsync()` bodies to external callers.
- Keep `BeforeCall` / `AfterCall` / `OnError` (`FlurlEventHandler`) hooks
  restricted to structured metrics/status logging (no auth headers, cookies, or
  bodies).
- Wrap unit-test fakes in `using var httpTest = new HttpTest();`. `HttpTest`
  uses ambient `AsyncLocal` state, so avoid mutating static `FlurlHttp.Clients`
  in parallel tests.

## 7. `TryAdd` Startup Race & Global State Pitfalls

`FlurlClientCache.Add("api", url, configure)` publishes a `Lazy<IFlurlClient>`
into its `ConcurrentDictionary` **before** executing `configure`. Calling
`.Add(...)` lazily inside concurrent request handlers causes threads to observe
unconfigured clients (missing timeouts, redirects, or headers). Always register
and configure every named client eagerly during single-threaded host startup.
