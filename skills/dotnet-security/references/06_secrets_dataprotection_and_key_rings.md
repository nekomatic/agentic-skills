# 06. Secrets, Data Protection & Key Rings (.NET 8--10)

## Contents

- [1. Layered Secrets (`user-secrets` & `AddKeyPerFile`)](#1-layered-secrets-user-secrets--addkeyperfile)
- [2. Azure Key Vault & Passwordless Identity](#2-azure-key-vault--passwordless-identity)
- [3. `IDataProtector` Purpose Chaining & Multi-Tenancy](#3-idataprotector-purpose-chaining--multi-tenancy)
- [4. Time-Limited Payloads, `PasswordHasher`, Argon2id & `ZeroMemory`](#4-time-limited-payloads-passwordhasher-argon2id--zeromemory)
- [5. Key Ring Persistence & Encryption at Rest](#5-key-ring-persistence--encryption-at-rest)
- [6. Non-DI `DataProtectionProvider` & Custom `IXmlRepository`](#6-non-di-dataprotectionprovider--custom-ixmlrepository)
- [7. `DangerousUnprotect` & Legacy `MachineKey` Rules](#7-dangerousunprotect--legacy-machinekey-rules)

## 1. Layered Secrets (`user-secrets` & `AddKeyPerFile`)

Use `dotnet user-secrets` exclusively in local Development. In Linux/Kubernetes
containers, read mounted CSI/Docker secret volumes via `AddKeyPerFile` (avoids
leaking secrets in `/proc/<pid>/environ` and trims trailing `\n`). Validate
required options at boot with `.ValidateOnStart()`, and bind rotatable values
via `IOptionsMonitor<T>`.

```csharp
internal sealed record ExternalApiOptions
{
    public const string SectionName = "ExternalApi";
    public required string BaseUrl { get; init; }
    public required string ApiKey { get; init; }
}

var secretsDir = builder.Configuration["Secrets:Dir"] ?? "/run/secrets";
if (Directory.Exists(secretsDir))
{
    builder.Configuration.AddKeyPerFile(options =>
    {
        options.FileProvider = new PhysicalFileProvider(secretsDir);
        options.Optional = true;
        options.ReloadOnChange = true;
        options.SectionDelimiter = "--";
        options.IgnoreCondition = fileName => fileName.StartsWith('.');
    });
}

builder.Services.AddOptions<ExternalApiOptions>()
    .BindConfiguration(ExternalApiOptions.SectionName)
    .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey), "ExternalApi:ApiKey is required.")
    .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _), "Invalid BaseUrl.")
    .ValidateOnStart();
```

## 2. Azure Key Vault & Passwordless Identity

Eliminate static connection-string passwords for SQL, Redis, Blob, and message
brokers using `ManagedIdentityCredential` (or AWS IAM Task/IRSA Roles, GCP
Workload Identity/ADC). Narrow production hosts away from unnarrowed
`DefaultAzureCredential` so startup does not probe unintended local/CLI
credentials.

```csharp
TokenCredential credential = builder.Environment.IsDevelopment()
    ? new DefaultAzureCredential(new DefaultAzureCredentialOptions
    {
        ExcludeInteractiveBrowserCredential = true
    })
    : new ManagedIdentityCredential(builder.Configuration["ManagedIdentity:ClientId"]);

if (!builder.Environment.IsDevelopment())
{
    var vaultUriText = builder.Configuration["KeyVault:Uri"]
        ?? throw new InvalidOperationException("KeyVault:Uri is required.");

    builder.Configuration.AddAzureKeyVault(
        new Uri(vaultUriText),
        credential,
        new AzureKeyVaultConfigurationOptions
        {
            Manager = new PrefixKeyVaultSecretManager("OrdersService"),
            ReloadInterval = TimeSpan.FromMinutes(15)
        });
}

internal sealed class PrefixKeyVaultSecretManager(string prefix) : KeyVaultSecretManager
{
    private readonly string _prefix = $"{prefix}-";

    public override bool Load(SecretProperties secret) =>
        secret.Enabled == true &&
        secret.Name.StartsWith(_prefix, StringComparison.OrdinalIgnoreCase);

    public override string GetKey(KeyVaultSecret secret) =>
        secret.Name[_prefix.Length..].Replace("--", ConfigurationPath.KeyDelimiter);
}
```

Grant least-privilege RBAC (`Key Vault Secrets User`) and scope secrets by
service prefix so one microservice does not load another service's secrets.

## 3. `IDataProtector` Purpose Chaining & Multi-Tenancy

Each distinct purpose chain derives an independent encryption/MAC subkey via
SP800-108 counter-mode KDF. Include feature, version, and authenticated
`tenantId` (never untrusted body text) so Tenant A ciphertexts cannot decrypt
under Tenant B.

```csharp
internal sealed class TenantInviteProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _root = provider.CreateProtector("App.Invites", "v1");

    public string Protect(string tenantId, string rawPayload) =>
        _root.CreateProtector($"tenant:{tenantId}").Protect(rawPayload);

    public bool TryUnprotect(string tenantId, string protectedPayload, out string? plaintext)
    {
        try
        {
            plaintext = _root.CreateProtector($"tenant:{tenantId}").Unprotect(protectedPayload);
            return true;
        }
        catch (CryptographicException)
        {
            plaintext = null;
            return false;
        }
    }
}
```

## 4. Time-Limited Payloads, `PasswordHasher`, Argon2id & `ZeroMemory`

- **Expiring links**: call `.ToTimeLimitedDataProtector()` with explicit TTL
  (for example, 20 minutes) and catch `CryptographicException` cleanly.
- **Passwords**: use `PasswordHasher<TUser>` (salted PBKDF2-HMAC-SHA512 on
  `.NET 8--10`) and rehash transparently when `VerifyHashedPassword` returns
  `PasswordVerificationResult.SuccessRehashNeeded`. For greenfield
  high-security apps, memory-hard **Argon2id** (via an audited library, never
  hand-rolled) is preferred.
- **Constant-time equality**: compare API keys, webhook HMAC signatures, and
  nonces using `CryptographicOperations.FixedTimeEquals` on
  `ReadOnlySpan<byte>` (never `==` or `string.Equals`).
- **`ZeroMemory` caveat**: call `CryptographicOperations.ZeroMemory(buf)` in
  `finally` blocks (prevents JIT dead-store elimination; avoid obsolete
  `SecureString`). Because the .NET GC may relocate unpinned managed arrays
  during compaction, `ZeroMemory` reduces exposure rather than guaranteeing
  absolute dump immunity -- keep long-term private keys in HSM/KMS boundaries.

## 5. Key Ring Persistence & Encryption at Rest

Every multi-replica or containerized ASP.NET Core host sharing auth cookies,
antiforgery tokens, or `IDataProtector` payloads **must** configure an
identical `SetApplicationName(...)`, a shared durable store, and encryption at
rest.

| Option | Multi-Replica Safe | Encryption at Rest | Best Fit |
| --- | --- | --- | --- |
| `PersistKeysToAzureBlobStorage` + `ProtectKeysWithAzureKeyVault` | `[+]` Yes | `[+]` Managed KMS | Azure App Service / AKS |
| `PersistKeysToStackExchangeRedis` + `ProtectKeysWithCertificate` | `[+]` Yes | `[+]` Cert / KMS | Kubernetes + Redis |
| `PersistKeysToFileSystem` (local disk) | `[-]` No | `[-]` Unencrypted | Single-node dev only |
| `UseEphemeralDataProtectionProvider` | `[-]` No | `[ ]` Memory only | Unit tests only |

For multi-year PII stored in databases, prefer KMS envelope encryption (see
[07_cryptography_aead_and_cryptonet.md](07_cryptography_aead_and_cryptonet.md))
over rotating 90-day cookie Data Protection rings.

## 6. Non-DI `DataProtectionProvider` & Custom `IXmlRepository`

Use `DataProtectionProvider.Create(keyDir, cfg => ...)` in standalone CLI
tools or workers (pair with `ProtectKeysWithDpapi()` on Windows). If storing
keys in a custom database via `IXmlRepository`, **always** pair it with
`ProtectKeysWithCertificate` or `ProtectKeysWithAzureKeyVault` (`IXmlEncryptor`)
so XML key material is never persisted in plaintext.

## 7. `DangerousUnprotect` & Legacy `MachineKey` Rules

- **Never** call `((IPersistedDataProtector)protector).DangerousUnprotect(...)`
  inside HTTP request handlers; it bypasses expiration and revocation checks.
  Reserve it strictly for offline forensics or emergency recovery.
- **Never** copy legacy ASP.NET `machineKey` values into source control or
  public config. Use compatibility settings only inside a time-bounded
  migration window, then rotate onto native `.NET` key rings.
- **Never** ship secrets in URL query strings (`?api_key=`, `?access_token=`);
  they leak to proxy logs, browser history, and `Referer` headers.
