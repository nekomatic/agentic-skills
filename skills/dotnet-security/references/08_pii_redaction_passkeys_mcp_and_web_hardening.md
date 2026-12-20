# 08. PII Redaction, Passkeys, MCP OAuth & Web Hardening (.NET 8--10)

## Contents

- [1. PII Redaction & HTTP Client Logging](#1-pii-redaction--http-client-logging)
- [2. `.NET 10` WebAuthn Passkeys](#2-net-10-webauthn-passkeys)
- [3. MCP OAuth 2.0, Sessions & Lockout](#3-mcp-oauth-20-sessions--lockout)
- [4. CORS, Antiforgery, Security Headers & HTTPS-Only APIs](#4-cors-antiforgery-security-headers--https-only-apis)
- [5. Open Redirect & SSRF `ConnectCallback` Defense](#5-open-redirect--ssrf-connectcallback-defense)
- [6. HTTPS Compression (`BREACH`) & Backend TLS](#6-https-compression-breach--backend-tls)
- [7. Verification Checklist](#7-verification-checklist)

## 1. PII Redaction & HTTP Client Logging

Fail closed in logging by setting `ErasingRedactor` as the fallback redactor.
Reserve `HmacRedactor` **strictly** for correlating **high-entropy** opaque IDs
(UUIDs, random correlation handles) using a `>= 32`-byte Vault-managed key;
never apply `HmacRedactor` to passwords, tokens, SSNs, phone numbers, or DOBs.

```csharp
builder.Logging.EnableRedaction();
builder.Services.AddRedaction(r =>
{
    r.SetFallbackRedactor<ErasingRedactor>();
    var hmacKey = builder.Configuration["Redaction:HmacKeyBase64"];
    if (!string.IsNullOrWhiteSpace(hmacKey))
    {
        r.SetHmacRedactor(o =>
        {
            o.Key = hmacKey;
            o.KeyId = 1;
        }, AppDataClassifications.OpaqueCorrelationId);
    }
});

builder.Services.AddHttpClient("Partner")
    .AddExtendedHttpClientLogging(options =>
    {
        options.LogBody = false;
        options.RouteParameterRedactionMode = HttpRouteParameterRedactionMode.Strict;
        options.RequestHeadersDataClasses.Clear();
    });
```

Never classify `Authorization`, `Cookie`, `X-Api-Key`, `X-ARR-ClientCert`, or
`DPoP` headers as unredacted (`None`). Gate `IdentityModelEventSource.ShowPII`,
`EnableSensitiveDataLogging`, `UseDeveloperExceptionPage`, and raw
`ProblemDetails.Detail` strictly to `IsDevelopment()`. Verify Dockerfiles never
hardcode `ASPNETCORE_ENVIRONMENT=Development`.

## 2. `.NET 10` WebAuthn Passkeys

`.NET 10` Identity Passkeys (`IdentitySchemaVersions.Version3`) store only
public keys. Pin `ServerDomain` to your exact RP ID, validate `Origin` strictly
via `ValidateOrigin`, keep `ChallengeSize = 64`, monitor `IsBackedUp`, and
provide account-recovery codes. Note that attestation statements are **not**
validated by default.

```csharp
#if NET10_0_OR_GREATER
builder.Services.Configure<IdentityPasskeyOptions>(options =>
{
    options.ServerDomain = "example.com";
    options.ChallengeSize = 64;
    options.ValidateOrigin = ctx =>
        ValueTask.FromResult(string.Equals(
            ctx.Origin,
            "https://app.example.com",
            StringComparison.OrdinalIgnoreCase));
});
#endif
```

## 3. MCP OAuth 2.0, Sessions & Lockout

For OAuth 2.0-protected Model Context Protocol (MCP) servers and clients:
- Require **RFC 8707 resource indicators** so tokens are audience-bound to the
  exact MCP server URI.
- Issue narrow, least-privilege tool scopes and short token lifetimes.
- Persist server-side sessions in a durable distributed store so users can list
  and revoke active sessions across replicas.
- Rate-limit login/OTP/token endpoints per user/IP/tenant (partitioned
  `AddRateLimiter`) and enforce account lockout on repeated failures.

```csharp
internal sealed record McpOAuthOptions
{
    public required Uri Authority { get; init; }
    public required Uri ResourceUri { get; init; }
    public required string ClientId { get; init; }
    public required string[] Scopes { get; init; }
}
```

## 4. CORS, Antiforgery, Security Headers & HTTPS-Only APIs

CORS is never an authentication control. Provide exact origins (scheme + host +
port, no trailing slash); never combine `AllowAnyOrigin` or
`SetIsOriginAllowed(_ => true)` with `AllowCredentials`. Protect cookie
mutations with `UseAntiforgery()`. For pure APIs, bind HTTPS-only rather than
serving HTTP `307` redirects that break CORS preflight and expose first-request
credentials.

```csharp
builder.Services.AddCors(o => o.AddPolicy("Spa", p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .WithHeaders("Content-Type", "Authorization", "X-CSRF-TOKEN")
    .AllowCredentials()));

app.Use(static (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
    return next(ctx);
});
```

## 5. Open Redirect & SSRF `ConnectCallback` Defense

Guard login/logout redirects with `Url.IsLocalUrl(returnUrl)` (or `.NET 10`
`RedirectHttpResult.IsLocalUrl`) to block `//evil.com` and `https://evil.com`.

For outbound webhooks, avatar fetchers, or URL previews accepting user-supplied
URLs, pre-checking DNS before `GetAsync` fails against **DNS rebinding** and
`302` redirects. Instead, disable redirects (`AllowAutoRedirect = false`) and
validate resolved IPs **inside `SocketsHttpHandler.ConnectCallback`**, blocking
loopback, RFC 1918, link-local (`169.254.169.254`), CGNAT (`100.64.0.0/10`),
IPv4-mapped IPv6 (`::ffff:169.254.169.254`), and IPv6 ULA (`fc00::/7`).

```csharp
builder.Services.AddHttpClient("WebhookEgress")
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectCallback = async (ctx, ct) =>
        {
            var ips = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            var safe = ips.FirstOrDefault(ip => !IsBlockedIp(ip))
                ?? throw new InvalidOperationException("Destination IP blocked by egress policy.");

            var socket = new Socket(safe.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(safe, ctx.DnsEndPoint.Port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    });

static bool IsBlockedIp(IPAddress ip)
{
    if (ip.IsIPv4MappedToIPv6) { ip = ip.MapToIPv4(); }
    if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
    {
        return true;
    }

    if (ip.AddressFamily == AddressFamily.InterNetwork)
    {
        var b = ip.GetAddressBytes();
        return b[0] == 0
            || b[0] == 10
            || (b[0] == 100 && b[1] is >= 64 and <= 127)
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254);
    }

    var b6 = ip.GetAddressBytes();
    return (b6[0] & 0xFE) == 0xFC || (b6[0] == 0xFE && (b6[1] & 0xC0) == 0x80);
}
```

## 6. HTTPS Compression (`BREACH`) & Backend TLS

Keep `ResponseCompressionOptions.EnableForHttps = false` on dynamic endpoints
that reflect attacker-controlled input alongside CSRF tokens or secrets
(`BREACH`/`CRIME` compression-length oracle). Enable only for non-secret bulk
JSON/text responses after review.

Enforce verified TLS on every backend connection:
- SQL Server: `Encrypt=True;TrustServerCertificate=False`
- PostgreSQL: `SSL Mode=VerifyFull`
- Redis: `ssl=true` (install private CAs in the OS/container trust store)

## 7. Verification Checklist

- `[ ]` `ErasingRedactor` fallback registered; `HmacRedactor` restricted strictly to high-entropy IDs.
- `[ ]` `AddExtendedHttpClientLogging` keeps `LogBody = false` and clears unredacted auth headers.
- `[ ]` `ShowPII`, `EnableSensitiveDataLogging`, and `ProblemDetails.Detail` disabled outside Development.
- `[ ]` `.NET 10` Passkeys pin `ServerDomain` and `ValidateOrigin` with recovery codes; MCP uses RFC 8707 resource indicators.
- `[ ]` Exact CORS allowlist, `UseAntiforgery` on cookie writes, `nosniff`/`CSP`/`Referrer-Policy`/`HSTS`, and HTTPS-only pure APIs.
- `[ ]` `Url.IsLocalUrl` guards redirects; `ConnectCallback` blocks internal/mapped-IPv6 IPs with `AllowAutoRedirect = false`.
- `[ ]` `EnableForHttps = false` on secret/CSRF-bearing responses; all DB/Redis/broker hops enforce verified TLS.
