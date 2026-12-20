# 04. OpenIddict OAuth 2.0 & OpenID Connect (.NET 8--10)

> **License**: `OpenIddict` (`5.x--6.x` for `.NET 8--10`) is **Apache-2.0**
> licensed and free for commercial production use.

## Contents

- [1. Flow & Topology Selection](#1-flow--topology-selection)
- [2. Client Credentials Flow & Worker Client](#2-client-credentials-flow--worker-client)
- [3. Authorization Code + PKCE & Consent](#3-authorization-code--pkce--consent)
- [4. Resource API: Introspection vs. Local JWT](#4-resource-api-introspection-vs-local-jwt)
- [5. YARP BFF with Server-Managed Tokens](#5-yarp-bff-with-server-managed-tokens)
- [6. RFC 8693 Token Exchange & `act` Claim](#6-rfc-8693-token-exchange--act-claim)
- [7. Device Flow (RFC 8628) & Native Clients (RFC 8252)](#7-device-flow-rfc-8628--native-clients-rfc-8252)
- [8. Windows IWA / Negotiate & Razor / Minimal Hosts](#8-windows-iwa--negotiate--razor--minimal-hosts)
- [9. Production X.509 Certificates, Rotation & Hardening](#9-production-x509-certificates-rotation--hardening)

## 1. Flow & Topology Selection

| Scenario | Grant / Component | Key Security Requirement |
| --- | --- | --- |
| Daemon / worker M2M | Client Credentials (`AllowClientCredentialsFlow`) | Scope permissions enabled; asymmetric assertions or vaulted secret |
| Interactive web app | Auth Code + PKCE (`RequireProofKeyForCodeExchange`) | Consent POST antiforgery; `GetDestinations` allowlist |
| Resource API (instant revocation) | `UseIntrospection` (opaque reference tokens) | Pin `AddAudiences`; rate-limit `/connect/introspect` |
| Resource API (high RPS) | Local JWT/JWE validation | Pin `AddAudiences`; 5--15 min access token lifetime |
| Browser SPA BFF | YARP + `OpenIddict.Client` cookie session | Strip `Cookie` header downstream; enforce `X-CSRF` |
| Multi-hop delegation | RFC 8693 `AllowTokenExchangeFlow` | Intersect scopes with subject token; attach `act` claim |
| CLI / headless device | RFC 8628 `AllowDeviceAuthorizationFlow` | `POST` + antiforgery on `/connect/verify`; rate limit |
| Enterprise AD / Kerberos | Negotiate / IWA bridged to OpenIddict | Use immutable `ClaimTypes.PrimarySid`; scope `UseDefaultCredentials` |
| Native desktop / console | `OpenIddict.Client.SystemIntegration` | `ClientTypes.Public`, system browser, **zero** `ClientSecret` |

## 2. Client Credentials Flow & Worker Client

Configure EF Core with PostgreSQL/SQL Server (`options.UseOpenIddict()`), keep
scope permission enforcement enabled (never call `IgnoreScopePermissions()` in
production), and propagate `CancellationToken` through passthrough handlers.

```csharp
internal sealed class TokenExchangeEndpoints
{
    public static async Task<IResult> HandleClientCredentialsAsync(
        HttpContext httpContext,
        IOpenIddictApplicationManager apps,
        CancellationToken ct)
    {
        var request = httpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("OpenIddict server request missing.");

        if (!request.IsClientCredentialsGrantType() || string.IsNullOrEmpty(request.ClientId))
        {
            return TypedResults.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var application = await apps.FindByClientIdAsync(request.ClientId, ct);
        if (application is null)
        {
            return TypedResults.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var identity = new ClaimsIdentity(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            Claims.Name,
            Claims.Role);
        identity.SetClaim(Claims.Subject, await apps.GetClientIdAsync(application, ct));
        identity.SetClaim(Claims.Name, await apps.GetDisplayNameAsync(application, ct));
        identity.SetScopes(request.GetScopes());
        identity.SetResources("resource_api");
        identity.SetDestinations(_ => [Destinations.AccessToken]);

        return TypedResults.SignIn(
            new ClaimsPrincipal(identity),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
```

## 3. Authorization Code + PKCE & Consent

Keep `RequireProofKeyForCodeExchange()` enabled globally (including for
confidential web clients). Route claims explicitly with `GetDestinations` so
internal Identity metadata such as `AspNet.Identity.SecurityStamp` never leaks
into access or ID tokens.

```csharp
public static IEnumerable<string> GetDestinations(Claim claim, ClaimsPrincipal principal)
{
    switch (claim.Type)
    {
        case Claims.Name or Claims.PreferredUsername:
            yield return Destinations.AccessToken;
            if (principal.HasScope(Scopes.Profile))
            {
                yield return Destinations.IdentityToken;
            }
            yield break;

        case Claims.Email:
            yield return Destinations.AccessToken;
            if (principal.HasScope(Scopes.Email))
            {
                yield return Destinations.IdentityToken;
            }
            yield break;

        case "AspNet.Identity.SecurityStamp":
            yield break; // Never serialize security stamps into tokens

        default:
            yield return Destinations.AccessToken;
            yield break;
    }
}
```

Protect consent accept/deny `POST` actions with antiforgery tokens and match
`post_logout_redirect_uri` strictly against pre-registered URIs.

## 4. Resource API: Introspection vs. Local JWT

Always pin exact audiences via `options.AddAudiences("orders_api")` so tokens
minted for one API cannot be replayed against another.

- **Introspection**: call `options.UseIntrospection().SetClientId(...).SetClientSecret(...)`
  (loaded from secret store). Rate-limit `/connect/introspect` and restrict it
  to authenticated resource server clients.
- **Local JWT/JWE**: call `options.AddEncryptionCertificate(...)` when JWE
  access token encryption remains enabled, and set short token lifetimes
  (`SetAccessTokenLifetime(TimeSpan.FromMinutes(10))`).

## 5. YARP BFF with Server-Managed Tokens

Retrieve `OpenIddictClientAspNetCoreConstants.Tokens.BackchannelAccessToken` in
a YARP request transform, attach `Authorization: Bearer <token>`, **strip the
incoming `Cookie` header** so session cookies never leak downstream, and
require a custom `X-CSRF` header (`__Host-X-CSRF` cookie, `HttpOnly`, `Secure`,
`SameSiteMode.Strict`) on state-changing proxied requests.

## 6. RFC 8693 Token Exchange & `act` Claim

Enable `options.AllowTokenExchangeFlow()`, validate the caller has
`Permissions.GrantTypes.TokenExchange`, preserve the original end-user `sub`,
**intersect** requested scopes with `subjectPrincipal.GetScopes()`, narrow the
audience with `identity.SetResources("downstream_api")`, and attach an `act`
JSON claim (`{ "sub": request.ClientId }`) for multi-hop auditability.

## 7. Device Flow (RFC 8628) & Native Clients (RFC 8252)

- **Device Flow**: configure `SetDeviceCodeLifetime` and `SetUserCodeLifetime`
  (for example, 10 minutes). Render client display name and requested scopes
  clearly on `/connect/verify`, require `POST` + `[ValidateAntiForgeryToken]`
  (never auto-approve on `GET`), and rate-limit both `/connect/device` and
  `/connect/verify`.
- **Native Desktop / Console**: register as `ClientTypes.Public` with
  `Requirements.Features.ProofKeyForCodeExchange` and **zero** `ClientSecret`.
  Use `OpenIddict.Client.SystemIntegration().UseSystemBrowser()` (never an
  embedded WebView) and persist refresh tokens in OS secure storage (DPAPI /
  Keychain / Credential Manager).

## 8. Windows IWA / Negotiate & Razor / Minimal Hosts

- **Windows Negotiate/IWA**: authenticate incoming requests with
  `NegotiateDefaults.AuthenticationScheme`, use immutable
  `ClaimTypes.PrimarySid` as `Claims.Subject`, enforce HTTPS with Kerberos SPNs
  to avoid NTLM fallback, and scope `UseDefaultCredentials = true` strictly to
  the internal authorization server `HttpClient`.
- **Razor Pages**: keep Razor Pages antiforgery enabled on `EndSession` POST
  handlers; let OpenIddict validate `post_logout_redirect_uri` instead of
  calling raw `Redirect(redirect)`.
- **Minimal / Event-Driven Hosts**: `EnableDegradedMode()` with
  `AddEventHandler<OpenIddictServerEvents.HandleTokenRequestContext>` supports
  lean hosts without MVC controllers while still preserving explicit claim and
  audience rules.

## 9. Production X.509 Certificates, Rotation & Hardening

Replace `AddDevelopmentEncryptionCertificate()` and
`AddDevelopmentSigningCertificate()` outside Development with OS/Key Vault
X.509 certificates loaded cleanly. Rotate in two steps: register
`current` then `next` so JWKS advertises both keys; once API caches expire,
promote `next` first and retire `current` only after max token TTL elapses.

```diff
- options.DisableAccessTokenEncryption();
- options.DisableTransportSecurityRequirement();
- options.UseSqlite($"Filename={Path.Combine(Path.GetTempPath(), "openiddict.sqlite3")}");
- options.IgnoreScopePermissions();
+ // Keep JWE access token encryption enabled unless third-party plain JWT consumers require otherwise
+ // Keep HTTPS transport security enabled (terminate TLS at trusted proxy with UseForwardedHeaders)
+ options.UseNpgsql(builder.Configuration.GetConnectionString("AuthDb")); // + Quartz pruning
+ // Enforce registered scope & grant-type permissions on every client descriptor
```
