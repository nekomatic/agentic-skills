# 01. AuthN, JWT Bearer, OIDC, PKCE & Multi-IdP (.NET 8--10)

## Contents

- [1. Token & Auth Model Selection](#1-token--auth-model-selection)
- [2. Strict JWT Bearer Validation](#2-strict-jwt-bearer-validation)
- [3. `private_key_jwt` & `azpacr == "2"`](#3-private_key_jwt--azpacr--2)
- [4. Public Native & CLI Clients (PKCE / Device Flow)](#4-public-native--cli-clients-pkce--device-flow)
- [5. Introspection vs. Local JWT Validation](#5-introspection-vs-local-jwt-validation)
- [6. Multi-IdP `PolicyScheme` Dispatch](#6-multi-idp-policyscheme-dispatch)
- [7. OAuth 2.0 Token Exchange (RFC 8693)](#7-oauth-20-token-exchange-rfc-8693)
- [8. Verification Checklist](#8-verification-checklist)

## 1. Token & Auth Model Selection

| Scenario | Recommended Pattern | Avoid |
| --- | --- | --- |
| Resource API validating JWTs | `JsonWebTokenHandler`, `MapInboundClaims = false`, `ValidTypes = ["at+jwt"]` | `JwtSecurityTokenHandler`, `ValidateAudience = false` |
| Service-to-service client auth | Asymmetric `private_key_jwt` / X.509 assertion + `azpacr == "2"` | Static shared `ClientSecret` strings |
| Native / desktop / CLI client | System browser + PKCE (RFC 8252) or Device Flow (RFC 8628) | Embedded WebViews or embedded `ClientSecret` |
| Immediate revocation required | Stateful introspection (`private_key_jwt`) with bounded cache/resilience | Long-lived unrevocable JWTs |
| High-RPS internal API | Stateless local JWT/JWE (5--15 min TTL, asymmetric keys) | Uncached per-request IdP introspection |
| Multiple trusted IdPs | Isolated `PolicyScheme` + reject-unknown fallback | Shared `ValidAudiences` or default-to-trusted IdP |

## 2. Strict JWT Bearer Validation

Enforce RFC 9068 `at+jwt` token typing to block ID-token-as-access-token
confusion, require HTTPS discovery metadata, validate issuer, audience, signing
key, and lifetime, disable legacy XML claim remapping, and keep `ClockSkew`
tight.

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidTypes = ["at+jwt"]
        };
    });
```

Never create `new JwtSecurityTokenHandler()` per request or pass bearer tokens
over `http://` internal hops. For `.NET 10` API endpoints sharing a host with
cookie pages, rely on `IApiEndpointMetadata` (or `OnRedirectToLogin` path
checks) so API callers receive `401` rather than `302` HTML login redirects.

## 3. `private_key_jwt` & `azpacr == "2"`

Keep private keys inside the caller's OS certificate store, HSM, or Key Vault.
On resource APIs receiving Entra ID v2 tokens (`appidacr` in v1), require
`azpacr == "2"` to cryptographically reject downgrade to public clients (`"0"`)
or shared secrets (`"1"`).

```csharp
var allowedClientIds = builder.Configuration
    .GetSection("Auth:AllowedServiceClientIds")
    .Get<string[]>() ?? [];

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("ServiceCertificateOnly", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim("azp", allowedClientIds);
        policy.RequireClaim("azpacr", "2");
        policy.RequireClaim("roles", "Orders.Sync");
    });
```

## 4. Public Native & CLI Clients (PKCE / Device Flow)

Never embed a `ClientSecret` in distributed desktop, mobile, or CLI binaries.
Use the system browser + PKCE (RFC 8252) or Device Authorization Flow (RFC
8628). On Device Flow clients:

1. Verify `VerificationUri` uses `https://`.
2. Cap polling timeout at `min(ExpiresIn, 5 min)`.
3. Propagate `CancellationToken` through the polling loop.
4. Persist refresh tokens exclusively in OS keychain/DPAPI storage.
5. Escape untrusted claim strings before rendering console tables/markup.

```csharp
if (result.VerificationUri is null ||
    !string.Equals(result.VerificationUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Authorization server returned a non-HTTPS verification URI.");
}

var maxWait = TimeSpan.FromMinutes(5);
var timeout = result.ExpiresIn < maxWait ? result.ExpiresIn : maxWait;
using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
timeoutCts.CancelAfter(timeout);
```

## 5. Introspection vs. Local JWT Validation

| Aspect | Introspection (Opaque Reference Token) | Local JWT / JWE Validation |
| --- | --- | --- |
| Revocation speed | Immediate via `/connect/introspect` | Valid until `exp` (5--15 min) unless denylisted |
| Latency / Availability | Network hop; IdP is runtime dependency | Zero network hop after JWKS cache |
| Client confidentiality | Claims stay server-side | Use JWE encryption or minimal claims |
| Auth to IdP | Authenticate resource API via `private_key_jwt` | Public JWKS endpoint over HTTPS |

Do not share **symmetric** JWE encryption keys across untrusted microservices;
prefer asymmetric RSA/EC encryption certificates with planned rotation overlap.

## 6. Multi-IdP `PolicyScheme` Dispatch

`ForwardDefaultSelector` inspects an **unvalidated** `iss` claim solely to pick
a scheme. Isolate `ValidIssuers` and `ValidAudiences` per scheme, reuse a
single `JsonWebTokenHandler` instance, compare `"Bearer "` with
`OrdinalIgnoreCase`, and route unknown or malformed tokens to a dedicated
fail-closed **reject** scheme.

```csharp
internal static class MultiIdpSelector
{
    private static readonly JsonWebTokenHandler Handler = new();

    public static string SelectScheme(
        HttpContext context,
        string entraIssuer,
        string partnerIssuer)
    {
        var auth = context.Request.Headers.Authorization.ToString();
        if (!auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return "RejectUnknownScheme";
        }

        var token = auth["Bearer ".Length..].Trim();
        if (!Handler.CanReadToken(token))
        {
            return "RejectUnknownScheme";
        }

        return Handler.ReadJsonWebToken(token).Issuer switch
        {
            var iss when string.Equals(iss, entraIssuer, StringComparison.Ordinal) => "EntraScheme",
            var iss when string.Equals(iss, partnerIssuer, StringComparison.Ordinal) => "PartnerScheme",
            _ => "RejectUnknownScheme"
        };
    }
}
```

## 7. OAuth 2.0 Token Exchange (RFC 8693)

Use `urn:ietf:params:oauth:grant-type:token-exchange` for multi-hop delegation
producing down-scoped tokens carrying an `act` actor provenance claim. Always
intersect requested scopes with the subject token's granted scopes and verify
`may_act` / client exchange permissions so callers cannot escalate privileges.

```csharp
var subjectScopes = subjectPrincipal.GetScopes();
var grantedScopes = request.GetScopes()
    .Intersect(subjectScopes, StringComparer.Ordinal)
    .ToImmutableArray();

if (grantedScopes.IsEmpty)
{
    return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
}
```

## 8. Verification Checklist

- `[ ]` `RequireHttpsMetadata = true`, `ValidateIssuer = true`, `ValidateAudience = true`, `MapInboundClaims = false`, `ValidTypes = ["at+jwt"]`.
- `[ ]` `private_key_jwt` / X.509 assertions replace static `ClientSecret` for confidential S2S clients.
- `[ ]` Native/CLI clients embed zero secrets, verify `https://` `VerificationUri`, and store tokens in OS secure storage.
- `[ ]` Multi-IdP schemes isolate issuer/audience settings and route unknown tokens to a reject scheme.
- `[ ]` RFC 8693 exchange enforces scope intersection, client authorization, and `act`/`may_act` checks.
