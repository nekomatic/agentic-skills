# 12. Gated 6-Phase Security Hardening & Key-Rotation Pipeline

## Contents

- [1. Phase Flow & Human Stop-Gates](#1-phase-flow--human-stop-gates)
- [2. Retry Caps & Rollback Protocol](#2-retry-caps--rollback-protocol)
- [3. Per-Phase Exit Checklists](#3-per-phase-exit-checklists)
- [4. Sign-Off & Escalation Template](#4-sign-off--escalation-template)

## 1. Phase Flow & Human Stop-Gates

`1. Discover -> 2. Plan -> 3. Implement -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

Never modify authentication schemes, key rings, certificates, or CORS/CSP
policies before completing Phase 2 (`Plan`) and clearing the matching gate.

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Plan / License) | Adopting commercial packages (`Duende.IdentityServer`, `Duende.BFF`), DPoP replay caches, RFC 8693 Token Exchange, or `.NET 10` Passkeys | Legal/procurement clearance, Redis/KMS dependency plan, and account-recovery flow approved |
| **GATE-2** (Auth & Key Rotation) | Rotating signing certs, Data Protection keys, HMAC redaction keys, client secrets, disabling `ClientSecret` flows, or changing `ValidIssuers`/`ValidAudiences`/`azpacr` | Dual-key overlap window defined, rollback key retained, and lockout-prevention test plan signed off |
| **GATE-3** (Prod Cutover) | Retiring old secrets/certs, enabling strict CORS/CSP/`HSTS`, flipping `RequireHttpsMetadata = true`, changing DB `TrustServerCertificate=False`, or enforcing `FallbackPolicy` | Staged rollout (report-only/canary where possible), `401`/`403` alert thresholds, and rollback trigger ready |

## 2. Retry Caps & Rollback Protocol

- **Fix-Cycle Cap**: Max **2** fix cycles on authentication, cryptographic, or
  TLS verification failures before escalating. Do **not** weaken validation
  (`ValidateAudience = false`, `RevocationMode.NoCheck`, `AllowAnyServerCert`)
  to make a test pass.
- **Key-Rotation Rollback**: Retain previous valid signing/encryption/Data
  Protection keys in read/decrypt-only mode during overlap. Never delete old
  keys until max token/cookie lifetime expires with zero errors.
- **CORS / CSP Rollback**: Revert header enforcement to the prior allowlist or
  CSP `Report-Only` immediately if legitimate browser flows break.
- **Credential Exposure**: If a real secret is found in Git history or logs,
  **stop** normal delivery and trigger out-of-band rotation and incident
  response.

## 3. Per-Phase Exit Checklists

### Phase 1: Discover
- `[ ]` Browser SPAs/Blazor apps, APIs, gRPC services, workers, and native/CLI clients mapped across trust boundaries.
- `[ ]` Hardcoded secrets, PFX passwords, embedded PEM keys, query-string tokens, and unauthenticated token endpoints inventoried.
- `[ ]` JWT configs inspected for `RequireHttpsMetadata`, `ValidateIssuer`, `ValidateAudience`, `ValidTypes`, and `MapInboundClaims`.
- `[ ]` Multi-IdP `PolicyScheme` configs checked for shared `ValidAudiences` or trusted-scheme fallback.
- `[ ]` Certificate/mTLS handlers inspected for `NoCheck`, `ValidateValidityPeriod = false`, `AllowAnyClientCertificate`, and obsolete `X509Certificate2(byte[])`.
- `[ ]` Prod flags audited for `ShowPII`, `EnableSensitiveDataLogging`, `UseDeveloperExceptionPage`, raw `ProblemDetails.Detail`, and `ASPNETCORE_ENVIRONMENT=Development` in Dockerfiles.
- `[ ]` Backend connection strings audited for `TrustServerCertificate=True`, `AllowAnyServerCert`, or plaintext `http://`/`ssl=false`.
- `[ ]` Commercial runtime licensing obligations flagged (`Duende.*`).

### Phase 2: Plan
- `[ ]` **GATE-1** approved for commercial packages, DPoP, Token Exchange, or `.NET 10` Passkeys.
- `[ ]` **GATE-2** approved for key, certificate, Data Protection, HMAC, or secret rotations with dual-key overlap.
- `[ ]` Auth topology chosen (BFF, local JWT vs. introspection, isolated multi-IdP `PolicyScheme`).
- `[ ]` Lockout-prevention plan documented for `azpacr == "2"`, `ValidTypes = ["at+jwt"]`, and `FallbackPolicy`.
- `[ ]` Passwordless IAM plan mapped (`ManagedIdentityCredential` / IAM Role / Workload Identity).
- `[ ]` Redaction policy mapped (`ErasingRedactor` fallback; `HmacRedactor` only on high-entropy IDs).
- `[ ]` Data Protection persistence/encryption backend planned across all replicas.
- `[ ]` Rollback keys, prior CORS/CSP headers, and abort thresholds recorded.

### Phase 3: Implement
- `[ ]` BFF stores tokens server-side with single-flight refresh lock, `__Host-` cookie, antiforgery, and HTTPS/mTLS downstream auth.
- `[ ]` API endpoints return `401`/`403` (not `302`) via `.NET 10` `IApiEndpointMetadata` or `OnRedirectToLogin`.
- `[ ]` JWT Bearer uses `JsonWebTokenHandler`, `MapInboundClaims = false`, `RequireHttpsMetadata = true`, `ValidTypes = ["at+jwt"]`, strict `iss`/`aud`/`exp`.
- `[ ]` M2M uses `private_key_jwt` / `azpacr == "2"`; native/CLI clients use public PKCE or HTTPS-validated Device Flow.
- `[ ]` mTLS uses `X509CertificateLoader`, `Chained`, `Online` revocation, EKU, and validity checks.
- `[ ]` RFC 8693 Token Exchange (if used) intersects scopes with subject scopes and sets `act`.
- `[ ]` AuthZ handlers compare immutable `sub`/`oid` (and `tid`), check lockout state, and fail closed.
- `[ ]` Secrets load via `user-secrets` (Dev) / `AddKeyPerFile` / Vault + `.ValidateOnStart`; prod uses `ManagedIdentityCredential`.
- `[ ]` Passwords use `PasswordHasher<TUser>`; HMAC/API keys use `FixedTimeEquals`; raw key buffers call `ZeroMemory` in `finally`.
- `[ ]` `ErasingRedactor` fallback + `AddExtendedHttpClientLogging` (`LogBody = false`) registered.
- `[ ]` Exact CORS origins, `nosniff`, CSP, `Referrer-Policy`, `HSTS`, `Url.IsLocalUrl`, and `ConnectCallback` SSRF guard active.

### Phase 4: Verify
- `[ ]` Retry counter tracked (max **2** fix cycles on auth/crypto/TLS failures).
- `[ ]` Negative JWT tests reject expired, wrong-`aud`, wrong-`iss`, wrong-`typ`, and tampered tokens.
- `[ ]` Multi-IdP test verifies unknown/malformed issuer hits reject scheme (`401`).
- `[ ]` IDOR / cross-tenant tests verify `403`/`404` across users and tenants.
- `[ ]` BFF concurrency test confirms parallel calls with expired access token execute exactly one refresh.
- `[ ]` mTLS test rejects expired, self-signed, wrong-EKU, and unallowlisted thumbprints.
- `[ ]` SSRF test blocks `127.0.0.1`, `169.254.169.254`, `::ffff:169.254.169.254`, and `302` redirects.
- `[ ]` Log capture confirms zero raw tokens, cookies, API keys, cert headers, or PII.

### Phase 5: Hardening
- `[ ]` C# hygiene clean: zero `null!`/`default!`/`!.`, `internal sealed` defaults, immutable records, `ReadOnlySpan<byte>` crypto.
- `[ ]` Zero `ShowPII`, `EnableSensitiveDataLogging`, `UseDeveloperExceptionPage`, or raw `ProblemDetails.Detail` outside Dev.
- `[ ]` Zero `TrustServerCertificate=True`, `AllowAnyServerCert`, or plaintext internal backend hops.
- `[ ]` `DisableAccessTokenEncryption` absent (or PII stripped); DPoP uses distributed Redis replay cache.
- `[ ]` `EnableForHttps` remains `false` on secret/CSRF-bearing responses; Dockerfile omits `Development`.
- `[ ]` **GATE-3** approved before retiring old keys/secrets or flipping strict prod flags.

### Phase 6: Sign-Off & Rollback Verification
- `[ ]` Old keys retained decrypt-only until max TTL expires; retirement date scheduled.
- `[ ]` Alerts active for `401`/`403` spikes, certificate expiry (<30 days), and secret-rotation failures.
- `[ ]` Independent read-only two-pass security review completed; static security gates and Semgrep green.
- `[ ]` Final summary records resolved items, license status, risk acceptances, and rollback commands.

## 4. Sign-Off & Escalation Template

```markdown
### Security Hardening Summary
- Target TFM: net8.0 | net9.0 | net10.0
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: <N>/2
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Key Overlap / Rotation Window: <dates or N/A>
- Commercial Licenses Cleared: <Duende status or N/A>
- Rollback Artifact / Old Key Status: <retained decrypt-only until ...>
```
