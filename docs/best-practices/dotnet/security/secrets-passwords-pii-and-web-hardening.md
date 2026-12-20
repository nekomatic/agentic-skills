# Secrets, Passwords, PII Redaction & Web Hardening (<= .NET 10)

- **Domain**: `security`
- **Target Scope**: Secrets lifecycle, passwordless backend auth, password hashing, .NET 10 Passkeys, field encryption, log/HTTP redaction, CORS/CSRF/HSTS/CSP, Open Redirect, SSRF, and BREACH on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+`)
- **Side**: Server-side ASP.NET Core C#, Server -> Backend & C# Client
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-005/03`, `INV-005/04`, `INV-004/03`, `INV-001/04`

## 1. Context & When to Apply

Apply this guide across every ASP.NET Core microservice, worker, and C# HTTP client that stores or transmits secrets, authenticates users or cloud backends, emits telemetry/logs, serves browser origins, handles user redirects, or fetches user-supplied URLs.

**Version & Licensing Notes**:
- All patterns target `.NET 8`--`.NET 10`. Identity Passkeys (`IdentityPasskeyOptions`) require `.NET 10`. Upstream `.NET 11` targets in `dotnet/extensions` are excluded.
- `dotnet/extensions` (`Microsoft.Extensions.Compliance.Redaction`, `Microsoft.Extensions.Http.Diagnostics`) is MIT-licensed; `dotnet/AspNetCore.Docs` is CC-BY-4.0 / MIT (`LICENSE-CODE`).

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | Layered Secrets (`user-secrets` Dev, `AddKeyPerFile`, Vault + `ValidateOnStart`) | Security, Ops | `AspNetCore.Docs` `configuration/index.md` (`INV-005/03` P01) |
| BP-02 | `[+]` | Passwordless Backend Auth (`ManagedIdentityCredential` / IAM / ADC) | Security (Zero Static Secrets), Ops | `INV-005/03` P02 |
| BP-03 | `[+]` | `PasswordHasher<TUser>` + `FixedTimeEquals` + `.NET 10` Passkeys | Security (Anti-Phishing/Timing) | `AspNetCore.Docs` `passkeys/index.md` (`INV-005/03` P03/P04) |
| BP-04 | `[+]` | Purpose-Scoped `IDataProtector` & `ITimeLimitedDataProtector` | Security, Correctness | `INV-005/03` P05 |
| BP-05 | `[+]` | `ErasingRedactor` Fallback & `AddExtendedHttpClientLogging` (`LogBody = false`) | Security (PII), Performance | `dotnet/extensions` `HmacRedactor.cs`, `LoggingOptions.cs` (`INV-005/03` P06/P07) |
| BP-06 | `[+]` | Exact CORS Allowlist, `UseAntiforgery`, Security Headers & HTTPS-Only API | Security (OWASP A05/CSRF) | `AspNetCore.Docs` `cors`, `anti-request-forgery`, `enforcing-ssl` (`INV-005/04` P07) |
| BP-07 | `[+]` | `Url.IsLocalUrl` & `SocketsHttpHandler.ConnectCallback` SSRF IP-Block | Security (Open Redirect / SSRF) | `AspNetCore.Docs` `preventing-open-redirects.md` (`INV-005/04` P08, `INV-004/03` P09) |
| CP-01 | `[ ]` | `HmacRedactor` Pseudonymization (High-Entropy IDs Only) | Security vs. Correlation Utility | `dotnet/extensions` `HmacRedactor.cs` (`INV-005/03` P06) |
| CP-02 | `[ ]` | `CryptographicOperations.ZeroMemory` on Transient Buffers | Security (GC Caveat) vs. HSM | `INV-005/03` P08 |
| CP-03 | `[ ]` | `EnableForHttps = true` Response Compression (BREACH Trade-Off) | Cost/Bandwidth vs. Side-Channel | `AspNetCore.Docs` `response-compression.md` (`INV-005/04` P02) |
| AP-01 | `[-]` | Secrets in Git, URLs/Query Strings, or Unnarrowed `DefaultAzureCredential` | Security (Leak / Wrong Identity) | `INV-005/03` P02/P10 |
| AP-02 | `[-]` | `ShowPII = true`, `EnableSensitiveDataLogging` & Raw `ProblemDetails.Detail` | Security (CWE-209 / CWE-532) | `AspNetCoreCertificates`, `INV-005/03` P09, `INV-001/04` P03 |
| AP-03 | `[-]` | `TrustServerCertificate=True`, `AllowAnyServerCert` & Plaintext Backends | Security (MITM Downgrade) | `INV-005/03` P10 |
| AP-04 | `[-]` | `AllowAnyOrigin` + `AllowCredentials`, `SetIsOriginAllowed(_ => true)` & Missing `nosniff`/CSP | Security (CORS Theft / Clickjack) | `INV-005/04` P07 |
| AP-05 | `[-]` | Naive Pre-Check SSRF, `AllowAutoRedirect = true` & `HmacRedactor` on Low-Entropy PII | Security (DNS Rebind / Brute-Force) | `INV-005/03` P06, `INV-005/04` P08, `INV-004/03` P09 |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: Layered Secrets (`user-secrets` Dev, `AddKeyPerFile`, Vault + `ValidateOnStart`)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `IOptionsMonitor<T>` propagates rotated secrets safely to singleton services without restart races; `ValidateOnStart()` catches missing keys immediately at boot.
  2. *Security*: Keeps zero static secrets in Git history or `appsettings.json`; `user-secrets` runs only in `Development`.
  3. *Performance & Memory*: Bounded vault reload intervals avoid throttling across large pod fleets.
  4. *Maintainability & AOT*: Pairs cleanly with `EnableConfigurationBindingGenerator` for Native AOT apps.
  5. *Ops, Licensing & Cost*: First-party configuration providers (`AddKeyPerFile` is built-in MIT); trims trailing `\n` from mounted CSI secret files.
- **Why Not Alternatives**: Environment variables appear in `/proc/<pid>/environ` and crash dumps and require restarts to rotate. Hardcoded defaults silently ship insecure fallbacks to production.

```csharp
var secretsDir = builder.Configuration["Secrets:Dir"] ?? "/run/secrets";
if (Directory.Exists(secretsDir))
{
    builder.Configuration.AddKeyPerFile(secretsDir, optional: true, reloadOnChange: true);
}

builder.Services.AddOptions<ExternalApiOptions>()
    .Bind(builder.Configuration.GetSection("ExternalApi"))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey), "ExternalApi:ApiKey is required.")
    .ValidateOnStart();
```

### BP-02: Passwordless Backend Auth (`ManagedIdentityCredential` / IAM / ADC)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Platform SDKs automatically refresh short-lived OAuth tokens in the background.
  2. *Security*: Eliminates static database, Redis, Service Bus, SQS, and Key Vault passwords entirely. Narrowing production to `ManagedIdentityCredential` prevents `DefaultAzureCredential` from probing unexpected dev/CLI credential chains.
  3. *Performance & Memory*: Faster startup in production than probing the entire `DefaultAzureCredential` chain.
  4. *Maintainability & AOT*: Consistent pattern across Azure (Managed Identity), AWS (IAM Task/IRSA Roles), and GCP (Workload Identity / ADC).
  5. *Ops, Licensing & Cost*: Zero secret-rotation outages or vault-read billing for DB/broker auth.
- **Why Not Alternatives**: Static connection-string passwords leak through configs, tickets, and logs and force coordinated downtime or dual-key gymnastics on rotation.

```csharp
TokenCredential credential = builder.Environment.IsDevelopment()
    ? new DefaultAzureCredential()
    : new ManagedIdentityCredential(builder.Configuration["ManagedIdentity:ClientId"]);

var endpoint = builder.Configuration["Storage:BlobServiceUri"]
    ?? throw new InvalidOperationException("Storage:BlobServiceUri is required.");

builder.Services.AddSingleton(_ => new BlobServiceClient(new Uri(endpoint), credential));
```

### BP-03: `PasswordHasher<TUser>` + `FixedTimeEquals` + `.NET 10` Passkeys

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `PasswordHasher<TUser>` handles per-password random salts and transparent algorithm upgrades via `SuccessRehashNeeded`; `CryptographicOperations.FixedTimeEquals` handles equal-length byte spans deterministically.
  2. *Security*: PBKDF2-HMAC-SHA512 resists rainbow tables and brute force; `FixedTimeEquals` eliminates byte-at-a-time timing attacks on API keys/HMAC webhooks. `.NET 10` Identity Passkeys store only public keys, defeating credential stuffing and phishing when `ServerDomain` and `ValidateOrigin` are pinned.
  3. *Performance & Memory*: Span-based `FixedTimeEquals` runs with zero heap allocations.
  4. *Maintainability & AOT*: Built into ASP.NET Core Identity and BCL (`System.Security.Cryptography`).
  5. *Ops, Licensing & Cost*: Remember Passkeys are a primary factor (provide recovery codes / monitor `IsBackedUp`) and do not validate attestation statements by default (`passkeys/index.md` L52-L59).
- **Why Not Alternatives**: `string.Equals` / `==` short-circuit on mismatch (timing attack). Unsalted SHA-256 or reversible encryption exposes passwords on breach.

```csharp
builder.Services.Configure<IdentityPasskeyOptions>(options =>
{
    options.ServerDomain = "example.com";
    options.ChallengeSize = 64;
    options.ValidateOrigin = ctx =>
        ValueTask.FromResult(string.Equals(ctx.Origin, "https://app.example.com", StringComparison.OrdinalIgnoreCase));
});

static bool SecureEquals(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
    expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
```

### BP-04: Purpose-Scoped `IDataProtector` & `ITimeLimitedDataProtector`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Authenticated encryption (AES-256-CBC + HMACSHA256) with built-in key rotation; `CryptographicException` cleanly flags expired or tampered payloads.
  2. *Security*: Versioned distinct purpose strings (`"Feature.Purpose.v1"`) stop ciphertext minted in one subsystem from being replayed into another; `ToTimeLimitedDataProtector()` caps token lifetime.
  3. *Performance & Memory*: Fast managed crypto reusing cached key rings.
  4. *Maintainability & AOT*: Standard ASP.NET Core API without hand-rolled IV/HMAC plumbing.
  5. *Ops, Licensing & Cost*: Persist and encrypt the key ring (`PersistKeysTo...` + `ProtectKeysWith...`) across multi-node clusters. For multi-year database PII requiring compliance rotation, use KMS envelope encryption instead.
- **Why Not Alternatives**: Hand-rolled AES without authentication (CBC padding oracle) or reusing a single protector across features enables cross-context replay.

```csharp
public sealed class ResetLinkProtector(IDataProtectionProvider provider)
{
    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("Auth.PasswordReset.v1").ToTimeLimitedDataProtector();

    public string Protect(string userId) => _protector.Protect(userId, TimeSpan.FromMinutes(20));

    public bool TryUnprotect(string token, out string? userId)
    {
        try { userId = _protector.Unprotect(token); return true; }
        catch (CryptographicException) { userId = null; return false; }
    }
}
```

### BP-05: `ErasingRedactor` Fallback & `AddExtendedHttpClientLogging` (`LogBody = false`)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Compile-time `[LoggerMessage]` + `DataClassification` ensures sensitive parameters cannot silently bypass redaction pipelines.
  2. *Security*: `SetFallbackRedactor<ErasingRedactor>()` fails closed on unknown sensitive classifications. `AddExtendedHttpClientLogging` uses allowlist-only `RequestHeadersDataClasses` / `RequestQueryParametersDataClasses` (empty by default), `HttpRouteParameterRedactionMode.Strict`, and `LogBody = false` (`LoggingOptions.cs` L25/L62, `INV-005/03` P07).
  3. *Performance & Memory*: `stackalloc` + `SkipLocalsInit` span redaction and 32 KB default body cap stay off the LOH (`< 85 KB`).
  4. *Maintainability & AOT*: MIT first-party `dotnet/extensions` packages (`net8.0--net10.0`).
  5. *Ops, Licensing & Cost*: Prevents costly compliance incidents (GDPR/PCI/HIPAA) from PII dumped into log aggregators.
- **Why Not Alternatives**: Regex post-hoc scrubbing in log forwarders is fragile, CPU-heavy, and misses novel formats. Default `HttpClient` logging can expose raw query strings or headers.

```csharp
builder.Logging.EnableRedaction();
builder.Services.AddRedaction(r => r.SetFallbackRedactor<ErasingRedactor>());

builder.Services.AddHttpClient("Partner")
    .AddExtendedHttpClientLogging(options =>
    {
        options.LogBody = false;
        options.RouteParameterRedactionMode = HttpRouteParameterRedactionMode.Strict;
        options.RequestHeadersDataClasses.Clear(); // Never classify Authorization/Cookie/X-Api-Key as None!
    });
```

### BP-06: Exact CORS Allowlist, `UseAntiforgery`, Security Headers & HTTPS-Only API

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Exact origins (scheme + host + port, no trailing slash) match browser `Origin` headers reliably. Listening on HTTPS only for pure APIs avoids `307` redirects breaking CORS preflight (`enforcing-ssl.md` L27-L48).
  2. *Security*: Defends against cross-origin data theft, CSRF (`.UseAntiforgery()` on cookie endpoints), clickjacking (`frame-ancestors 'none'`), and MIME sniffing (`nosniff`).
  3. *Performance & Memory*: Tiny header middleware adds negligible latency; no redirect round-trips on APIs.
  4. *Maintainability & AOT*: Load allowed origins per environment from configuration.
  5. *Ops, Licensing & Cost*: Built-in ASP.NET Core security features; note CORS relaxes SOP and is **never** an authentication control.
- **Why Not Alternatives**: `AllowAnyOrigin()` fails with credentials and invites overly broad cross-origin access; `UseHttpsRedirection` on pure APIs exposes first-request credentials over plaintext before redirecting.

```csharp
builder.Services.AddCors(o => o.AddPolicy("Spa", p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .WithHeaders("Content-Type", "Authorization", "X-CSRF-TOKEN")
    .AllowCredentials()));

app.Use(static (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
    return next(ctx);
});
```

### BP-07: `Url.IsLocalUrl` & `SocketsHttpHandler.ConnectCallback` SSRF IP-Block

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Resolving DNS *once* inside `SocketsHttpHandler.ConnectCallback` binds the validated IP directly to the TCP socket, closing the DNS-rebinding TOCTOU window.
  2. *Security*: `Url.IsLocalUrl` blocks open redirects (`//evil.com`, `https://evil.com`). `ConnectCallback` + `AllowAutoRedirect = false` blocks SSRF into loopback, RFC 1918 subnets, IPv4-mapped IPv6 (`::ffff:169.254.169.254`), link-local cloud metadata (`169.254.169.254`), and IPv6 ULA (`fc00::/7`).
  3. *Performance & Memory*: Reuses pooled sockets cleanly via `IHttpClientFactory`.
  4. *Maintainability & AOT*: Native BCL `SocketsHttpHandler` API (`net8.0--net10.0`).
  5. *Ops, Licensing & Cost*: Defense-in-depth alongside egress firewall rules when building webhooks, avatar fetchers, or URL previews.
- **Why Not Alternatives**: Pre-checking hostnames with `Dns.GetHostAddressesAsync` before calling `HttpClient.GetAsync` allows DNS rebinding on the second lookup; allowing auto-redirects lets attacker servers `302` straight to `http://169.254.169.254`.

```csharp
builder.Services.AddHttpClient("WebhookEgress")
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectCallback = async (ctx, ct) =>
        {
            var ips = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            var safe = ips.FirstOrDefault(ip => !IsBlockedIp(ip))
                ?? throw new InvalidOperationException("Destination IP blocked by egress policy.");
            var socket = new Socket(safe.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try { await socket.ConnectAsync(safe, ctx.DnsEndPoint.Port, ct); return new NetworkStream(socket, true); }
            catch { socket.Dispose(); throw; }
        }
    });
```

### CP-01: `HmacRedactor` Pseudonymization (High-Entropy IDs Only)

- **Apply Only When**: Support/ops teams genuinely need deterministic cross-log correlation of **high-entropy** identifiers (UUIDs, random account tokens) without exposing raw IDs, using a >= 32-byte key stored in Key Vault and rotated via `KeyId`.
- **Do NOT Apply When**: Redacting passwords, bearer tokens, API keys, or **low-entropy** PII (9-digit SSNs, phone numbers, dates of birth) where leaking the HMAC key allows trivial offline brute-force reversal!
- **Why Conditional**: `HmacRedactor` (`dotnet/extensions` `HmacRedactor.cs`, `INV-005/03` P06) is *pseudonymization*, not encryption. Use `ErasingRedactor` for secrets and low-entropy sensitive fields.

```csharp
builder.Services.AddRedaction(r =>
{
    r.SetFallbackRedactor<ErasingRedactor>();
    r.SetHmacRedactor(o =>
    {
        o.Key = builder.Configuration["Redaction:HmacKeyBase64"]!; // >= 32 random bytes from Vault
        o.KeyId = 1;
    }, AppDataClassifications.OpaqueCorrelationId);
});
```

### CP-02: `CryptographicOperations.ZeroMemory` on Transient Buffers

- **Apply Only When**: Managed code temporarily handles raw symmetric key bytes or decrypted secret buffers (`byte[]`/`char[]`/`Span<byte>`) and wants JIT-safe deterministic clearing in `finally`.
- **Do NOT Apply When**: Treating it as absolute protection against memory dumps -- the .NET GC can relocate and copy unpinned arrays during compaction, leaving stale copies behind!
- **Why Conditional**: `ZeroMemory` prevents dead-store elimination (unlike `Array.Clear` on dead locals) and replaces obsolete `SecureString` (unencrypted on Linux/macOS), yet cannot eliminate GC relocation copies (`INV-005/03` P08). For high-value private keys, keep bytes strictly inside OS/HSM/KMS boundaries.

```csharp
byte[] keyCopy = new byte[rawKey.Length];
try
{
    rawKey.CopyTo(keyCopy);
    return HMACSHA256.HashData(keyCopy, data);
}
finally
{
    CryptographicOperations.ZeroMemory(keyCopy);
}
```

### CP-03: `EnableForHttps = true` Response Compression (BREACH Trade-Off)

- **Apply Only When**: Serving high-volume JSON/text APIs containing no attacker-reflected inputs alongside secrets (or delegating compression to an edge proxy/CDN with mitigations) and using `CompressionLevel.Fastest` (`INV-005/04` P02).
- **Do NOT Apply When**: Compressing HTTPS pages/responses that reflect attacker-controlled query/body text together with CSRF tokens, session IDs, or sensitive secrets, or compressing tiny `< 1 KB` / already-compressed (`png`, `zip`, `mp4`) payloads.
- **Why Conditional**: Cuts egress bandwidth 60--80% (FinOps), yet `EnableForHttps = true` enables **BREACH/CRIME** length side-channel attacks on secret-bearing dynamic responses and disables kernel zero-copy `SendFileAsync` (`response-compression.md`, `INV-005/04` P02).

```csharp
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = false; // Default safe; flip only after BREACH risk review.
    options.Providers.Add<BrotliCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: Secrets in Git, URLs/Query Strings, or Unnarrowed `DefaultAzureCredential`

- **What It Looks Like**: Passing `?api_key=...` / `?access_token=...` in URLs, committing secrets in `appsettings.json`, or leaving `DefaultAzureCredential()` unnarrowed in production hosts with local CLI tools installed.
- **Why It Is a Bad Practice**: Violates Security. URLs leak into reverse-proxy logs, browser history, `Referer` headers, and exception messages (`INV-005/03` P10). Unnarrowed `DefaultAzureCredential` slows startup and risks selecting an unexpected identity (`INV-005/03` P02).
- **Replace With**: Layered `AddKeyPerFile` / Vault + `ValidateOnStart` (BP-01), `ManagedIdentityCredential` in prod (BP-02), and credentials exclusively in `Authorization` headers.

### AP-02: `ShowPII = true`, `EnableSensitiveDataLogging` & Raw `ProblemDetails.Detail`

- **What It Looks Like**: Leaving `IdentityModelEventSource.ShowPII = true` outside Development, enabling EF Core `EnableSensitiveDataLogging()`, leaving `UseDeveloperExceptionPage()` unguarded, or returning `exception.Message` in `ProblemDetails.Detail`.
- **Why It Is a Bad Practice**: Violates Security (CWE-209 information exposure, CWE-532 secrets in logs). `AspNetCoreCertificates` enables `IdentityModelEventSource.ShowPII = true` unconditionally (`INV-001/04` P03/P04; `INV-005/03` P09). Also beware hardcoding `ASPNETCORE_ENVIRONMENT=Development` in container `Dockerfile`s.
- **Replace With**: Gate all diagnostic flags strictly behind `IsDevelopment()` and strip `ProblemDetails.Detail` in production while retaining `traceId` (BP-05; `minimal-apis-versioning-and-validation.md` BP-04).

### AP-03: `TrustServerCertificate=True`, `AllowAnyServerCert` & Plaintext Backends

- **What It Looks Like**: Using `TrustServerCertificate=True` on SQL Server, `RemoteCertificateValidationCallback = (_, _, _, _) => true` on `HttpClient`/`SslStream`, or plaintext `http://` / `ssl=false` internal DB/Redis/broker links.
- **Why It Is a Bad Practice**: Violates Security (MITM interception). A single compromised pod or network tap captures credentials and PII (`INV-005/03` P10; `INV-004/03` P10).
- **Replace With**: Enforce `Encrypt=True;TrustServerCertificate=False` (SQL), `SSL Mode=VerifyFull` (Postgres), `ssl=true` (Redis), and install private/corporate CAs cleanly into OS/container trust stores.

### AP-04: `AllowAnyOrigin` + `AllowCredentials`, `SetIsOriginAllowed(_ => true)` & Missing `nosniff`/CSP

- **What It Looks Like**: Allowing wildcard or reflect-all CORS origins with credentials, omitting `X-Content-Type-Options: nosniff` / `Content-Security-Policy` / `HSTS`, or skipping `UseAntiforgery()` on cookie-authenticated mutations.
- **Why It Is a Bad Practice**: Violates Security (cross-origin data theft, CSRF, clickjacking, MIME confusion; `INV-005/04` P07).
- **Replace With**: Configure exact per-environment CORS origins without trailing slashes, set defensive security headers, and enforce `UseAntiforgery()` on cookie endpoints (BP-06).

### AP-05: Naive Pre-Check SSRF, `AllowAutoRedirect = true` & `HmacRedactor` on Low-Entropy PII

- **What It Looks Like**: Calling `Dns.GetHostAddressesAsync` before calling `HttpClient.GetAsync` (with redirects enabled), or hashing SSNs/phone numbers with `HmacRedactor` instead of erasing them.
- **Why It Is a Bad Practice**: Violates Security. Pre-check SSRF falls to DNS rebinding and `302` redirects to `169.254.169.254` (`INV-005/04` P08, `INV-004/03` P09). `HmacRedactor` on low-entropy fields is trivially dictionary-reversed if the HMAC key leaks (`INV-005/03` P06).
- **Replace With**: Validate resolved IPs inside `SocketsHttpHandler.ConnectCallback` with `AllowAutoRedirect = false` (BP-07), and apply `ErasingRedactor` to secrets and low-entropy PII (CP-01).

## 5. Production Hardening & Review Checklist

- `[ ]` Zero static secrets in source, `appsettings.json`, Dockerfiles, or URL query strings; CSI/Vault secrets validate eagerly with `.ValidateOnStart()`.
- `[ ]` Cloud backend clients use passwordless identity (`ManagedIdentityCredential` / IAM / ADC), not static connection-string passwords.
- `[ ]` Passwords use `PasswordHasher<TUser>` (or Argon2id); API keys/HMAC signatures compare digests with `CryptographicOperations.FixedTimeEquals`.
- `[ ]` `.NET 10` Passkeys pin `ServerDomain` and `ValidateOrigin`, enforce HTTPS + HSTS, and provide account recovery flows.
- `[ ]` `IDataProtector` uses versioned purpose strings, time limits where appropriate, and encrypted persistent key rings across replicas.
- `[ ]` Logging enables `ErasingRedactor` fallback; `AddExtendedHttpClientLogging` keeps `LogBody = false` and omits `Authorization`/`Cookie`/`X-Api-Key`.
- `[ ]` `IdentityModelEventSource.ShowPII`, `EnableSensitiveDataLogging`, `UseDeveloperExceptionPage`, and `ProblemDetails.Detail` are strictly disabled outside Development.
- `[ ]` All backend hops enforce verified TLS (`TrustServerCertificate=False`, `SSL Mode=VerifyFull`, `ssl=true`) with zero `AllowAnyServerCert` overrides.
- `[ ]` CORS uses exact per-environment origins (no trailing slashes, no `SetIsOriginAllowed(_ => true)`), plus `nosniff`, `Referrer-Policy`, `CSP`, and `HSTS`.
- `[ ]` Outbound user-supplied URL fetchers block private/loopback/link-local/`169.254.169.254`/IPv4-mapped IPv6 inside `ConnectCallback` with `AllowAutoRedirect = false`.
- `[ ]` `EnableForHttps = true` compression is enabled only after verifying no BREACH exposure on secret-bearing dynamic responses.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-005` Secrets, Passwords & Sensitive Data Flow: `INV-005/03` (`03-secrets-passwords-and-sensitive-data-flow.md`)
- `INV-005` Production Gaps, Compression, CORS & SSRF: `INV-005/04` (`04-production-gaps-cost-observability-testing-and-lifecycle.md`)
- `INV-004` Forward Proxy & Corporate Proxy TLS: `INV-004/03` (`03-http-proxies-reverse-proxies-and-load-balancers.md`)
- `INV-001` `ShowPII` / Certificate Auth Counter-Evidence: `INV-001/04` (`04-multi-scheme-authz-and-signalr.md`)
