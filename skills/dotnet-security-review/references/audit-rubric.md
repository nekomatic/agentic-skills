# `.NET` Security, Auth & Secrets Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. AuthN, AuthZ, BFF, mTLS & DPoP](#1-authn-authz-bff-mtls--dpop)
- [2. Secrets, Passwords, PII & Web Hardening](#2-secrets-passwords-pii--web-hardening)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. AuthN, AuthZ, BFF, mTLS & DPoP

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Hardcoded `ClientSecret`, secret inside desktop/CLI public client, `AddDevelopmentSigningCertificate` in prod, or unauthenticated token-minting endpoint | Confirm not strictly inside an isolated `Tests/` fixture | Key Vault / Managed Identity / `private_key_jwt`; public clients use PKCE / Device Flow |
| Anti-Pattern | `BLOCK` | `RequireHttpsMetadata = false`, `ValidateAudience = false`, `ValidateIssuer = false`, or bearer forwarded over `http://` | Check `#if DEBUG` / test-only guards | Enable `RequireHttpsMetadata`, `ValidateIssuer`, `ValidateAudience`, `ValidTypes = ["at+jwt"]`, HTTPS/mTLS |
| Anti-Pattern | `BLOCK` | `DisableAccessTokenEncryption` with PII claims, unfiltered RFC 8693 scope exchange, or raw AD group SIDs copied into tokens | Inspect `GetDestinations` and `SetScopes` | Keep token encryption or strip PII; intersect scopes on exchange; allowlist claims |
| Anti-Pattern | `BLOCK` | Hardcoded PFX password, `CertificateTypes.All`, `RevocationMode.NoCheck`, `ValidateCertificateUse = false`, `AllowAnyClientCertificate`, logging raw cert headers, `ShowPII = true` | Check `IsDevelopment` gate on `ShowPII` and cert loader path | `X509CertificateLoader` from OS/KMS store, full revocation/EKU/validity checks, Dev-only `ShowPII` |
| Anti-Pattern | `BLOCK` | Multi-IdP `PolicyScheme` sharing `ValidIssuers`/`ValidAudiences`, creating `new JwtSecurityTokenHandler` per request, or falling back to trusted scheme on unknown issuer | Trace `ForwardDefaultSelector` return branches | Isolate config per scheme, reuse `JsonWebTokenHandler`, `OrdinalIgnoreCase` `"Bearer "`, default to reject scheme |
| Anti-Pattern | `BLOCK` | Rolling refresh tokens stored in browser cookies (concurrent refresh race), missing BFF->API auth, or missing lockout check in DB auth handler | Inspect cookie payload and BFF downstream handler | Server-side token store with single-flight refresh lock, service-to-service auth, lockout/security-stamp check |

## 2. Secrets, Passwords, PII & Web Hardening

| Rule ID | Severity | Anti-Pattern | Pass 2 Verification | Replacement |
| --- | --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | Secrets in git/config, `?api_key=` / `?access_token=` query params, or unnarrowed `DefaultAzureCredential` in prod | Check `.gitignore` and prod DI registration | `user-secrets` (dev), `AddKeyPerFile`/Vault + `ValidateOnStart`, `ManagedIdentityCredential`, header auth |
| Anti-Pattern | `BLOCK` | `EnableSensitiveDataLogging`, unguarded `UseDeveloperExceptionPage`, raw `exception.Message` in `ProblemDetails.Detail`, or `ASPNETCORE_ENVIRONMENT=Development` in `Dockerfile` | Confirm environment condition wraps diagnostic flags | Gate strictly to `IsDevelopment`; strip `ProblemDetails.Detail` in prod; keep `traceId` |
| Anti-Pattern | `BLOCK` | `TrustServerCertificate=True`, `RemoteCertificateValidationCallback => true`, or plaintext `http://`/`ssl=false` to DB/Redis/broker | Check whether traffic stays on verified mTLS mesh or loopback | `Encrypt=True;TrustServerCertificate=False` (SQL), `SSL Mode=VerifyFull` (Postgres), `ssl=true` (Redis) |
| Anti-Pattern | `BLOCK` | `AllowAnyOrigin` + `AllowCredentials`, `SetIsOriginAllowed(_ => true)`, missing `nosniff`/CSP/HSTS, or missing `UseAntiforgery` on cookie mutations | Verify cookie vs. pure-bearer auth model | Exact CORS origin allowlist, defensive headers, `UseAntiforgery` on cookie endpoints |
| Anti-Pattern | `BLOCK` | Naive pre-check `Dns.GetHostAddressesAsync` SSRF, `AllowAutoRedirect = true` on user-URL fetches, or `HmacRedactor` on SSNs/phone numbers/DOBs | Inspect `SocketsHttpHandler` config and redaction classifications | Check resolved IP inside `ConnectCallback` + `AllowAutoRedirect = false`; use `ErasingRedactor` for low-entropy PII |

### Minimal Bad -> Good Diff (Original `.NET 10` SSRF Guard)

```diff
- var ips = await Dns.GetHostAddressesAsync(uri.Host, ct);
- if (ips.Any(IsPrivate)) throw new InvalidOperationException();
- return await httpClient.GetAsync(uri, ct); // DNS rebind + 302 redirect bypass!
+ var handler = new SocketsHttpHandler
+ {
+     AllowAutoRedirect = false,
+     ConnectCallback = async (ctx, ct) =>
+     {
+         var addrs = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
+         if (addrs.Any(IsBlockedRange)) throw new SecurityException("Blocked egress IP.");
+         var sock = new Socket(SocketType.Stream, ProtocolType.Tcp);
+         try { await sock.ConnectAsync(addrs, ctx.DnsEndPoint.Port, ct); return new NetworkStream(sock, true); }
+         catch { sock.Dispose(); throw; }
+     }
+ };
```

## 3. Conditional Boundary Checks

- **DPoP (RFC 9449)**: Flag as `BLOCK` if enabled across multiple pods with `AddDistributedMemoryCache` (breaks replay protection!) or without license review (`Duende`).
- **Introspection vs. Local JWT**: Flag `CONCERNS` if introspection has zero cache/resilience on hot paths, or if symmetric JWE keys are shared across untrusted services.
- **RFC 8693 Token Exchange**: Flag `CONCERNS` if missing subject-type check, scope intersection, or `may_act` authorization.
- **`HmacRedactor`**: Flag `BLOCK` on secrets/SSNs/phones/DOBs; allow `INFO`/`[+]` only on high-entropy IDs with >=32-byte Vault-managed keys.
- **`CryptographicOperations.ZeroMemory`**: Note `INFO` caveat that unpinned managed arrays may be copied by GC compaction.
- **`EnableForHttps = true` Compression**: Flag `CONCERNS` (`BREACH`) when combined with reflected user input and CSRF tokens/secrets.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm placeholder strings in unit tests (`"test-key"`, `"fake"`) are NOT production config before filing.
- `[ ]` Verify no raw secret bytes are copied into the review report (always redact).
- `[ ]` Check whether `AllowAutoRedirect = false` is set on the named `HttpClient` registration before flagging SSRF.
- `[ ]` Verify `UseAntiforgery` is only demanded for cookie-authenticated endpoints (not pure `Authorization: Bearer` APIs).
- `[ ]` Check whether `Duende` packages are in use and flag commercial-license verification if applicable.
