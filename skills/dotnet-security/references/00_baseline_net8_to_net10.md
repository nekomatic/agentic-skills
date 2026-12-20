# 00. .NET 8 to .NET 10 Security Baseline & Compatibility Matrix

Baseline covering `.NET 8`, `.NET 9`, and `.NET 10` security APIs, third-party
package licensing, and Native AOT considerations (post-`.NET 10` previews are
strictly excluded).

## 1. Platform Security API Matrix (.NET 8 / 9 / 10)

| Capability / API | .NET 8 | .NET 9 | .NET 10 | Notes |
| --- | --- | --- | --- | --- |
| `JsonWebTokenHandler` (`MapInboundClaims = false`) | `[+]` | `[+]` | `[+]` | Low-alloc, AOT-preferred over `JwtSecurityTokenHandler` |
| `IAuthorizationRequirementData` | `[+]` | `[+]` | `[+]` | Typed declarative authZ attributes |
| `PasswordHasher<TUser>` (PBKDF2-HMAC-SHA512) | `[+]` | `[+]` | `[+]` | Upgrade hashes on `SuccessRehashNeeded` |
| `CryptographicOperations.FixedTimeEquals` / `ZeroMemory` | `[+]` | `[+]` | `[+]` | Use `ReadOnlySpan<byte>`; note GC relocation caveat |
| `AesGcm` / `ChaCha20Poly1305` (AEAD) | `[+]` | `[+]` | `[+]` | Preferred native authenticated encryption |
| `AddRedaction` / `ErasingRedactor` / `HmacRedactor` | `[+]` | `[+]` | `[+]` | `Microsoft.Extensions.Compliance.Redaction` |
| `AddExtendedHttpClientLogging` | `[+]` | `[+]` | `[+]` | Keep `LogBody = false` and `Strict` mode |
| `AddKeyPerFile` / `IDataProtector` / `ITimeLimitedDataProtector` | `[+]` | `[+]` | `[+]` | Trim trailing `\n` on CSI mounts; encrypt rings |
| `X509CertificateLoader` (`SYSLIB0057` replacement) | `[-]` | `[+]` | `[+]` | Guard `#if NET9_0_OR_GREATER` in multi-TFM libs |
| `ForwardedHeadersOptions.KnownIPNetworks` (`ASPDEPR005`) | `[-]` | `[-]` | `[+]` | Replaces obsolete `KnownNetworks` |
| `IdentityPasskeyOptions` (WebAuthn Passkeys) | `[-]` | `[-]` | `[+]` | `IdentitySchemaVersions.Version3`; pin origin/RP ID |
| `IApiEndpointMetadata` (API `401` vs. `302`) | `[-]` | `[-]` | `[+]` | Automatic `401`/`403` for API endpoints |
| `RedirectHttpResult.IsLocalUrl` | `[-]` | `[-]` | `[+]` | Supplements MVC `Url.IsLocalUrl` |
| `MLDsa` Post-Quantum signing (`SYSLIB5006`) | `[-]` | `[-]` | `[ ]` | Experimental preview; gate on `MLDsa.IsSupported` |

## 2. Package & Licensing Matrix

| Component | Typical Packages | License | Production Constraint |
| --- | --- | --- | --- |
| ASP.NET Core / BCL Crypto | `Microsoft.AspNetCore.Authentication.*`, `DataProtection`, `System.Security.Cryptography` | MIT | Free; pin patch version matching host TFM |
| `dotnet/extensions` | `Microsoft.Extensions.Compliance.Redaction`, `Http.Diagnostics` | MIT | Free; verify exact TFM alignment |
| `Yarp.ReverseProxy` | `Yarp.ReverseProxy` | MIT | Free; OSS BFF reverse proxy backbone |
| `OpenIddict` (`5.x--6.x`) | `OpenIddict.AspNetCore`, `.Server`, `.Validation`, `.Client`, `.EntityFrameworkCore` | Apache-2.0 | Free for commercial production |
| `Duende.IdentityServer` / `Duende.BFF` | `Duende.IdentityServer`, `Duende.BFF`, `Duende.BFF.Yarp` | **Commercial** | Paid license required in prod (exemptions apply for dev/test and qualifying low-revenue orgs) |
| `Duende.AccessTokenManagement` | `Duende.AccessTokenManagement` | Apache-2.0 | Verify exact pinned NuGet license metadata |
| `DuendeSoftware/samples` | Reference patterns only | MIT | Sample code is MIT; runtime packages remain commercial |
| `CryptoNet` | `CryptoNetLib` | MIT (verify pin) | Verify maintenance status; prefer native `AesGcm` for greenfield |
| `Semgrep` | CLI (`semgrep`) / Registry rules | LGPL-2.1 (CLI) | Check license terms on third-party rule packs |

## 3. Native AOT & Trimming Notes

| Area | AOT Ready `[+]` | Conditional `[ ]` | Avoid Under AOT `[-]` |
| --- | --- | --- | --- |
| JWT / Cookie / Cert Auth | `JsonWebTokenHandler`, `AddCertificate`, `X509CertificateLoader` | `PolicyScheme` selectors (static delegates) | Legacy `JwtSecurityTokenHandler` with XML claim maps |
| Cryptography & Secrets | `AesGcm`, `RSA`, `ECDsa`, `PasswordHasher`, `ZeroMemory`, `IDataProtector` | `Azure.Identity` (verify trim warnings) | Reflection-based key-loader plugins |
| OAuth / OIDC Servers | Custom Minimal API client calls | `OpenIddict` (EF Core / MVC trim checks required) | Dynamic expression builders on token endpoints |
| Reverse Proxy BFF | YARP `IHttpForwarder` / `MapForwarder` | `LoadFromConfig` (verify RID publish) | Dynamic reflection transforms |

## 4. Compatibility & Hygiene Checklist

- `[ ]` Project `TargetFramework` is pinned strictly to `net8.0`, `net9.0`, or `net10.0`.
- `[ ]` Commercial licensing cleared before deploying `Duende.IdentityServer` or `Duende.BFF` runtime packages.
- `[ ]` `.NET 9+` (`X509CertificateLoader`) and `.NET 10+` (`KnownIPNetworks`, Passkeys, `IApiEndpointMetadata`) APIs guarded when multi-targeting.
- `[ ]` Experimental `MLDsa` (`SYSLIB5006`) gated behind `MLDsa.IsSupported` with classical `ES256`/`RS256` fallback.
- `[ ]` All concrete handlers, protectors, and options follow `internal sealed`, immutable records, explicit `CancellationToken`, and zero `null!`/`default!`/`!.`.
