---
name: dotnet-security
description: >-
  Build, configure, harden, and migrate ASP.NET Core and C# security, identity,
  cryptography, certificate, secret-management, and SAST workflows on .NET 8,
  .NET 9, and .NET 10. USE FOR: JWT Bearer (at+jwt), multi-IdP PolicyScheme,
  IAuthorizationRequirementData, IDOR ownership handlers, Duende DPoP/BFF v4,
  OpenIddict OAuth 2.0/OIDC (Apache-2.0), YARP BFF, RFC 8693 token exchange,
  RFC 8628 device flow, X.509/mTLS (X509CertificateLoader), gRPC mTLS,
  X-ARR-ClientCert, user-secrets, AddKeyPerFile, Key Vault,
  ManagedIdentityCredential, IDataProtector, PasswordHasher/Argon2id, AesGcm,
  CryptoNet, .NET 10 Passkeys, MCP OAuth, ErasingRedactor, CORS/CSP/antiforgery,
  Url.IsLocalUrl, ConnectCallback SSRF blocks, BREACH trade-offs, Semgrep C#
  rules, security ADRs, and hardening checklists. DO NOT USE FOR: post-.NET 10
  previews, Minimal API routing/OpenAPI/AOT, EF Core tuning, standalone
  read-only security audits, or deterministic static gate scripts.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (ASP.NET Core servers and C# clients); excludes post-.NET 10 previews"
metadata:
  style: tech
  domain: security
  target-tfm: net8.0-net10.0
---

# .NET Security, Identity, Cryptography & Hardening (.NET 8--10)

This collective reference consolidates ASP.NET Core and C# authentication,
authorization, OAuth 2.0/OIDC (Duende and OpenIddict), mutual TLS and X.509
certificates, secrets and Data Protection, native AEAD and CryptoNet
cryptography, PII redaction, web hardening, Semgrep C# SAST rules, architecture
trade-offs, RFC 2119 style rules, and gated hardening pipelines for `.NET 8`,
`.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` exclusively. Reject
  post-`.NET 10` preview TFMs and APIs.
- **Version-gated platform APIs**:
  - `IAuthorizationRequirementData`, `PasswordHasher<TUser>` (PBKDF2-SHA512),
    `AddExtendedHttpClientLogging`, and `ErasingRedactor`: `.NET 8+`.
  - `X509CertificateLoader` (replaces obsolete `new X509Certificate2(byte[])`,
    `SYSLIB0057`): `.NET 9+`.
  - `IdentityPasskeyOptions` (WebAuthn), `IApiEndpointMetadata`,
    `ForwardedHeadersOptions.KnownIPNetworks` (replaces `KnownNetworks`,
    `ASPDEPR005`), `RedirectHttpResult.IsLocalUrl`, and experimental `MLDsa`
    (`SYSLIB5006`, gate on `MLDsa.IsSupported`): `.NET 10+`.
- **Licensing boundary**:
  - `OpenIddict.*` (`5.x--6.x`): **Apache-2.0** (free for production).
  - `Yarp.ReverseProxy`, `dotnet/extensions`, `System.Security.Cryptography`:
    **MIT**.
  - `Duende.IdentityServer` and `Duende.BFF` runtime packages: **Commercial
    license required in production** (free only for dev/test and qualifying
    small-organization thresholds). `DuendeSoftware/samples` code is MIT;
    `Duende.AccessTokenManagement` is Apache-2.0 (verify pinned NuGet metadata).
  - `CryptoNet` (`CryptoNetLib`): verify pinned NuGet license and maintenance;
    prefer native `AesGcm` / `ChaCha20Poly1305` envelope encryption for new code.
  - `Semgrep`: CLI is **LGPL-2.1** (check registry rule licenses per pack).
- **C# design hygiene**: Default concrete handlers, protectors, stores, and
  helpers to `internal sealed`. Use immutable DTOs/options (`sealed record`,
  `readonly record struct`, `required init`, `FrozenSet<string>`), explicit
  `CancellationToken` propagation, `ReadOnlySpan<byte>` for crypto comparisons,
  and zero unflagged `null!`, `default!`, or `!.` suppressions.

Read [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md)
for the complete version matrix, licensing table, and Native AOT notes.

## How to Use This Skill

1. Confirm target TFM (`net8.0`/`net9.0`/`net10.0`), client topology
   (browser BFF, native/CLI public client, or M2M service), and license policy
   (OSS OpenIddict vs. commercial Duende) before choosing APIs.
2. Open the **single most specific** reference file from the **Capability
   Index** below; add a companion only when a task spans two boundaries.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before signing off any security-sensitive change, walk the **Pre-Flight
   Checklist** at the end of this file.

## Mental Model (7 Security Invariants)

1. **Keep tokens off the browser.** SPAs and Blazor WASM authenticate via a
   BFF issuing opaque `__Host-` cookies (`HttpOnly`, `Secure`, `SameSite=Strict`)
   with CSRF checks, per-user single-flight token refresh, and HTTPS/mTLS
   downstream hops.
2. **Validate every token contract strictly.** Enforce
   `RequireHttpsMetadata = true`, `MapInboundClaims = false`,
   `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, tight `ClockSkew`,
   and `ValidTypes = ["at+jwt"]`. Never fall back to a trusted scheme on an
   unknown multi-IdP issuer.
3. **Prefer asymmetric possession over static secrets.** Use `private_key_jwt`
   (`azpacr == "2"`), PKCE/Device Flow for public clients, chained mTLS with
   online revocation, or DPoP with a shared distributed replay cache (never
   in-memory across pods).
4. **Fail closed on authorization and identity lookups.** Compare immutable
   `sub`/`oid` (and `tid`) claims rather than mutable names/emails, enforce
   global `FallbackPolicy`, check lockout/security-stamp state, and return
   `401` (not `302`) on API routes.
5. **Isolate keys, purposes, and secret lifetimes.** Load secrets via
   `user-secrets` (Dev), `AddKeyPerFile`, or Key Vault with
   `ManagedIdentityCredential` and `.ValidateOnStart`. Persist and encrypt
   shared Data Protection key rings, chain versioned purpose strings, and wipe
   transient raw key buffers with `CryptographicOperations.ZeroMemory`.
6. **Redact by default and block SSRF at socket connect.** Register
   `ErasingRedactor` fallback, keep `AddExtendedHttpClientLogging` `LogBody =
   false`, gate `ShowPII` and `ProblemDetails.Detail` strictly to Development,
   and validate resolved DNS IPs inside `SocketsHttpHandler.ConnectCallback`
   with `AllowAutoRedirect = false`.
7. **Defense in depth is enforced before runtime.** Pair `Url.IsLocalUrl`,
   exact CORS allowlists, `nosniff`/CSP/`HSTS`, `TrustServerCertificate=False`,
   and `EnableForHttps = false` (BREACH) with Semgrep C# YAML SAST rules and
   compile-time banned-API analysis.

## Capability Index

References are grouped numerically (`00_` baseline through `13_` diagnostics
and playbooks). Start with one file and load companions only as needed.

### Baseline, AuthN & AuthZ (`00_`--`02_`)
- [00_baseline_net8_to_net10.md](references/00_baseline_net8_to_net10.md): `.NET 8/9/10` security API matrix, OSS vs. commercial licensing table, and Native AOT notes.
- [01_authn_jwt_oidc_and_multi_idp.md](references/01_authn_jwt_oidc_and_multi_idp.md): Strict JWT Bearer (`at+jwt`), `private_key_jwt`/`azpacr == "2"`, public native/CLI PKCE and Device Flow, introspection vs. local JWT, multi-IdP `PolicyScheme`, and RFC 8693 Token Exchange.
- [02_authz_requirements_and_handlers.md](references/02_authz_requirements_and_handlers.md): Fail-closed `FallbackPolicy`, `IAuthorizationRequirementData`, resource ownership/IDOR handlers, lockout/security-stamp checks, and tenant query filtering.

### OAuth/OIDC Servers & BFF Stacks (`03_`--`04_`)
- [03_duende_dpop_and_bff.md](references/03_duende_dpop_and_bff.md): Commercial-license Duende DPoP server/client + Redis replay cache, BFF v4 with YARP, split hosts, Blazor Auto/WASM, token exchange, OpenAPI combiner, and mTLS `cnf.x5t#S256`.
- [04_openiddict_server_and_clients.md](references/04_openiddict_server_and_clients.md): Apache-2.0 OpenIddict client credentials, Auth Code + PKCE + consent, introspection vs. local JWT, YARP BFF, RFC 8693, Device Flow, Windows IWA/Negotiate, native desktop/CLI, Razor Pages, and prod cert rotation.

### PKI, Secrets & Cryptography (`05_`--`07_`)
- [05_x509_mtls_and_certificates.md](references/05_x509_mtls_and_certificates.md): `X509CertificateLoader`, `CertificateRequest` chains, Kestrel `AddCertificate`, `X-ARR-ClientCert` forwarding, gRPC mTLS, `HttpClientHandler`/`SocketsHttpHandler` mTLS, `cnf.x5t#S256`, IoT `CustomRootTrust`, and revocation hardening.
- [06_secrets_dataprotection_and_key_rings.md](references/06_secrets_dataprotection_and_key_rings.md): `user-secrets`, `AddKeyPerFile`, Azure Key Vault `PrefixKeyVaultSecretManager`, `ManagedIdentityCredential`, `IDataProtector` multi-tenancy, time-limited payloads, `PasswordHasher`/Argon2id, `ZeroMemory`, persistent encrypted key rings, custom `IXmlRepository`, and `DangerousUnprotect`.
- [07_cryptography_aead_and_cryptonet.md](references/07_cryptography_aead_and_cryptonet.md): Native `AesGcm`/`ChaCha20Poly1305`/RSA/ECDSA envelope encryption, `MLDsa` `.NET 10` feature gate, and CryptoNet wrapper patterns, comparison matrix, and hardening caveats.

### Web Hardening, Passkeys, MCP & SAST (`08_`--`09_`)
- [08_pii_redaction_passkeys_mcp_and_web_hardening.md](references/08_pii_redaction_passkeys_mcp_and_web_hardening.md): `ErasingRedactor`/`HmacRedactor`, `AddExtendedHttpClientLogging`, `.NET 10` Passkeys, MCP OAuth resource indicators, CORS/CSRF/CSP/HSTS, `Url.IsLocalUrl`, SSRF `ConnectCallback`, BREACH compression, and TLS backend strings.
- [09_semgrep_sast_rules_csharp.md](references/09_semgrep_sast_rules_csharp.md): Semgrep custom YAML SAST rules for C#/ASP.NET Core (SQLi, `BinaryFormatter`, deserialization, async deadlocks, JWT/TLS/PII rules), operators, CI/CD workflow, rule testing, and Semgrep vs. Roslyn comparison.

### Architecture, Style, Pipeline & Playbooks (`10_`--`13_`)
- [10_architecture_decisions_and_adrs.md](references/10_architecture_decisions_and_adrs.md): Socratic 8-question intake with STRIDE walkthrough, auth/token/secrets trade-off matrices, red flags, and 1-page MADR ADR + EARS requirements template.
- [11_style_rules_and_antipatterns.md](references/11_style_rules_and_antipatterns.md): 16 normative RFC 2119 security rules, positive replacements, minimal Bad-to-Good diffs, and Pass 2 verification checklist.
- [12_hardening_pipeline_checklists.md](references/12_hardening_pipeline_checklists.md): Gated 6-phase hardening and key-rotation pipeline with HITL stop-gates (`GATE-1`/`GATE-2`/`GATE-3`), retry caps, rollback protocols, and sign-off template.
- [13_diagnostics_and_playbooks.md](references/13_diagnostics_and_playbooks.md): Compiler/runtime diagnostic index (`SYSLIB0057`, `SYSLIB5006`, `ASPDEPR005`, `IDX*`, `CryptographicException`, `ChainStatus`) and six end-to-end task playbooks.

## Bundled Examples

- [examples/README.md](examples/README.md): Index of four original `.NET 8--10` feature skeletons:
  - `jwt_dpop_bff/` -- Multi-IdP fail-closed `PolicyScheme`, YARP HTTPS BFF, single-flight token store, Redis DPoP replay cache.
  - `openiddict_pkce_server/` -- Auth Code + PKCE, `GetDestinations` allowlist, RFC 8693 scope intersection + `act`, env-gated X.509 certs.
  - `aead_dataprotection_rotation/` -- Persistent encrypted Data Protection ring, versioned `AesGcm` envelope encryption, `AddKeyPerFile`, `ErasingRedactor`.
  - `mtls_x509_kestrel/` -- Kestrel mTLS, `KnownIPNetworks` + `X-ARR-ClientCert` forwarding, `X509CertificateLoader`, `CustomRootTrust`, `cnf.x5t#S256`.

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` previews).
- [ ] Licensing reviewed (Duende commercial/RPL vs. OpenIddict Apache-2.0, CryptoNet, Semgrep).
- [ ] Zero hardcoded secrets, PFX passwords, embedded native/CLI `ClientSecret`, or `?api_key=` query params.
- [ ] JWT Bearer validates `iss`, `aud`, `exp`, `RequireHttpsMetadata = true`, `MapInboundClaims = false`, and `ValidTypes = ["at+jwt"]`.
- [ ] Multi-IdP `PolicyScheme` isolates per-scheme config and routes unknown issuers to a reject scheme.
- [ ] BFF uses `__Host-` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`), CSRF checks, single-flight refresh, and HTTPS/mTLS downstream hops.
- [ ] mTLS uses `X509CertificateLoader` (`.NET 9+`), `CertificateTypes.Chained`, `X509RevocationMode.Online`, EKU, and validity checks.
- [ ] AuthZ compares immutable `sub`/`oid` (and `tid`), checks lockout state, and fails closed with `FallbackPolicy`.
- [ ] Cloud clients use `ManagedIdentityCredential` / IAM / ADC; Data Protection key rings are persisted and encrypted with identical `SetApplicationName`.
- [ ] `ErasingRedactor` fallback enabled; `LogBody = false`; `ShowPII`, `EnableSensitiveDataLogging`, and `ProblemDetails.Detail` gated strictly to Development.
- [ ] Exact CORS allowlist, `UseAntiforgery` on cookie writes, `nosniff`/CSP/`HSTS`, `Url.IsLocalUrl`, `ConnectCallback` SSRF block (`AllowAutoRedirect = false`), and `TrustServerCertificate=False`.
- [ ] Code uses `internal sealed` defaults, immutable records, explicit `CancellationToken`, `FixedTimeEquals`, and zero `null!`/`default!`/`!.`.
