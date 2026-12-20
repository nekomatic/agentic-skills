# 02. `DelegatingHandler` Ordering, Auth, Redaction & Telemetry

## Contents

- [1. Canonical Handler Ordering (Outer to Inner)](#1-canonical-handler-ordering-outer-to-inner)
- [2. Per-Request Auth, HTTPS Discovery & Captive Deps](#2-per-request-auth-https-discovery--captive-deps)
- [3. gRPC Client Handler Reuse & Log Hygiene](#3-grpc-client-handler-reuse--log-hygiene)
- [4. Extended HTTP Client Logging & Redaction](#4-extended-http-client-logging--redaction)
- [5. Latency Telemetry & Request Metadata](#5-latency-telemetry--request-metadata)
- [6. Path-Only Deprecation Warning Handler](#6-path-only-deprecation-warning-handler)

## 1. Canonical Handler Ordering (Outer to Inner)

`IHttpClientBuilder` executes handlers in **registration order** (first added
runs outermost):

```text
Caller
  -> 1. Telemetry / Metrics / Deprecation Handler (outermost: full call + retries)
  -> 2. Resilience Handler (AddStandardResilienceHandler: retries inner pipeline)
  -> 3. Auth / Token Refresh / DPoP Handler (innermost: fresh token per attempt!)
  -> 4. SocketsHttpHandler (wire transport)
```

Placing auth *outside* retry replays an expired bearer token or single-use DPoP
proof on every retry attempt, converting transient `401` or network faults into
permanent failures.

Always register handlers with `TryAddTransient<THandler>()` to prevent
duplicate pipeline entries and avoid `Singleton` lifetime leaks.

## 2. Per-Request Auth, HTTPS Discovery & Captive Deps

Restrict `ServiceDiscoveryOptions.AllowedSchemes = ["https"]` so service
discovery never downgrades outbound calls to plaintext `http://`.

Inside a transient `DelegatingHandler`:
- Verify `request.RequestUri?.Scheme == Uri.UriSchemeHttps` and check an
  explicit host allowlist before attaching `Authorization`.
- Mutate `request.Headers.Authorization` per call -- **never** mutate
  `HttpClient.DefaultRequestHeaders.Authorization` (races bleed User A's token
  onto User B's request).
- Never store mutable per-request fields on a `DelegatingHandler` instance.
- Never capture a scoped DI service (such as `ITenantContext` or `DbContext`)
  in a pooled `DelegatingHandler` constructor; resolve per-request context via
  `IHttpContextAccessor` (or `AsyncLocal` / explicit request options).

```csharp
builder.Services.Configure<ServiceDiscoveryOptions>(o =>
{
    o.AllowedSchemes = ["https"];
});
builder.Services.TryAddTransient<TrustedBearerTokenHandler>();

var billing = builder.Services.AddHttpClient<IBillingApi, BillingApi>(
    c => c.BaseAddress = new Uri("https://billing.internal/"));

// Outer resilience -> inner auth handler refreshes token on every attempt.
billing.AddStandardResilienceHandler(o => o.Retry.DisableForUnsafeHttpMethods());
billing.AddHttpMessageHandler<TrustedBearerTokenHandler>();
```

## 3. gRPC Client Handler Reuse & Log Hygiene

`AddGrpcClient<T>` returns `IHttpClientBuilder` and reuses the exact same
`.AddHttpMessageHandler<TrustedBearerTokenHandler>()` ordering contract. In
gRPC `ClientLoggerInterceptor` implementations, log only the RPC method name
and `StatusCode` -- never serialize full DTO payloads (`$"{response}"`) or auth
metadata into log sinks.

## 4. Extended HTTP Client Logging & Redaction

Prefer `Microsoft.Extensions.Http.Diagnostics` extended logging over custom
`DelegatingHandler` string dumps. Pair `RemoveAllLoggers()` with
`AddExtendedHttpClientLogging(...)` so the default unredacted
`System.Net.Http.HttpClient` logger cannot emit duplicate records containing
raw query strings.

```csharp
builder.Services.AddRedaction(rb =>
{
    rb.SetRedactor<ErasingRedactor>(new DataClassificationSet(DataTaxonomy.SensitiveData));
});

builder.Services.AddHttpClient<PaymentsClient>(c =>
    c.BaseAddress = new Uri("https://payments.internal/"))
    .RemoveAllLoggers()
    .AddExtendedHttpClientLogging(options =>
    {
        options.LogBody = false; // keep off in production unless strictly sanitized
        options.BodySizeLimit = 4 * 1024;
        options.BodyReadTimeout = TimeSpan.FromSeconds(1);
        options.RequestHeadersDataClasses.Add("User-Agent", DataClassification.None);
        options.RequestHeadersDataClasses.Add("Authorization", DataTaxonomy.SensitiveData);
        options.ResponseHeadersDataClasses.Add("Set-Cookie", DataTaxonomy.SensitiveData);
        options.RequestPathLoggingMode = OutgoingPathLoggingMode.Formatted;
        options.RequestPathParameterRedactionMode = HttpRouteParameterRedactionMode.Strict;
    });
```

Startup `LoggingOptionsValidator` rejects contradictory combinations (such as
zero `BodySizeLimit` or invalid timeouts when `LogBody = true`). Keep
`RequestPathParameterRedactionMode.Strict` so route parameters like
`/users/{email}` or `/tokens/{tok}` are redacted unless explicitly classified.

When body logging is temporarily enabled in staging for non-PII envelopes,
restrict `RequestBodyContentTypes` and `ResponseBodyContentTypes` to explicit
text/JSON media types (`application/json`, `application/problem+json`) so
binary uploads, PDFs, or protobuf blobs are never buffered into logs.

Bind configuration cleanly with startup validation:

```csharp
builder.Services.AddOptions<LoggingOptions>()
    .BindConfiguration("HttpDiagnostics:Logging")
    .ValidateOnStart();
```

## 5. Latency Telemetry & Request Metadata

`AddHttpClientLatencyTelemetry` hooks into `System.Net.Http` `EventSource`
milestones (DNS resolution, TCP connect, TLS handshake, request send, TTFB)
without wrapping handlers in manual `Stopwatch` code.

```csharp
builder.Services.AddLatencyContext();
builder.Services.AddHttpClientLatencyTelemetry(options =>
{
    options.EnableDetailedLatencyBreakdown = true;
});

// On ASP.NET Core hosts, pair with checkpoint middleware:
app.UseRequestCheckpoint();
```

Benchmark `EnableDetailedLatencyBreakdown` on extreme-RPS (> 50k RPS) clients
and toggle via `IOptionsMonitor` or feature flag if profiling shows overhead.

Diagnosing p99 breakdowns:
- High **DNS** time: `PooledConnectionLifetime` too short or CoreDNS throttling.
- High **TCP/TLS** time: pool churn or missing `EnableMultipleHttp2Connections`.
- High **TTFB** (after request sent): downstream server saturation, not client sockets.

Attach low-cardinality route templates via `SetRequestMetadata` so logs,
metrics, and traces group `/orders/123` and `/orders/456` under
`/orders/{orderId}` without leaking PII:

```csharp
using var request = new HttpRequestMessage(HttpMethod.Get, $"/orders/{orderId}");
request.SetRequestMetadata(new RequestMetadata
{
    DependencyName = "OrdersApi",
    RequestName = "GetOrderById",
    RequestRoute = "/orders/{orderId}"
});
```

## 6. Path-Only Deprecation Warning Handler

Never log `request.RequestUri?.ToString()` inside deprecation or error
handlers -- query strings permanently leak tokens and PII into log aggregators.
Log strictly `request.RequestUri?.GetLeftPart(UriPartial.Path)`.

```csharp
internal sealed class DeprecationWarningHandler(
    ILogger<DeprecationWarningHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var response = await base.SendAsync(request, ct);
        if (response.Headers.TryGetValues("Sunset", out var sunset))
        {
            logger.LogWarning(
                "Deprecated endpoint {Path}; Sunset={Sunset}",
                request.RequestUri?.GetLeftPart(UriPartial.Path),
                string.Join(",", sunset));
        }
        return response;
    }
}
```
