# 10. Security Architecture Decisions, STRIDE & ADR Template

## Contents

- [1. Socratic Architecture Intake (8 Questions)](#1-socratic-architecture-intake-8-questions)
- [2. Authentication & Token-Binding Decision Matrix](#2-authentication--token-binding-decision-matrix)
- [3. Secrets, PII & Transport Decision Matrix](#3-secrets-pii--transport-decision-matrix)
- [4. High-Signal Red Flags & STRIDE Checklist](#4-high-signal-red-flags--stride-checklist)
- [5. 1-Page MADR ADR + EARS Template](#5-1-page-madr-adr--ears-template)

## 1. Socratic Architecture Intake (8 Questions)

Resolve these decisions **before** writing auth middleware, JWT configs,
certificate handlers, or secret-management code:

1. **Client Topology**: Are callers browsers (SPA/SSR requiring cookie-backed
   BFF), native/mobile/CLI apps (public PKCE/Device Flow), or M2M services?
2. **Identity Provider Count**: Single IdP, or 2+ IdPs / mixed Cookie + JWT
   schemes sharing one host (`ForwardDefaultSelector`)?
3. **Revocation vs. Latency**: Immediate opaque-token revocation (introspection
   with `private_key_jwt`) or low-latency local JWT validation (5--15 min TTL)?
4. **Sender-Constrained Tokens**: Do regulatory/threat requirements justify
   `DPoP` (RFC 9449 with distributed Redis replay cache + KMS) or `mTLS` client
   certs, and does license policy allow commercial packages (`Duende`)?
5. **Multi-Hop Delegation**: Will internal hops require down-scoped RFC 8693
   token exchange with `act` actor provenance?
6. **PII & Log Correlation**: Must logs correlate high-entropy IDs via rotated
   `>= 32`-byte HMAC keys, or erase everything unconditionally?
7. **Compression & Secrets**: Do HTTPS responses reflect untrusted input
   alongside CSRF/session secrets (requiring `EnableForHttps = false`)?
8. **STRIDE Trust-Boundary Walkthrough**: Walk all six categories (`Spoofing`,
   `Tampering`, `Repudiation`, `Information Disclosure`, `Denial of Service`,
   `Elevation of Privilege`) for each new boundary -- never skip silently.

## 2. Authentication & Token-Binding Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | .NET 8--10 Note |
| --- | --- | --- | --- | --- |
| Cookie + YARP BFF | Browser SPAs / Blazor keeping tokens server-side | Pure M2M APIs | CSRF if `SameSite`/antiforgery omitted | Built-in Cookie/OIDC + MIT YARP |
| Local JWT Bearer | High-RPS internal APIs, 5--15 min TTL | Immediate revocation required | Revocation delay until `exp` | `JsonWebTokenHandler`; AOT-friendly |
| Introspection (`private_key_jwt`) | Opaque tokens, instant revocation, private claims | Hot paths without resilient cache | Latency + IdP availability coupling | Cache with bounded TTL |
| `DPoP` (RFC 9449) | High-value APIs + Redis replay cache + NTP + KMS | Multi-pod with memory cache; no license | Node-local replay bypass | Commercial Duende vs. custom audited |
| `mTLS` (`AddCertificate`) | Zero-trust S2S with managed PKI & revocation | Behind proxy without cert header trust | `NoCheck` / `AllowAnyClientCertificate` | Kestrel + `X509CertificateLoader` |
| Multi-IdP `PolicyScheme` | One host genuinely serving 2+ IdPs or Cookie+JWT | Separate gateways / upstream federation simpler | Issuer/audience confusion | Per-scheme config + reject scheme |
| Token Exchange (RFC 8693) | Multi-hop delegation needing `act` provenance | Single-hop BFF-to-API suffices | Scope escalation if intersection missed | Enforce `may_act` + client perms |

## 3. Secrets, PII & Transport Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk |
| --- | --- | --- | --- |
| Key Vault / Managed Identity | All prod secrets, cert rotation, signing keys | Hardcoded `appsettings.json` / PFX `"1234"` | Secret leak in git/logs |
| `HmacRedactor` (`>= 32B` key) | Correlating high-entropy UUIDs/opaque IDs | Passwords, tokens, SSNs, phones, DOBs | Brute-force reversal if key leaks |
| `CryptographicOperations.ZeroMemory` | Short-lived raw key buffers in `finally` | Treating as GC-dump-proof | GC relocates unpinned arrays |
| `EnableForHttps = false` | Dynamic HTTPS responses mixing input + secrets | Global `true` on auth/HTML endpoints | `BREACH`/`CRIME` oracle leak |

## 4. High-Signal Red Flags & STRIDE Checklist

| Red Flag | Why It Matters |
| --- | --- |
| Bare `[Authorize]` on admin/financial routes | Checks authentication only; missing scope/role/owner policy |
| `ValidateAudience = false` / `RequireHttpsMetadata = false` | Cross-service token replay or downgrade/MITM |
| Returning EF entities directly from APIs | Exposes internal columns; project immutable DTOs |
| Unpartitioned / missing `AddRateLimiter` or body limits | Credential brute force or resource exhaustion |
| Non-structured interpolated logs with PII/secrets | Bakes sensitive values irreversibly into sinks |
| Missing `FallbackPolicy` (`RequireAuthenticatedUser`) | Undecorated endpoints default to anonymous |

| STRIDE Category | Concrete .NET 8--10 Check |
| --- | --- |
| **Spoofing** | `ValidateIssuer`/`Audience`/`Lifetime`, `azpacr == "2"`, mTLS, `ManagedIdentityCredential` |
| **Tampering** | Edge validation, purpose-chained `IDataProtector`, `AesGcm` AAD, DB concurrency tokens |
| **Repudiation** | Structured audit logs (`sub`/`oid`, tenant, resource, action, `traceId`) without secrets |
| **Info Disclosure** | Immutable DTOs, prod `ProblemDetails` without `Detail`, `ErasingRedactor`, `404` anti-enumeration |
| **Denial of Service** | Partitioned `AddRateLimiter`, body size limits, request timeouts, bounded pagination |
| **Elevation of Privilege** | Fail-closed `FallbackPolicy`, owner+tenant handlers, non-root container (`USER app`), RBAC |

## 5. 1-Page MADR ADR + EARS Template

```markdown
# ADR-NNN: Security, Identity & PII Architecture

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: .NET 8 | .NET 9 | .NET 10
- **Trust Boundary**: Internal mTLS | Public Browser (BFF) | Multi-IdP Edge

## Context & Decision Drivers
- Client types (browser / mobile / S2S): <fill>
- Revocation SLA & token TTL: <fill>
- Licensing constraints (OSS OpenIddict vs. commercial Duende): <fill>
- Data classification & PII correlation needs: <fill>

## Considered Options
1. <Option A -- e.g., YARP BFF + short-lived JWT>
2. <Option B -- e.g., DPoP + Redis replay cache>
3. <Option C -- e.g., mTLS + CertificateAuthentication>

## Decision & Trade-Offs
- **Chosen Option**: <option>
- **Why Not Alternatives**: <1-2 sentences>
- **Accepted Downsides**: <trade-off>

## Security Requirements (EARS + RFC 2119)
- **REQ-01 (Ubiquitous)**: Production token validation MUST enforce `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ValidTypes = ["at+jwt"]`, and `RequireHttpsMetadata = true`.
- **REQ-02 (Event-Driven)**: WHEN a certificate fails chain or revocation checks, the host MUST return HTTP `401`/`403` and log zero secret material.
- **REQ-03 (Unwanted Behavior)**: IF an HTTPS response mixes reflected input with session/CSRF secrets, THEN `EnableForHttps` MUST remain `false`.
- **REQ-04 (Where)**: WHERE DPoP runs across >=2 pods, replay state MUST use a shared distributed store (Redis).

## Sign-Off Gate
- [ ] Trust boundaries, IdP topology, revocation SLA, and STRIDE risks confirmed.
- [ ] Licensing compatibility verified (OSS vs. commercial).
```
