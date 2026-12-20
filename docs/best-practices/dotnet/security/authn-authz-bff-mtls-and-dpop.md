# Authentication, Authorization, BFF, mTLS & DPoP (<= .NET 10)

- **Domain**: `security`
- **Target Scope**: OAuth 2.0, OIDC, BFF, mTLS (RFC 8705), DPoP (RFC 9449), Token Exchange (RFC 8693), and ASP.NET Core Authorization on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+`)
- **Side**: Server-side ASP.NET Core C# + C# Client Pair
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-001/01`, `INV-001/02`, `INV-001/03`, `INV-001/04`, `INV-004/03`

## 1. Context & When to Apply

Apply this guide whenever securing browser-facing SPAs/Blazor frontends (BFF pattern), machine-to-machine APIs (JWT Bearer, `private_key_jwt`, mTLS, DPoP), multi-IdP gateways, gRPC services, or fine-grained resource authorization in ASP.NET Core 8--10.

**Version & Licensing Notes**:
- All guidance targets `.NET 8`--`.NET 10`. Use `.NET 9/10` `X509CertificateLoader` instead of obsolete `new X509Certificate2(byte[])` constructors, `JsonWebTokenHandler` (`MapInboundClaims = false`) instead of legacy `JwtSecurityTokenHandler`, and `.NET 10` `IApiEndpointMetadata` (returning `401`/`403` instead of `302` login redirects on API endpoints).
- **Licensing Warning**: `DuendeSoftware/samples` is MIT, **but** Duende runtime packages (`Duende.IdentityServer`, `Duende.BFF`, `Duende.AccessTokenManagement`) require **commercial licensing** in production (`INV-001/03` Scope). `openiddict/openiddict-samples` is Apache-2.0 (`net11.0` default branch excluded conceptually; patterns apply to `.NET 8--10` via OpenIddict 5.x--6.x).

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | BFF Architecture (Server-Side Tokens, `__Host-` Cookie, Antiforgery, YARP) | Security (No Browser Token Theft) | `TodoApp` `TodoApi.cs`, `Dantooine`, `Duende` `YarpConfigurator.cs` (`INV-001/01` P06, `INV-001/03` P03/P10) |
| BP-02 | `[+]` | Strict JWT Bearer Validation (`at+jwt`, `iss`, `aud`, `exp`, HTTPS Metadata) | Security, Performance, AOT | `eShop` P05, `Duende` `DPoP/Api`, `Ticketer` (`INV-001/01` P05, `INV-001/02` P06, `INV-001/03` P08) |
| BP-03 | `[+]` | `private_key_jwt` / X.509 Client Assertions + `azpacr == "2"` Enforcement | Security (No Static Secrets) | `damienbod/aspnetcore-standup-securing-apis` `msal-client_assertions.md`, `Zirku.Api1` (`INV-001/03` P02, `INV-001/04` P06) |
| BP-04 | `[+]` | Chained mTLS via `X509CertificateLoader` & Full Revocation/EKU Checks | Security, Correctness | `AspNetCoreCertificates`, `Aridka`, `Certifier` (`INV-001/02` P07, `INV-001/03` P01, `INV-001/04` P03/P04) |
| BP-05 | `[+]` | Declarative `IAuthorizationRequirementData` & Ownership/Lockout Checks | Security (IDOR Defense), Maintainability | `AspNetCore.Docs.Samples` `MinimumAgeAttribute`, `DocumentAuthorizationCrudHandler`, `TodoApp` (`INV-001/01` P07, `INV-001/04` P07/P08) |
| BP-06 | `[+]` | Public Native/CLI Clients with Device Flow or System Browser + PKCE | Security (RFC 8252 / RFC 8628) | `openiddict` `Matty.Client` (`INV-001/03` P05) |
| CP-01 | `[ ]` | DPoP Sender-Constrained Tokens (RFC 9449) + Distributed Replay Cache | Security vs. Latency/Licensing/Ops | `Duende` `DPoP/Api`, `DPoP/ClientCredentials` (`INV-001/03` P08/P09) |
| CP-02 | `[ ]` | Stateful Introspection vs. Stateless Local JWT/JWE Validation | Revocation vs. Latency/Key Dist | `openiddict` `Zirku.Api1` vs. `Zirku.Api2` (`INV-001/03` P02) |
| CP-03 | `[ ]` | Multi-IdP `PolicyScheme` Dispatch & Mixed Cookie/JWT Single Host | Security vs. Isolation Complexity | `damienbod` `apis-multiple-idps_02.md`, `ui-mixed-api.md` (`INV-001/04` P01/P02) |
| CP-04 | `[ ]` | OAuth 2.0 Token Exchange (RFC 8693) with `act` Claim Delegation | Security (Least Privilege) vs. Complexity | `openiddict` `Geonosis` (`INV-001/03` P04) |
| AP-01 | `[-]` | Hardcoded Secrets, `ClientSecret` in Public Clients & Dev JWT Keys | Security (Credential Compromise) | `eShop` `"secret"`, `Sorgan` GitHub secret, `Ticketer` `/generateJwtToken` (`INV-001/01` P05, `INV-001/02` P06, `INV-001/03` P07) |
| AP-02 | `[-]` | Disabled Metadata HTTPS, `ValidateAudience/Issuer = false` & Plaintext `http://` | Security (MITM / Token Confusion) | `eShop` `AuthenticationExtensions.cs`, `Ticketer`, `TodoApp` `http://todoapi` (`INV-001/01` P05/P06, `INV-001/02` P06) |
| AP-03 | `[-]` | `DisableAccessTokenEncryption()`, Unfiltered Scope Exchange & AD SID Bloat | Security (PII Leak / Privilege Esc.) | `Geonosis` `Program.cs` L81/L419, `Weytta` L90 (`INV-001/03` P04/P06) |
| AP-04 | `[-]` | `PFX "1234"`, `RevocationMode.NoCheck`, `AllowAnyClientCertificate` & `ShowPII=true` | Security (MITM / PII Logs) | `AspNetCoreCertificates` `StartupExtensions.cs` (`INV-001/04` P03/P04/P05) |
| AP-05 | `[-]` | Multi-IdP Unknown-Token Fallback & Shared `ValidAudiences` Across Schemes | Security (Cross-IdP Spoof / Bypass) | `damienbod` `apis-multiple-idps_02.md` (`INV-001/04` P01) |
| AP-06 | `[-]` | Cookie Token Bloat, Unserialized Refresh Races & Missing BFF->API Auth / Lockout | Correctness, Security (CSRF/Revocation) | `Dantooine` cookie race, `TodoApp` `UsersApi.cs` L16 / `CheckCurrentUserAuthHandler.cs` L28 (`INV-001/01` P07, `INV-001/03` P03) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: BFF Architecture (Server-Side Tokens, `__Host-` Cookie, Antiforgery, YARP)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Storing tokens server-side (distributed session store keyed by opaque cookie ID) with per-user single-flight refresh locking eliminates concurrent rolling-refresh cookie races observed in `Dantooine` (`INV-001/03` P03).
  2. *Security*: Keeps access and refresh tokens completely out of browser JS/WASM memory and `localStorage` (mitigating XSS token exfiltration). Enforces `__Host-` cookies (`Secure`, `HttpOnly`, `SameSite=Strict`), CSRF antiforgery checks on mutating routes, HTTPS/mTLS to downstream APIs, and `401` instead of `302` login redirects via `.NET 10` `IApiEndpointMetadata`.
  3. *Performance & Memory*: Small opaque session cookie shrinks every HTTP request header compared to bloated encrypted JWT cookies.
  4. *Maintainability & AOT*: `Yarp.ReverseProxy` (`IsAotCompatible=true`) provides crisp `MapForwarder` / `AddTransforms` wiring.
  5. *Ops, Licensing & Cost*: Pure YARP + ASP.NET Core is MIT-licensed. Commercial `Duende.BFF` adds turnkey features (`MapRemoteBffApiEndpoint`, server-side sessions) only if commercial licensing fits budget.
- **Why Not Alternatives**: Storing OAuth tokens in browser `localStorage` or `sessionStorage` exposes them to any XSS script. Putting raw tokens in ASP.NET Core auth cookies bloats headers past proxy limits and races on concurrent refreshes.

```csharp
var group = app.MapGroup("/api/orders").RequireAuthorization();
group.MapForwarder("{*path}", "https://orders.internal", new ForwarderRequestConfig
{
    ActivityTimeout = TimeSpan.FromSeconds(60)
}, b =>
{
    b.AddRequestTransform(async ctx =>
    {
        var token = await ctx.HttpContext.RequestServices
            .GetRequiredService<IServerSideTokenStore>()
            .GetValidAccessTokenAsync(ctx.HttpContext.User, ctx.CancellationToken);

        if (string.IsNullOrEmpty(token))
        {
            ctx.HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        ctx.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    });
});
```

### BP-02: Strict JWT Bearer Validation (`at+jwt`, `iss`, `aud`, `exp`, HTTPS Metadata)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Uses modern `JsonWebTokenHandler` with `MapInboundClaims = false` so standard OIDC claim names (`sub`, `scope`, `azp`) are preserved without legacy XML claim-URI remapping.
  2. *Security*: Enforces `RequireHttpsMetadata = true`, `ValidTypes = ["at+jwt"]` (RFC 9068, preventing ID-token-as-access-token confusion), explicit `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateLifetime = true`, and tight `ClockSkew`.
  3. *Performance & Memory*: `JsonWebTokenHandler` allocates substantially less than legacy `JwtSecurityTokenHandler` on every authenticated call.
  4. *Maintainability & AOT*: JWT Bearer authentication is the primary Native AOT-supported ASP.NET Core auth scheme (`native-aot.md` L52, `INV-003/03`).
  5. *Ops, Licensing & Cost*: Built-in MIT ASP.NET Core middleware with automatic OIDC discovery key rotation.
- **Why Not Alternatives**: Disabling `ValidateAudience` or `ValidateIssuer` allows any token minted for another API on the same IdP (or another tenant) to invoke protected routes.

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

### BP-03: `private_key_jwt` / X.509 Client Assertions + `azpacr == "2"` Enforcement

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Asymmetric client assertions eliminate shared-secret distribution across services and survive staged dual-key rotations cleanly.
  2. *Security*: Private keys never travel over the wire. Resource APIs enforcing `azpacr == "2"` (Entra ID v2; `appidacr` in v1) cryptographically reject tokens obtained via public clients (`"0"`) or shared client secrets (`"1"`), preventing downgrade attacks (`INV-001/04` P06).
  3. *Performance & Memory*: Client assertions are cached/minted only on token acquisition, not per API call.
  4. *Maintainability & AOT*: Supported across MSAL.NET, OpenIddict (`Zirku.Api1`), and standard OAuth 2.0 servers.
  5. *Ops, Licensing & Cost*: Eliminates password-secret leak incidents and emergency rotation outages.
- **Why Not Alternatives**: Static `ClientSecret` strings leak into Git repos, CI logs, and crash dumps, and cannot prove possession of a hardware/store-bound private key.

```csharp
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("ServiceCertificateOnly", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim("azp", allowedClientIds);
        policy.RequireClaim("azpacr", "2"); // Reject public ("0") and secret ("1") auth.
        policy.RequireClaim("roles", "Orders.Sync");
    });
```

### BP-04: Chained mTLS via `X509CertificateLoader` & Full Revocation/EKU Checks

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Uses `.NET 9/10` `X509CertificateLoader.LoadPkcs12FromFile` / `LoadCertificate` instead of obsolete `X509Certificate2(byte[])` constructors. Distinguishes `CertificateTypes.Chained` PKI certs from self-signed test certs.
  2. *Security*: Keeps `X509RevocationMode.Online`, `ValidateCertificateUse = true`, and `ValidateValidityPeriod = true` active. When TLS terminates at a trusted reverse proxy, `AddCertificateForwarding` validates header Base64 safely inside `try/catch` and trusts the header only from stripped/verified proxy hops.
  3. *Performance & Memory*: TLS handshake authentication runs once per pooled HTTP/2/mTLS connection.
  4. *Maintainability & AOT*: Loads client/server certs from OS certificate stores, HSM, or Key Vault with automated rotation -- zero hardcoded file passwords.
  5. *Ops, Licensing & Cost*: Built-in ASP.NET Core Certificate Authentication (MIT); pair with `OnCertificateValidated` thumbprint/SAN/issuer allowlists from configuration.
- **Why Not Alternatives**: Setting `RevocationMode = NoCheck`, `ValidateValidityPeriod = false`, or `AllowAnyClientCertificate()` allows revoked, expired, or forged certificates to authenticate (`INV-001/04` P03/P04).

```csharp
builder.Services.AddAuthentication(CertificateAuthenticationDefaults.AuthenticationScheme)
    .AddCertificate(options =>
    {
        options.AllowedCertificateTypes = CertificateTypes.Chained;
        options.RevocationMode = X509RevocationMode.Online;
        options.ValidateCertificateUse = true;
        options.ValidateValidityPeriod = true;
        options.Events = new CertificateAuthenticationEvents
        {
            OnCertificateValidated = ctx =>
            {
                var allowed = ctx.HttpContext.RequestServices
                    .GetRequiredService<IOptions<MtlsOptions>>().Value.AllowedThumbprints;
                if (!allowed.Contains(ctx.ClientCertificate.Thumbprint, StringComparer.OrdinalIgnoreCase))
                {
                    ctx.Fail("Certificate thumbprint is not authorized.");
                    return Task.CompletedTask;
                }
                ctx.Success();
                return Task.CompletedTask;
            }
        };
    });
```

### BP-05: Declarative `IAuthorizationRequirementData` & Ownership/Lockout Checks

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Replaces brittle string-encoded custom `IAuthorizationPolicyProvider` names with strongly typed attributes working uniformly across Minimal APIs, MVC, Razor Pages, and Blazor.
  2. *Security*: Fails closed by default (only calls `context.Succeed(req)` on valid immutable `sub`/`oid` claims). Combines declarative checks with resource-based `AuthorizationHandler<OperationAuthorizationRequirement, TResource>` (`INV-001/04` P08) and DB-backed active/lockout checks for high-security accounts (`INV-001/01` P07).
  3. *Performance & Memory*: Zero magic-string parsing per request; cache remote policy lookups with short TTLs.
  4. *Maintainability & AOT*: C# primary-constructor handlers with `TimeProvider` and `DateOnly.TryParse` are clean and deterministically unit-testable.
  5. *Ops, Licensing & Cost*: Built-in MIT ASP.NET Core authorization subsystem.
- **Why Not Alternatives**: Comparing `Identity.Name` (mutable display name) or checking only `role` claims enables IDOR when users guess another user's resource ID. External policy API calls without caching or `Uri.EscapeDataString` add latency and path-traversal risk (`CanGetWeatherAuthorizationHandler.cs`, `INV-001/04` P08).

```csharp
public sealed class DocumentOwnerHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, DocumentRecord>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        DocumentRecord resource)
    {
        var subject = context.User.FindFirst("sub")?.Value;
        if (subject is not null &&
            string.Equals(subject, resource.OwnerSubjectId, StringComparison.Ordinal))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}
```

### BP-06: Public Native/CLI Clients with Device Flow or System Browser + PKCE

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Follows RFC 8252 (system browser + loopback redirect with PKCE) or RFC 8628 (Device Authorization Grant polling with `min(ExpiresIn, 5 min)` timeout and `stoppingToken`).
  2. *Security*: Zero embedded client secrets in distributed binaries; escapes untrusted claim output in console tables (preventing Spectre markup injection, `Matty.Client`, `INV-001/03` P05); validates `VerificationUri` uses `https://`; persists refresh tokens only in OS keychain/DPAPI.
  3. *Performance & Memory*: Background polling honors server `Interval` without busy-wait CPU spin.
  4. *Maintainability & AOT*: Separates auth flow cleanly in `BackgroundService` with explicit `Errors.AccessDenied` handling.
  5. *Ops, Licensing & Cost*: Works with any standards-compliant OIDC provider (Entra, Keycloak, OpenIddict, Auth0).
- **Why Not Alternatives**: Embedded WebViews allow malicious apps to capture credentials; embedding confidential `ClientSecret` values in native binaries leaks secrets trivially (`Sorgan.Console.Client`, `INV-001/03` P07).

```csharp
// Validate verification URI before printing clickable CLI links.
if (result.VerificationUri is null ||
    !string.Equals(result.VerificationUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Authorization server returned a non-HTTPS verification URI.");
}
var timeout = result.ExpiresIn < TimeSpan.FromMinutes(5) ? result.ExpiresIn : TimeSpan.FromMinutes(5);
```

### CP-01: DPoP Sender-Constrained Tokens (RFC 9449) + Distributed Replay Cache

- **Apply Only When**: Protecting high-value APIs, financial/healthcare workloads, or zero-trust BFF-to-API hops where stolen bearer tokens must be unusable without the client's asymmetric proof key, AND you can run a shared distributed replay cache (Redis-backed `HybridCache`), NTP clock sync, and persistent KMS-backed DPoP keys.
- **Do NOT Apply When**: Building simple internal services with strict latency budgets, single-node `AddDistributedMemoryCache()` deployments scaled across multiple pods (replay protection breaks across nodes!), or when commercial licensing (`Duende`) is disallowed and you lack engineering bandwidth for an audited RFC 9449 implementation.
- **Why Conditional**: DPoP defeats stolen-token replay and adds `ath`/`htm`/`htu`/`jti` binding, yet adds cryptographic signing/verification CPU per call, an extra round-trip in `Nonce` mode, multi-node replay-cache cost, and commercial runtime licensing when using `Duende` (`INV-001/03` P08/P09). Always keep `ValidateAudience = true` and remove debug controllers echoing raw `proofToken` (`IdentityController.cs`).

```csharp
// Always pair DPoP with distributed replay cache, strict audience, and persistent KMS key.
builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redisConn);
builder.Services.AddAuthentication("token")
    .AddJwtBearer("token", o =>
    {
        o.Authority = authority;
        o.Audience = "orders-api";
        o.MapInboundClaims = false;
        o.TokenValidationParameters.ValidTypes = ["at+jwt"];
    });
```

### CP-02: Stateful Introspection vs. Stateless Local JWT/JWE Validation

- **Apply Only When**: Using **introspection** (`Zirku.Api1` with `private_key_jwt`) when immediate token revocation, opaque reference tokens, or sensitive claims that must not leave the IdP are required; using **stateless local validation** (`Zirku.Api2`) for ultra-low-latency high-RPS internal APIs accepting short-lived (5--15 min) tokens.
- **Do NOT Apply When**: Using introspection without caching/resilience on ultra-hot paths (turns the IdP into a SPOF and latency bottleneck), or sharing a **symmetric** encryption key across untrusted microservices (any holder can decrypt AND forge tokens!).
- **Why Conditional**: Balances revocation immediacy against network round-trip latency and key-distribution complexity (`INV-001/03` P02). For encrypted tokens validated locally, prefer asymmetric RSA/EC encryption certificates with automated rotation over shared symmetric keys.

```csharp
// Asymmetric private_key_jwt introspection client assertion (load key from Vault/store, never PEM in source).
builder.Services.AddOpenIddict().AddValidation(options =>
{
    options.SetIssuer(authority);
    options.AddAudiences("orders-api");
    options.UseIntrospection()
           .SetClientId("orders-api")
           .AddSigningKey(LoadSigningCertificateFromStore());
});
```

### CP-03: Multi-IdP `PolicyScheme` Dispatch & Mixed Cookie/JWT Single Host

- **Apply Only When**: A single API must accept tokens from 2+ distinct trusted IdPs (e.g., Entra ID + partner OIDC) or a single host genuinely serves both browser Cookie/BFF routes and external JWT Bearer API routes (`INV-001/04` P01/P02).
- **Do NOT Apply When**: A single IdP can federate upstream identities cleanly, or when separate API hosts/gateways keep trust boundaries simpler.
- **Why Conditional**: `ForwardDefaultSelector` inspects an **unvalidated** `iss` claim strictly for routing to the right cryptographic handler. Each scheme MUST keep isolated `ValidIssuers` and `ValidAudiences` (never shared arrays), and unknown/missing issuers must route to a dedicated **reject** scheme -- never fall back to a trusted IdP scheme.

```csharp
options.ForwardDefaultSelector = ctx =>
{
    var auth = ctx.Request.Headers.Authorization.ToString();
    if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        var token = auth["Bearer ".Length..].Trim();
        var handler = new JsonWebTokenHandler();
        if (handler.CanReadToken(token))
        {
            return handler.ReadJsonWebToken(token).Issuer switch
            {
                var iss when iss == entraIssuer => "EntraScheme",
                var iss when iss == partnerIssuer => "PartnerScheme",
                _ => "RejectUnknownScheme"
            };
        }
    }
    return "RejectUnknownScheme";
};
```

### CP-04: OAuth 2.0 Token Exchange (RFC 8693) with `act` Claim Delegation

- **Apply Only When**: Building multi-hop BFF/microservice architectures that require down-scoped delegation tokens with explicit audit provenance (`act` claim) rather than forwarding broad user bearer tokens across internal services (`INV-001/03` P04).
- **Do NOT Apply When**: Simple single-hop BFF-to-API calls suffice, or when you cannot enforce strict scope intersection, subject-type checks (user vs. machine), and actor authorization (`may_act` policy).
- **Why Conditional**: Reduces blast radius per hop, but introduces complex protocol rules. `Geonosis` `Exchange()` L419 blindly grants `request.GetScopes()` without intersecting against the subject token's scopes, risking **scope escalation**!

```csharp
// Intersect requested scopes with subject token scopes before issuing exchanged token.
var subjectScopes = subjectPrincipal.GetScopes();
var grantedScopes = request.GetScopes().Intersect(subjectScopes, StringComparer.Ordinal).ToImmutableArray();
if (grantedScopes.IsEmpty)
{
    return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: Hardcoded Secrets, `ClientSecret` in Public Clients & Dev JWT Keys

- **What It Looks Like**: `options.ClientSecret = "secret"`, embedding an OAuth `ClientSecret` inside a desktop/CLI executable, using `AddDevelopmentSigningCertificate()` / `RandomNumberGenerator.GetBytes(32)` in production, or exposing an unauthenticated `/generateJwtToken?name=...` endpoint.
- **Why It Is a Bad Practice**: Violates Security (OWASP A02/A07). Observed in `dotnet/eShop` `WebApp/Extensions/Extensions.cs` L78 (`ClientSecret = "secret"`, `INV-001/01` P05), `openiddict` `Sorgan.Console.Client/Program.cs` L61-L62 (hardcoded GitHub `ClientSecret` in native client, `INV-001/03` P07), and `grpc-dotnet` `Ticketer/Server/Program.cs` (ephemeral random JWT key + unauthenticated token minting endpoint, `INV-001/02` P06).
- **Replace With**: Load confidential secrets from Key Vault/managed identity (or `private_key_jwt`, BP-03); keep native/CLI clients strictly public with PKCE/Device Flow (BP-06); delegate token issuance to a hardened IdP.

### AP-02: Disabled Metadata HTTPS, `ValidateAudience/Issuer = false` & Plaintext `http://`

- **What It Looks Like**: `options.RequireHttpsMetadata = false`, `ValidateAudience = false`, `ValidateIssuer = false`, or forwarding bearer tokens over plaintext `http://basket-api` / `http://todoapi`.
- **Why It Is a Bad Practice**: Violates Security (MITM & cross-API token confusion). Observed in `eShop` `AuthenticationExtensions.cs` L39/L49 (`INV-001/01` P05), `Duende` `DPoP/Api/Program.cs` L19 (`ValidateAudience = false`, `INV-001/03` P08), `Ticketer` (`ValidateIssuer = false`, `INV-001/02` P06), and `TodoApp` `http://todoapi` (`INV-001/01` P06).
- **Replace With**: Enforce `RequireHttpsMetadata = true`, `ValidateIssuer = true`, `ValidateAudience = true`, `ValidTypes = ["at+jwt"]`, and HTTPS/mTLS on all internal hops (BP-02).

### AP-03: `DisableAccessTokenEncryption()`, Unfiltered Scope Exchange & AD SID Bloat

- **What It Looks Like**: Calling `options.DisableAccessTokenEncryption()` when tokens carry PII, granting arbitrary `request.GetScopes()` during RFC 8693 exchange, or calling `SetDestinations(c => [AccessToken, IdentityToken])` on raw Windows/AD Negotiate principals.
- **Why It Is a Bad Practice**: Violates Security & Performance. Observed in `Geonosis.Auth/Program.cs` L81 (`DisableAccessTokenEncryption()`) and L419 (scope escalation risk, `INV-001/03` P04), and `Weytta` L90 (copying all AD group SIDs into both tokens, causing header overflow and disclosing internal AD structure, `INV-001/03` P06).
- **Replace With**: Keep access-token encryption enabled (or strip PII from JWTs), intersect scopes during token exchange (CP-04), and map an explicit least-privilege allowlist of claims in `GetDestinations`.

### AP-04: `PFX "1234"`, `RevocationMode.NoCheck`, `AllowAnyClientCertificate` & `ShowPII=true`

- **What It Looks Like**: Loading PFX files with hardcoded password `"1234"`, setting `AllowedCertificateTypes = CertificateTypes.All`, `RevocationMode = X509RevocationMode.NoCheck`, `ValidateCertificateUse = false`, `ValidateValidityPeriod = false`, `AllowAnyClientCertificate()`, logging raw `X-ARR-ClientCert` headers, hardcoding thumbprints, or leaving `IdentityModelEventSource.ShowPII = true`.
- **Why It Is a Bad Practice**: Violates Security across TLS, PKI, and log confidentiality. All of these shortcuts appear together in `damienbod/AspNetCoreCertificates` (`INV-001/04` P03/P04/P05).
- **Replace With**: Use OS/KMS-managed chained X.509 certs with online revocation, validity, and EKU checks enabled (BP-04); remove raw header `Console.WriteLine`; gate `ShowPII` strictly to `IsDevelopment()`.

### AP-05: Multi-IdP Unknown-Token Fallback & Shared `ValidAudiences` Across Schemes

- **What It Looks Like**: Sharing identical `ValidIssuers`/`ValidAudiences` config arrays across Auth0 and Entra ID schemes, instantiating `new JwtSecurityTokenHandler()` per request, and returning `Consts.MY_AAD_SCHEME` as default when an issuer is unknown or unreadable.
- **Why It Is a Bad Practice**: Violates Security and Performance. Blurs tenant/IdP trust boundaries, allows attacker-controlled or malformed tokens to hit a trusted handler, and triggers unnecessary allocations (`damienbod/aspnetcore-standup-securing-apis` `apis-multiple-idps_02.md`, `INV-001/04` P01).
- **Replace With**: Isolate `ValidIssuers`/`ValidAudiences` per scheme, reuse `JsonWebTokenHandler`, compare `"Bearer "` with `StringComparison.OrdinalIgnoreCase`, and fall back strictly to a reject scheme (CP-03).

### AP-06: Cookie Token Bloat, Unserialized Refresh Races & Missing BFF->API Auth / Lockout

- **What It Looks Like**: Storing rolling refresh tokens inside browser cookies, omitting service-to-service auth between BFF and internal user APIs, or skipping lockout checks inside DB-backed user auth handlers.
- **Why It Is a Bad Practice**: Violates Correctness and Security. In `Dantooine`, concurrent requests race when rewriting cookies with rotated refresh tokens, invalidating active sessions (`INV-001/03` P03). In `TodoApp`, `UsersApi.cs` L16 notes missing BFF->API auth and `CheckCurrentUserAuthHandler.cs` L28 notes missing lockout verification (`INV-001/01` P07).
- **Replace With**: Store tokens server-side with single-flight refresh locking (BP-01), enforce service-to-service auth (mTLS or `client_credentials`) on BFF->API calls, and check user lockout/security-stamp state.

## 5. Production Hardening & Review Checklist

- `[ ]` Browser SPAs/Blazor apps use a BFF with `__Host-`, `HttpOnly`, `Secure`, `SameSite=Strict` cookies and CSRF antiforgery checks (zero tokens in browser storage).
- `[ ]` BFF token refresh uses server-side session storage plus per-user single-flight locking and avoids blindly replaying unsafe `POST` bodies on `401`.
- `[ ]` JWT Bearer enables `RequireHttpsMetadata = true`, `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateLifetime = true`, `MapInboundClaims = false`, and `ValidTypes = ["at+jwt"]`.
- `[ ]` Zero hardcoded `ClientSecret`, PFX passwords (`"1234"`), embedded PEM private keys, or dev signing certs remain outside Development.
- `[ ]` Native/CLI clients use PKCE system browser or Device Flow with `https://` URI checks and OS credential storage (zero embedded secrets).
- `[ ]` mTLS endpoints use `X509CertificateLoader`, `CertificateTypes.Chained`, `X509RevocationMode.Online`, `ValidateCertificateUse = true`, and `ValidateValidityPeriod = true`.
- `[ ]` `IdentityModelEventSource.ShowPII` is strictly gated to `IsDevelopment()`, and raw `proofToken` / `X-ARR-ClientCert` headers are never logged or echoed.
- `[ ]` Multi-IdP `PolicyScheme` isolates issuers/audiences per scheme and routes unknown tokens to a dedicated reject scheme.
- `[ ]` Authorization handlers compare immutable `sub`/`oid` claims (never mutable display names), check lockout status, and fail closed.
- `[ ]` Commercial licensing obligations (for example, `Duende` runtime packages) are cleared by legal/procurement before production deployment.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-001` REST, BFF & `TodoApp` / `eShop`: `INV-001/01` (`01-rest-minimal-apis-and-sse.md`)
- `INV-001` gRPC Auth (`Ticketer` / `Certifier`): `INV-001/02` (`02-grpc-and-http2-streaming.md`)
- `INV-001` OAuth, OIDC, mTLS, DPoP & BFF: `INV-001/03` (`03-oauth-oidc-mtls-dpop-bff.md`)
- `INV-001` Multi-Scheme Auth, Certs & AuthZ: `INV-001/04` (`04-multi-scheme-authz-and-signalr.md`)
- `INV-004` YARP Reverse Proxy & Trust Boundary: `INV-004/03` (`03-http-proxies-reverse-proxies-and-load-balancers.md`)
