# 13. Diagnostics & Common Security Playbooks (.NET 8--10)

## Contents

- [1. Diagnostic Quick Reference](#1-diagnostic-quick-reference)
- [2. Playbook A: Harden a New JWT Bearer API](#2-playbook-a-harden-a-new-jwt-bearer-api)
- [3. Playbook B: Migrate a Browser SPA to a YARP BFF](#3-playbook-b-migrate-a-browser-spa-to-a-yarp-bff)
- [4. Playbook C: Zero-Downtime Key & Certificate Rotation](#4-playbook-c-zero-downtime-key--certificate-rotation)
- [5. Playbook D: Enable Kestrel or gRPC mTLS](#5-playbook-d-enable-kestrel-or-grpc-mtls)
- [6. Playbook E: Harden Outbound Webhook / URL Fetching](#6-playbook-e-harden-outbound-webhook--url-fetching)
- [7. Playbook F: Stand Up Semgrep + Static Security Gates in CI](#7-playbook-f-stand-up-semgrep--static-security-gates-in-ci)

## 1. Diagnostic Quick Reference

| Code / Symptom | Root Cause | Fix |
| --- | --- | --- |
| `SYSLIB0057` | Obsolete `new X509Certificate2(byte[])` or `(path, password)` on `.NET 9+` | Use `X509CertificateLoader.LoadPkcs12FromFile` / `LoadCertificate` (`#if NET9_0_OR_GREATER`) |
| `SYSLIB5006` | Experimental `.NET 10` PQC API (`MLDsa`) | Gate behind `MLDsa.IsSupported` with `ES256`/`RS256` fallback |
| `ASPDEPR005` | Obsolete `ForwardedHeadersOptions.KnownNetworks` on `.NET 10` | Replace with `KnownIPNetworks` using `System.Net.IPNetwork` |
| `IDX10214` / `IDX10205` | Audience or issuer mismatch (`aud`/`iss` drift or trailing slash) | Pin exact `ValidAudience` and `ValidIssuer` per scheme; verify discovery metadata |
| `IDX10516` / `typ` error | ID token (`JWT`) sent instead of RFC 9068 access token (`at+jwt`) | Request API scope so IdP issues `at+jwt`; keep `ValidTypes = ["at+jwt"]` |
| `CryptographicException` on cookie/token unprotect | Different `SetApplicationName`, ephemeral container disk, or unshared key ring | Set identical `SetApplicationName`, persist keys to Blob/Redis, encrypt at rest |
| `use_dpop_nonce` / `invalid_dpop_proof` | Missing nonce, clock skew, or node-local replay cache | Sync NTP, use distributed Redis replay cache, allow single nonce retry |
| mTLS `ChainStatus` `RevocationStatusUnknown` | Offline container cannot reach CRL/OCSP AIA endpoint | Allow egress to CA CRL/OCSP or configure managed offline CRL distribution |
| Random SPA `401` after token expiry | Concurrent requests race rolling refresh tokens | Serialize refresh per user via `SemaphoreSlim` in server-side token store |
| CORS preflight fails with `307` | HTTP listener redirects `OPTIONS` to HTTPS | Bind pure APIs HTTPS-only (no plaintext HTTP listener in production) |
| API returns `302` HTML login page | Cookie auth redirects instead of challenging with `401` | Use `.NET 10` `IApiEndpointMetadata` or override `OnRedirectToLogin` for `/api` |
| `AuthenticationTagMismatchException` (`AesGcm`) | Tampered ciphertext, wrong key version, or mismatched AAD | Fail closed (`400`/`401`), log event without key/plaintext, verify `keyVersion` byte |

## 2. Playbook A: Harden a New JWT Bearer API

1. Read [01_authn_jwt_oidc_and_multi_idp.md](01_authn_jwt_oidc_and_multi_idp.md) and [02_authz_requirements_and_handlers.md](02_authz_requirements_and_handlers.md).
2. Enable `RequireHttpsMetadata = true`, `MapInboundClaims = false`, `ValidTypes = ["at+jwt"]`, `ClockSkew = 1 min`, and strict `iss`/`aud`/`exp`.
3. Set global fail-closed `FallbackPolicy`; enforce `azpacr == "2"` for S2S routes and owner/tenant checks (`sub`/`oid`/`tid`) on resource routes.
4. Register `ErasingRedactor` fallback, `AddExtendedHttpClientLogging` (`LogBody = false`), exact CORS, and Dev-only `ShowPII`/`Detail`.
5. Add negative integration tests (expired, wrong-`aud`, wrong-`typ`, cross-tenant IDOR).

## 3. Playbook B: Migrate a Browser SPA to a YARP BFF

1. Decide license track: Apache-2.0 OpenIddict ([04_openiddict_server_and_clients.md](04_openiddict_server_and_clients.md)) vs. commercial Duende BFF v4 ([03_duende_dpop_and_bff.md](03_duende_dpop_and_bff.md)).
2. Remove OAuth tokens from `localStorage`/`sessionStorage`/WASM state.
3. Configure opaque `__Host-` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`), `X-CSRF` header enforcement, and `401` on `/api` routes.
4. Back server-side sessions and tokens with Redis/SQL; serialize refresh per user with a single-flight lock.
5. Forward via YARP over HTTPS/mTLS, stripping inbound `Cookie` headers before attaching `Authorization: Bearer <token>`.

## 4. Playbook C: Zero-Downtime Key & Certificate Rotation

1. Clear **GATE-2** from [12_hardening_pipeline_checklists.md](12_hardening_pipeline_checklists.md).
2. Add the **new** signing cert/key alongside the active key (JWKS advertises both; Data Protection keeps old key decrypt-only; `AesGcm` envelopes stamp the new `keyVersion` byte).
3. Wait until downstream JWKS caches refresh across all replicas.
4. Promote the new key as primary signer/encryptor.
5. Retire the old key only after `max(accessTokenTtl, cookieLifetime, backupWindow)` elapses with zero auth errors.

## 5. Playbook D: Enable Kestrel or gRPC mTLS

1. Read [05_x509_mtls_and_certificates.md](05_x509_mtls_and_certificates.md).
2. Load certs via `X509CertificateLoader` (`.NET 9+`) with secret-store passwords (never hardcoded PFX passwords).
3. Set `AllowedCertificateTypes = CertificateTypes.Chained`, `X509RevocationMode.Online`, `ExcludeRoot`, `ValidateCertificateUse = true`, and `ValidateValidityPeriod = true`.
4. Validate expected issuer/SAN and a rolling allowed-thumbprint set inside `OnCertificateValidated`.
5. If behind a TLS-terminating proxy, block direct Kestrel ingress, configure `KnownIPNetworks` (`.NET 10`), strip spoofed `X-ARR-ClientCert` at the proxy, and wrap `HeaderConverter` in `try/catch`.

## 6. Playbook E: Harden Outbound Webhook / URL Fetching

1. Read Section 5 of [08_pii_redaction_passkeys_mcp_and_web_hardening.md](08_pii_redaction_passkeys_mcp_and_web_hardening.md).
2. Set `AllowAutoRedirect = false` on the named `SocketsHttpHandler`.
3. Resolve DNS and reject loopback, RFC 1918, `169.254.169.254`, CGNAT, IPv4-mapped IPv6, and IPv6 ULA **inside `ConnectCallback`**.
4. Connect directly to the validated `IPAddress` to defeat DNS-rebinding TOCTOU.
5. Test with `127.0.0.1`, `169.254.169.254`, `::ffff:169.254.169.254`, and a `302` redirect target pointing to a loopback listener.

## 7. Playbook F: Stand Up Semgrep + Static Security Gates in CI

1. Read [09_semgrep_sast_rules_csharp.md](09_semgrep_sast_rules_csharp.md).
2. Add `rules/` YAML files for SQLi, `BinaryFormatter`, unrestricted Newtonsoft deserialization, disabled JWT/TLS flags, and unguarded `ShowPII`.
3. Add positive (`// ruleid:`) and negative (`// ok:`) fixtures and run `semgrep --test ./rules/`.
4. Gate pull requests with `semgrep scan --config=p/csharp --config=./rules/ --error --json` alongside Roslyn banned-API analyzers.
5. Upload JSON reports as CI artifacts and track remediation by CWE/OWASP tags.
