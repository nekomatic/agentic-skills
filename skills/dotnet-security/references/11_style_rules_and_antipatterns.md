# 11. Normative Security Style Rules & Anti-Pattern Diffs (.NET 8--10)

## Contents

- [1. Normative Rules (RFC 2119)](#1-normative-rules-rfc-2119)
- [2. Positive Replacement Table](#2-positive-replacement-table)
- [3. Minimal Bad-to-Good Hardening Diffs](#3-minimal-bad-to-good-hardening-diffs)
- [4. Pass 2 Verification Checklist](#4-pass-2-verification-checklist)

## 1. Normative Rules (RFC 2119)

1. Browser SPAs and Blazor apps **MUST** keep OAuth tokens server-side in a BFF
   with `__Host-`, `HttpOnly`, `Secure`, `SameSite=Strict` cookies and CSRF checks.
2. JWT Bearer validation **MUST** set `RequireHttpsMetadata = true`,
   `MapInboundClaims = false`, `ValidateIssuer = true`, `ValidateAudience = true`,
   `ValidateLifetime = true`, and `ValidTypes = ["at+jwt"]`.
3. Machine-to-machine auth **SHOULD** use `private_key_jwt` / X.509 assertions
   and enforce `azpacr == "2"` where Entra ID v2 issues tokens.
4. mTLS code **MUST** use `.NET 9/10` `X509CertificateLoader`,
   `CertificateTypes.Chained`, `X509RevocationMode.Online`, EKU, and validity checks.
5. Secrets **MUST NOT** appear in source code, `appsettings.json`, URLs, or
   public native/CLI binaries.
6. Cloud backend clients **SHOULD** use passwordless identity
   (`ManagedIdentityCredential` in prod, IAM roles, or Workload Identity/ADC).
7. Passwords **MUST** use `PasswordHasher<TUser>` (or Argon2id); secret digests
   **MUST** compare with `CryptographicOperations.FixedTimeEquals`.
8. Logging **MUST** register `ErasingRedactor` fallback and keep
   `AddExtendedHttpClientLogging` `LogBody = false`.
9. `IdentityModelEventSource.ShowPII`, `EnableSensitiveDataLogging`, and
   `ProblemDetails.Detail` **MUST** remain off outside Development.
10. CORS **MUST** specify exact origins without trailing slashes; apps **MUST
    NOT** combine wildcard or reflect-all origins with credentials.
11. Outbound user-URL fetchers **MUST** validate resolved IPs inside
    `SocketsHttpHandler.ConnectCallback` with `AllowAutoRedirect = false`.
12. Multi-IdP `PolicyScheme` selectors **MUST** isolate issuers/audiences per
    scheme and route unknown issuers to a reject scheme.
13. Auth handlers and token code **MUST** avoid `null!`, `default!`, `!.`, and
    gratuitous `return null;`; fail closed via `AuthenticateResult.Fail`,
    `Try*`, or explicit error results.
14. Claims, security options, and policy records **MUST** stay immutable
    (`sealed record`, `required init`, `FrozenSet<string>`).
15. Crypto and digest checks **MUST** operate on `ReadOnlySpan<byte>`
    (`FixedTimeEquals`, `ZeroMemory`) instead of unnecessary heap copies.
16. Auth handlers, protectors, and middleware **MUST** default to
    `internal sealed` (`public` only for exported library contracts).

## 2. Positive Replacement Table

| Use This (Preferred Idiom) | Instead Of (Deprecated / Risky Form) |
| --- | --- |
| `JsonWebTokenHandler` + `MapInboundClaims = false` | Legacy `JwtSecurityTokenHandler` with XML claims |
| `X509CertificateLoader.LoadPkcs12FromFile(...)` | Obsolete `new X509Certificate2(byte[])` |
| `ManagedIdentityCredential` in production | Unnarrowed `DefaultAzureCredential` or static keys |
| `CryptographicOperations.FixedTimeEquals` | `==` or `string.Equals` on HMAC/API keys |
| `ErasingRedactor` for secrets/low-entropy PII | `HmacRedactor` on SSNs, phones, or passwords |
| `AddKeyPerFile` / Vault + `.ValidateOnStart` | Hardcoded `ClientSecret` or PFX `"1234"` |
| `TrustServerCertificate=False` / `SSL Mode=VerifyFull` | `TrustServerCertificate=True` / `AllowAnyServerCert` |
| `Url.IsLocalUrl` + `ConnectCallback` SSRF block | Pre-check DNS lookup + `AllowAutoRedirect = true` |
| `WithOrigins(exactList)` + `nosniff` + CSP | `SetIsOriginAllowed(_ => true)` + missing headers |
| Public PKCE / Device Flow for CLI/native apps | Embedded `ClientSecret` in desktop/CLI binaries |
| `AesGcm` / `ChaCha20Poly1305` envelope encryption | Unauthenticated raw AES-CBC without HMAC |

## 3. Minimal Bad-to-Good Hardening Diffs

### Hardcoded Secrets & Dev Signing Certs
```diff
- options.ClientSecret = "demo-value";
- services.AddOpenIddict().AddServer(o => o.AddDevelopmentSigningCertificate());
+ // Prod: private_key_jwt / ManagedIdentity / Key Vault cert; keep CLI/native clients public (PKCE/Device Flow)
```

### Disabled Metadata, Issuer & Audience Checks
```diff
- options.RequireHttpsMetadata = false;
- options.TokenValidationParameters.ValidateAudience = false;
- options.TokenValidationParameters.ValidateIssuer = false;
+ options.RequireHttpsMetadata = true;
+ options.TokenValidationParameters.ValidateAudience = true;
+ options.TokenValidationParameters.ValidateIssuer = true;
+ options.TokenValidationParameters.ValidTypes = ["at+jwt"];
```

### Access-Token Encryption & Scope Escalation
```diff
- serverOptions.DisableAccessTokenEncryption();
- principal.SetScopes(request.GetScopes());
+ // Keep encryption enabled; intersect requested scopes with subjectPrincipal.GetScopes()
+ // Map explicit least-privilege allowlist in GetDestinations (exclude SecurityStamp)
```

### Certificate Validation & `ShowPII`
```diff
- options.AllowedCertificateTypes = CertificateTypes.All;
- options.RevocationMode = X509RevocationMode.NoCheck;
- options.ValidateValidityPeriod = false;
- IdentityModelEventSource.ShowPII = true;
+ options.AllowedCertificateTypes = CertificateTypes.Chained;
+ options.RevocationMode = X509RevocationMode.Online;
+ options.ValidateValidityPeriod = true;
+ options.ValidateCertificateUse = true;
+ if (app.Environment.IsDevelopment()) { IdentityModelEventSource.ShowPII = true; }
```

### Multi-IdP Unknown-Issuer Fallback & BFF Cookie Tokens
```diff
- _ => "EntraScheme" // Falls back to trusted IdP on unknown issuer!
- options.SaveTokens = true; // Rolling refresh tokens race inside browser cookies!
+ _ => "RejectUnknownScheme" // Dedicated fail-closed reject handler
+ // Store tokens server-side with per-user single-flight refresh lock + HTTPS/mTLS hop
```

### Secrets in Query Strings & Unnarrowed Credentials
```diff
- var resp = await http.GetAsync($"https://api.example.com/items?api_key={key}");
- TokenCredential cred = new DefaultAzureCredential();
+ req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
+ TokenCredential cred = env.IsDevelopment() ? new DefaultAzureCredential() : new ManagedIdentityCredential(clientId);
```

### Sensitive Logging, Backend TLS & CORS
```diff
- options.EnableSensitiveDataLogging();
- ctx.ProblemDetails.Detail = exception.ToString();
- Server=db;Encrypt=True;TrustServerCertificate=True;
- p.SetIsOriginAllowed(_ => true).AllowCredentials();
+ if (env.IsDevelopment()) { options.EnableSensitiveDataLogging(); }
+ if (!env.IsDevelopment()) { ctx.ProblemDetails.Detail = null; }
+ Server=db;Encrypt=True;TrustServerCertificate=False;
+ p.WithOrigins(allowedOrigins).AllowCredentials();
```

### SSRF Pre-Check & `HmacRedactor` Misuse
```diff
- var ips = await Dns.GetHostAddressesAsync(uri.Host); // DNS rebinding TOCTOU!
- r.SetHmacRedactor(opts, AppDataClassifications.NationalId); // Low-entropy PII!
+ // Validate resolved IP inside SocketsHttpHandler.ConnectCallback with AllowAutoRedirect = false
+ r.SetFallbackRedactor<ErasingRedactor>();
```

## 4. Pass 2 Verification Checklist

- `[ ]` Zero hardcoded secrets, PFX passwords, embedded private keys, or `?api_key=` query params.
- `[ ]` JWT validation enforces `at+jwt`, `iss`, `aud`, `exp`, HTTPS metadata, and `MapInboundClaims = false`.
- `[ ]` `ShowPII`, `EnableSensitiveDataLogging`, and `ProblemDetails.Detail` are disabled outside Development.
- `[ ]` `ErasingRedactor` fallback is registered and HTTP body logging is `false`.
- `[ ]` All DB/Redis/broker connections enforce verified TLS (`TrustServerCertificate=False`, `SSL Mode=VerifyFull`, `ssl=true`).
- `[ ]` Exact CORS origins, `UseAntiforgery` on cookie mutations, `nosniff`, CSP, `Referrer-Policy`, and `HSTS` active.
- `[ ]` User-supplied egress URLs enforce `ConnectCallback` IP filtering and `AllowAutoRedirect = false`.
- `[ ]` Commercial runtime dependencies (`Duende.*`) cleared before production.
