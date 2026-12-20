# Examples

Curated, 100% original `.NET 8--10` security feature skeletons showing how the
patterns in `references/` wire together end to end. Each folder is a **focused
subset of source files** for one feature -- not a standalone compiled solution.

Read each folder alongside its paired reference. Every snippet follows
`internal sealed` defaults, immutable records (`sealed record`, `required init`),
explicit `CancellationToken` propagation, fail-closed authorization, constant-time
comparisons, and zero `null!` / `default!` / `!.` suppressions.

| Folder | Pairs With Reference | Key APIs Demonstrated |
| --- | --- | --- |
| `jwt_dpop_bff/` | `01_authn_jwt_oidc_and_multi_idp.md`, `03_duende_dpop_and_bff.md`, `08_pii_redaction_passkeys_mcp_and_web_hardening.md` | Multi-IdP fail-closed `PolicyScheme`, `__Host-` cookie (`401` on `/api`), YARP HTTPS `MapForwarder`, `X-CSRF`, single-flight `SemaphoreSlim` refresh store, Redis DPoP replay cache, `ConnectCallback` SSRF guard |
| `openiddict_pkce_server/` | `04_openiddict_server_and_clients.md`, `01_authn_jwt_oidc_and_multi_idp.md` | Apache-2.0 OpenIddict Auth Code + PKCE, Client Credentials, `GetDestinations` allowlist, RFC 8693 scope intersection + `act` claim, env-gated `X509CertificateLoader` certs |
| `aead_dataprotection_rotation/` | `06_secrets_dataprotection_and_key_rings.md`, `07_cryptography_aead_and_cryptonet.md` | Persistent encrypted Data Protection ring, `AddKeyPerFile`, narrowed `ManagedIdentityCredential`, `AesGcm` versioned envelope + `ZeroMemory`, `PasswordHasher` rehash, `ErasingRedactor` |
| `mtls_x509_kestrel/` | `05_x509_mtls_and_certificates.md`, `02_authz_requirements_and_handlers.md` | Kestrel `RequireCertificate`, `.NET 10` `KnownIPNetworks` + `X-ARR-ClientCert` forwarding, `X509CertificateLoader`, `CustomRootTrust` IoT chain, `cnf.x5t#S256`, `azpacr == "2"` |

Note: These skeletons are design templates. Re-verify pinned package versions
and `net8.0` / `net9.0` / `net10.0` compatibility inside a real host project
before deploying (do not claim compilation or runtime execution from these
files alone).
