# .NET Security Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `SEC001` | `ERROR` | `secrets-and-pii` | Hardcoded `ClientSecret` string literal | Move to Key Vault / secret manager / managed identity |
| `SEC002` | `ERROR` | `jwt-validation` | `RequireHttpsMetadata = false` | Enforce HTTPS metadata in staging and production |
| `SEC003` | `ERROR` | `jwt-validation` | `ValidateAudience = false` | Set explicit `ValidAudiences` per API resource |
| `SEC004` | `ERROR` | `tls-and-certificates` | `X509RevocationMode.NoCheck` | Enable `X509RevocationMode.Online` (or strict CRL/OCSP policy) |
| `SEC005` | `ERROR` | `tls-and-certificates` | `AllowAnyClientCertificate` / `DangerousAcceptAnyServerCertificateValidator` | Remove bypass; validate pinned CA chain |
| `SEC006` | `ERROR` | `unsafe-deserialization` | `BinaryFormatter` reference | Migrate to `System.Text.Json` or `MemoryPack` |
| `SEC007` | `ERROR` | `sql-injection` | Interpolated string passed to `FromSqlRaw($"...")` | Use `FromSql($"...")` or parameterized queries |
| `SEC008` | `WARN` | `weak-cryptography` | `MD5.Create` / `SHA1.Create` | Replace with `SHA256`+ or `Rfc2898DeriveBytes` / `Argon2id` |
| `SEC009` | `ERROR` | `cors-configuration` | `AllowAnyOrigin` + `AllowCredentials` | Configure exact origin allowlist |
| `SEC010` | `WARN` | `secrets-and-pii` | `IdentityModelEventSource.ShowPII = true` | Restrict strictly inside `#if DEBUG` / local dev |

## False-Positive & Suppression Notes

- Test fixtures intentionally verifying rejection of invalid certs or dev secrets should be excluded or annotated clearly before CI promotion.
- Never suppress `SEC001`--`SEC007` globally via `<NoWarn>`.
