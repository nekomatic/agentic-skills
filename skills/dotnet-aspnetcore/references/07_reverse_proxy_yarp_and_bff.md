# 07. Reverse Proxy, YARP & BFF Edge Security (.NET 8--10)

## Contents

- [1. Declarative Config (`LoadFromConfig`), Health Checks & Affinity](#1-declarative-config-loadfromconfig-health-checks--affinity)
- [2. Direct `IHttpForwarder`, `MapForwarder` & `HttpTransformer`](#2-direct-ihttpforwarder-mapforwarder--httptransformer)
- [3. BFF Cookie-to-Bearer Transform & Header Scrubbing](#3-bff-cookie-to-bearer-transform--header-scrubbing)
- [4. SSRF Defense, ForwardedHeaders & TLS Rules](#4-ssrf-defense-forwardedheaders--tls-rules)
- [5. Advanced Hosting (Code Config, Metrics, K8s Ingress, HTTP.sys)](#5-advanced-hosting-code-config-metrics-k8s-ingress-httpsys)
- [6. Checklist](#6-checklist)

## 1. Declarative Config (`LoadFromConfig`), Health Checks & Affinity

Use `Yarp.ReverseProxy` with `LoadFromConfig` when route topology, pools,
session affinity, and health probes come from `IConfiguration`. Keep
`AllowedHosts` explicit, pair active probes with passive `TransportFailureRate`
checks, and mark affinity cookies `HttpOnly` + `SecurePolicy: "Always"`:

```json
{
  "AllowedHosts": "api.example.com;gateway.internal",
  "ReverseProxy": {
    "Routes": {
      "catalogRoute": {
        "ClusterId": "catalogCluster",
        "AuthorizationPolicy": "ApiAccess",
        "Match": { "Path": "/api/catalog/{**remainder}", "Methods": [ "GET", "POST" ] },
        "Transforms": [
          { "PathRemovePrefix": "/api/catalog" },
          { "RequestHeader": "X-Gateway", "Set": "edge-yarp" }
        ]
      }
    },
    "Clusters": {
      "catalogCluster": {
        "LoadBalancingPolicy": "PowerOfTwoChoices",
        "SessionAffinity": {
          "Enabled": true,
          "Policy": "HashCookie",
          "FailurePolicy": "Redistribute",
          "AffinityKeyName": ".Edge.Affinity",
          "Cookie": { "Path": "/", "HttpOnly": true, "SameSite": "Lax", "SecurePolicy": "Always", "IsEssential": true }
        },
        "HealthCheck": {
          "Active": { "Enabled": true, "Interval": "00:00:10", "Timeout": "00:00:05", "Policy": "ConsecutiveFailures", "Path": "/health/ready" },
          "Passive": { "Enabled": true, "Policy": "TransportFailureRate", "ReactivationPeriod": "00:00:15" },
          "AvailableDestinationsPolicy": "HealthyOrPanic"
        },
        "HttpClient": { "SslProtocols": [ "Tls13", "Tls12" ], "DangerousAcceptAnyServerCertificate": false, "MaxConnectionsPerServer": 512, "EnableMultipleHttp2Connections": true },
        "HttpRequest": { "ActivityTimeout": "00:01:30", "Version": "2", "VersionPolicy": "RequestVersionOrLower", "AllowResponseBuffering": false },
        "Destinations": {
          "node1": { "Address": "https://catalog-1.internal:8443" },
          "node2": { "Address": "https://catalog-2.internal:8443" }
        }
      }
    }
  }
}
```

## 2. Direct `IHttpForwarder`, `MapForwarder` & `HttpTransformer`

Use `AddHttpForwarder()` + `IHttpForwarder` (or `app.MapForwarder`) when routing
lives in C# code. Construct **one shared `HttpMessageInvoker`** with a locked-down
`SocketsHttpHandler`, build URIs with `RequestUtilities.MakeDestinationAddress`,
clear `Host` so the destination authority applies, and inspect `ForwarderError`:

```csharp
using var invoker = new HttpMessageInvoker(new SocketsHttpHandler
{
    UseProxy = false,
    AllowAutoRedirect = false,
    AutomaticDecompression = DecompressionMethods.None,
    UseCookies = false,
    EnableMultipleHttp2Connections = true,
    ActivityHeadersPropagator = new ReverseProxyPropagator(DistributedContextPropagator.Current),
    ConnectTimeout = TimeSpan.FromSeconds(15)
});

app.MapForwarder("/guide/{**path}", "https://guide.internal", b => b.AddPathRemovePrefix("/guide"));
```

For reusable config-driven transforms, implement `ITransformProvider` with
`ValidateRoute` / `ValidateCluster` and keep `Apply` idempotent (YARP re-runs
it on every config reload).

## 3. BFF Cookie-to-Bearer Transform & Header Scrubbing

YARP forwards unknown inbound request headers by default. Always strip
spoofable identity headers (`X-User-Id`, `X-Roles`, `X-Tenant-Id`) before
injecting server-verified claims or OAuth access tokens retrieved from the
server-side auth cookie:

```csharp
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(txBuilder =>
    {
        if (string.Equals("ApiAccess", txBuilder.Route.AuthorizationPolicy, StringComparison.Ordinal))
        {
            txBuilder.AddRequestTransform(async tx =>
            {
                tx.ProxyRequest.Headers.Remove("X-User-Id");
                tx.ProxyRequest.Headers.Remove("X-Roles");
                tx.ProxyRequest.Headers.Remove("X-Tenant-Id");

                var ticket = await tx.HttpContext.AuthenticateAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);
                var token = ticket.Properties?.GetTokenValue("access_token");
                if (string.IsNullOrEmpty(token))
                {
                    tx.HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                tx.ProxyRequest.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
            });
        }
    });
```

## 4. SSRF Defense, ForwardedHeaders & TLS Rules

- **Never forward to a caller-supplied URL** (blocks SSRF to cloud metadata
  `169.254.169.254` or internal LAN). Map logical route keys through a fixed
  server-side allowlist of HTTPS origins.
- **Never set `DangerousAcceptAnyServerCertificate = true`** in production.
- Configure `ForwardedHeadersOptions.KnownIPNetworks` (`.NET 10`, zero
  `ASPDEPR005`) with exact ingress CIDRs and `ForwardLimit`, and call
  `app.UseForwardedHeaders()` before auth and `MapReverseProxy()`.
- Set a fail-closed `FallbackPolicy` (`RequireAuthenticatedUser`) and mark
  intentionally public routes explicitly with `"AuthorizationPolicy": "Anonymous"`.

## 5. Advanced Hosting (Code Config, Metrics, K8s Ingress, HTTP.sys)

- **Code-driven config**: Use `LoadFromMemory` / `InMemoryConfigProvider` and
  `IProxyConfigFilter`; lock down any dynamic update endpoint to internal admin.
- **Metrics**: Wire `IMetricsConsumer` (`ForwarderMetrics`,
  `NameResolutionMetrics`, `KestrelMetrics`) and restrict `/metrics` to an
  internal management port or authorized policy.
- **Kubernetes Ingress**: `LoadFromMessages` with `ReceiverOptions` drives live
  ingress updates from the K8s controller; pair with automated TLS management.
- **Windows HTTP.sys delegation**: Guard `UseHttpSysDelegation` with
  `OperatingSystem.IsWindows()`. Note that response-side middleware and session
  affinity do not run on kernel-delegated responses.

## 6. Checklist

- `[ ]` Zero caller-controlled destination URIs (strict HTTPS origin allowlist).
- `[ ]` `DangerousAcceptAnyServerCertificate` is `false`; `AllowedHosts` is explicit.
- `[ ]` `SocketsHttpHandler` sets `UseProxy = false`, `AllowAutoRedirect = false`, `UseCookies = false`, `AutomaticDecompression = None`.
- `[ ]` Inbound `X-User-Id`, `X-Roles`, and `X-Tenant-Id` are scrubbed before forwarding.
- `[ ]` `FallbackPolicy` fails closed; `/metrics` and config-update routes are internal-only.
- `[ ]` `KnownIPNetworks` + `ForwardLimit` configured before `UseAuthentication` / `MapReverseProxy`.
