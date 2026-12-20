# 03. Duende DPoP, BFF v4 & IdentityServer v8 (.NET 8--10)

> **Commercial License Notice**: `Duende.IdentityServer` and `Duende.BFF`
> runtime NuGet packages require a **commercial license in production** (free
> only for development/testing and qualifying low-revenue organizations).
> `Duende.AccessTokenManagement` is Apache-2.0 (verify pinned NuGet metadata).
> For a fully Apache-2.0 open-source stack, see
> [04_openiddict_server_and_clients.md](04_openiddict_server_and_clients.md).

## Contents

- [1. DPoP Server Validation & Distributed Replay Cache](#1-dpop-server-validation--distributed-replay-cache)
- [2. DPoP Client Proof Generation & Token Management](#2-dpop-client-proof-generation--token-management)
- [3. BFF v4 with YARP Remote API Forwarding](#3-bff-v4-with-yarp-remote-api-forwarding)
- [4. Split-Host BFF & Multi-Frontend SSO](#4-split-host-bff--multi-frontend-sso)
- [5. Blazor Auto Rendering & WASM Behind BFF](#5-blazor-auto-rendering--wasm-behind-bff)
- [6. BFF Token Exchange & OpenAPI Combiner](#6-bff-token-exchange--openapi-combiner)
- [7. IdentityServer v8 mTLS `cnf` & Extension Grants](#7-identityserver-v8-mtls-cnf--extension-grants)
- [8. Production Hardening & Sample Pitfall Diffs](#8-production-hardening--sample-pitfall-diffs)

## 1. DPoP Server Validation & Distributed Replay Cache

RFC 9449 Demonstrating Proof-of-Possession (DPoP) binds each access token to
the caller's private key via `cnf.jkt`. Deploy DPoP only with:

1. A **shared distributed replay cache** (Redis/SQL `IDistributedCache`, never
   `AddDistributedMemoryCache` across multiple replicas).
2. NTP-synchronized host clocks across clients, IdP, and APIs.
3. Persistent KMS/Key Vault-backed signing keys.

```csharp
builder.Services.AddStackExchangeRedisCache(o =>
    o.Configuration = builder.Configuration.GetConnectionString("Redis"));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Oidc:Authority"];
        options.Audience = builder.Configuration["Oidc:Audience"];
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidTypes = ["at+jwt"]
        };
    });

builder.Services.ConfigureDPoPTokensForScheme(JwtBearerDefaults.AuthenticationScheme, opts =>
{
    opts.Mode = DPoPMode.DPoPOnly; // Reject downgrade to plain Bearer tokens
    opts.ProofTokenValidityDuration = TimeSpan.FromMinutes(1);
    opts.ValidationTimeClockSkew = TimeSpan.FromSeconds(15);
});
```

Core validation checks enforced by `DPoPJwtBearerEvents`:
- HTTP Authorization scheme is `DPoP <access-token>` (not `Bearer`).
- Proof header JWT has `typ == "dpop+jwt"` and an allowed asymmetric `alg`
  (never `none` or symmetric).
- `htm` (HTTP method) and `htu` (normalized URI without query/fragment) match
  the incoming request.
- `ath` equals `base64url(SHA-256(ASCII(access_token)))`.
- JWK thumbprint (`jkt`) computed from proof `jwk` matches token `cnf.jkt`.
- `jti` is absent from the shared distributed replay cache, then recorded until
  expiration.

## 2. DPoP Client Proof Generation & Token Management

Prefer `ES256` (P-256 ECDSA) over RSA-2048 for smaller headers and faster
signing. Load the private JWK from Key Vault / secret manager rather than
generating an ephemeral key per restart (ephemeral keys break active
DPoP-bound refresh tokens).

```csharp
var jwkJson = builder.Configuration["DPoP:PrivateJwk"]
    ?? throw new InvalidOperationException("DPoP:PrivateJwk must be loaded from a secret store.");
var tokenEndpoint = builder.Configuration["Oidc:TokenEndpoint"]
    ?? throw new InvalidOperationException("Oidc:TokenEndpoint is required.");
var clientId = builder.Configuration["Oidc:ClientId"]
    ?? throw new InvalidOperationException("Oidc:ClientId is required.");
var apiBase = builder.Configuration["Apis:Inventory"]
    ?? throw new InvalidOperationException("Apis:Inventory is required.");

builder.Services.AddClientCredentialsTokenManagement()
    .AddClient("inventory-dpop", client =>
    {
        client.TokenEndpoint = new Uri(tokenEndpoint);
        client.ClientId = ClientId.Parse(clientId);
        // Prefer private_key_jwt / client assertion over static ClientSecret in production
        client.Scope = Scope.Parse("inventory.read");
        client.DPoPJsonWebKey = DPoPProofKey.Parse(jwkJson);
    });

builder.Services.AddClientCredentialsHttpClient(
    "inventory-api",
    ClientCredentialsClientName.Parse("inventory-dpop"),
    client => client.BaseAddress = new Uri(apiBase));
```

When servers respond with `use_dpop_nonce` and a `DPoP-Nonce` header,
`Duende.AccessTokenManagement` caches the nonce per endpoint and retries once.
Keep retry budgets bounded to avoid loops under clock skew.

## 3. BFF v4 with YARP Remote API Forwarding

Keep OAuth access and refresh tokens strictly server-side behind an opaque
`__Host-bff` cookie (`HttpOnly`, `SecurePolicy.Always`, `SameSiteMode.Strict`)
and require `X-CSRF: 1` from SPA fetch wrappers on BFF and proxied API calls.

```csharp
builder.Services.AddBff(options =>
    {
        options.ManagementBasePath = "/bff";
        options.AntiForgeryHeaderName = "X-CSRF";
        options.AntiForgeryHeaderValue = "1";
    })
    .AddRemoteApis()
    .AddServerSideSessions(); // Back with Redis/SQL IDistributedCache in production

app.UseAuthentication();
app.UseBff();
app.UseAuthorization();

app.MapBffManagementEndpoints();

var todosApiUrl = builder.Configuration["Apis:Todos"]
    ?? throw new InvalidOperationException("Apis:Todos is required.");

app.MapRemoteBffApiEndpoint("/api/todos", todosApiUrl)
    .RequireAccessToken(Duende.Bff.TokenType.User);

app.MapGet("/local/whoami", (ClaimsPrincipal user) =>
        Results.Ok(new { sub = user.FindFirst("sub")?.Value }))
    .RequireAuthorization()
    .AsBffApiEndpoint();
```

Never map proxied APIs via bare `app.MapReverseProxy()` without CSRF checks and
token requirements, and never expose raw access/refresh tokens in `/bff/user`.

## 4. Split-Host BFF & Multi-Frontend SSO

When static frontend (`app.example.com`) and BFF (`api-bff.example.com`) live
on separate hosts, enforce exact HTTPS origin matches (scheme + host + port) in
`IReturnUrlValidator` and CORS `WithOrigins(...)`. Never use `StartsWith`
prefix checks (bypassed by `https://app.example.com.evil.com`).

```csharp
internal sealed class AllowedFrontendReturnUrlValidator(IConfiguration config) : IReturnUrlValidator
{
    private readonly FrozenSet<string> _allowedOrigins =
        (config.GetSection("Bff:AllowedFrontendOrigins").Get<string[]>() ?? [])
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public Task<bool> IsValidAsync(string returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return Task.FromResult(false);
        }

        if (returnUrl.StartsWith('/') && !returnUrl.StartsWith("//", StringComparison.Ordinal))
        {
            return Task.FromResult(true);
        }

        if (Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(_allowedOrigins.Contains(uri.GetLeftPart(UriPartial.Authority)));
        }

        return Task.FromResult(false);
    }
}
```

Never ship `AllowAnyRedirectUriValidator` outside isolated local demos; keep
the default strict validator with exact pre-registered redirect URIs.

## 5. Blazor Auto Rendering & WASM Behind BFF

Share an `IWeatherClient` interface across Server and WebAssembly projects:
- **Server host**: inject `AddUserAccessTokenHttpClient<IWeatherClient, ServerWeatherClient>`
  to call backend APIs directly with the backchannel token.
- **WASM client**: attach a `DelegatingHandler` adding `X-CSRF: 1` and call
  `/api/*` on the BFF host using the browser session cookie.
- **Forbidden**: never persist an access token into SSR
  `PersistentComponentState` for Interactive WebAssembly hydration.

## 6. BFF Token Exchange & OpenAPI Combiner

Implement `IAccessTokenRetriever` to exchange the server-side user token for a
down-scoped downstream token via `RequestTokenExchangeTokenAsync`. Never
accept arbitrary `subject_token` or `target_scope` inputs from the browser, and
key any exchange cache strictly by `(user sub, client, scope, subject-token
hash)` with TTL `<=` exchanged token lifetime.

When combining downstream OpenAPI JSON specs through a YARP BFF, rewrite the
document `servers` array to the BFF route prefix and restrict access to
combined `/openapi/*.json` endpoints in production if they expose internal
routes.

## 7. IdentityServer v8 mTLS `cnf` & Extension Grants

For RFC 8705 sender-constrained tokens, verify `cnf.x5t#S256` against
`SHA256.HashData(clientCert.RawData)` (base64url encoded) using
`CryptographicOperations.FixedTimeEquals`. Never compare thumbprints with `==`.

For custom RFC 8693 `IExtensionGrantValidator`, validate `subject_token` via
`ITokenValidator.ValidateAccessTokenAsync`, verify `sub` is present, intersect
requested scopes with the subject token's scopes, and attach an `act` claim
identifying the calling middle-tier actor.

## 8. Production Hardening & Sample Pitfall Diffs

```diff
- builder.Services.AddDistributedMemoryCache();
- builder.Services.AddTransient<IRedirectUriValidator, AllowAnyRedirectUriValidator>();
- opts.Mode = DPoPMode.DPoPAndBearer;
- options.RequireHttpsMetadata = false;
- options.TokenValidationParameters.ValidateAudience = false;
+ builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redisConn);
+ // Keep default StrictRedirectUriValidator with exact pre-registered URIs
+ opts.Mode = DPoPMode.DPoPOnly;
+ options.RequireHttpsMetadata = true;
+ options.TokenValidationParameters.ValidateAudience = true;
```

- `[ ]` Commercial licensing cleared (or migrated to Apache-2.0 OpenIddict).
- `[ ]` Shared Redis/SQL `IDistributedCache` configured for BFF sessions and DPoP replay cache.
- `[ ]` Persistent KMS/Key Vault signing keys and client DPoP JWKs loaded (zero ephemeral keys in prod).
- `[ ]` Never log `DPoP` proof headers, access tokens, client secrets, or raw `Authorization` headers.
- `[ ]` Never pass `SaveTokens = true` rolling refresh tokens into browser cookies without server-side session storage.
