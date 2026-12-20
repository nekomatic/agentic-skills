# 04. YARP Reverse Proxy, Load Balancing & `.NET 10` Forwarded Headers

Configure `YARP` (`dotnet/yarp`, MIT) securely for API gateways, BFF edge
hosts, and internal dynamic routers without introducing SSRF, smuggling, or
header-spoofing flaws.

## Proxy Mode Decision Table

| Option | Apply When | Do NOT Apply When | Key Risk |
| --- | --- | --- | --- |
| `LoadFromConfig` (`appsettings.json`) | Static routes + `PowerOfTwoChoices` + active/passive health checks | Dynamic tenant-driven control planes | Missing `AuthorizationPolicy` leaves routes anonymous |
| Direct `IHttpForwarder` / `InMemoryConfigProvider` | Atomic runtime route swaps, BFF token injection, SaaS gateways | Target URL derived from unvalidated user input | **SSRF** if host allowlist omitted |
| Open Forward / `CONNECT` Proxy | Never without strict egress allowlist + egress auth | Public or multi-tenant hosts | Arbitrary tunneling / cloud metadata SSRF |

## `.NET 10` Forwarded Headers (`KnownIPNetworks`, Zero `ASPDEPR005`)

On `.NET 10`, `KnownNetworks` is deprecated (`ASPDEPR005`). Always configure
explicit trusted proxy CIDRs via **`KnownIPNetworks`**:

```csharp
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1; // Exact hop count of trusted load balancers
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(new IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
});
```

## Minimal Hardened YARP Registration

```csharp
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build()); // Deny-by-default on unannotated routes!

var app = builder.Build();
app.UseForwardedHeaders(); // Must run before auth/rate-limiting/redirects!
app.UseAuthentication();
app.UseAuthorization();
app.MapReverseProxy();
```

## SSRF Allowlist Guard for `IHttpForwarder`

- Validate destination scheme is `https` (unless explicit trusted mesh mTLS).
- Match destination host against a **closed allowlist** of internal cluster
 DNS names -- never pass raw query/header URLs straight to `SendAsync`.
- Strip untrusted hop-by-hop and internal identity headers (`X-User-Id`,
 `X-Tenant-Id`) on ingress before setting verified claims on egress.

## Verification Checklist

- [ ] `UseForwardedHeaders` uses `.NET 10` `KnownIPNetworks` + exact `ForwardLimit`.
- [ ] `FallbackPolicy` denies unauthenticated proxy traffic unless explicitly anonymous.
- [ ] `PowerOfTwoChoices` load balancing paired with active/passive health checks.
- [ ] Dynamic `IHttpForwarder` routes validate against a strict host/scheme allowlist.
- [ ] Internal trust headers are overwritten on ingress to block spoofing.
