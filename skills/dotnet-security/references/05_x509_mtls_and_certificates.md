# 05. X.509 Certificates & Mutual TLS (mTLS) (.NET 8--10)

## Contents

- [1. Safe Loading with `X509CertificateLoader` & Chain Creation](#1-safe-loading-with-x509certificateloader--chain-creation)
- [2. Kestrel mTLS & `CertificateAuthenticationEvents`](#2-kestrel-mtls--certificateauthenticationevents)
- [3. Reverse-Proxy Forwarding (`X-ARR-ClientCert`)](#3-reverse-proxy-forwarding-x-arr-clientcert)
- [4. gRPC mTLS Server & Client](#4-grpc-mtls-server--client)
- [5. Outbound `HttpClient`, `cnf.x5t#S256` & MSAL `azpacr`](#5-outbound-httpclient-cnfx5ts256--msal-azpacr)
- [6. Signing Certificates & IoT Device Chain Verification](#6-signing-certificates--iot-device-chain-verification)
- [7. Revocation, Pinning & Hardening Diffs](#7-revocation-pinning--hardening-diffs)

## 1. Safe Loading with `X509CertificateLoader` & Chain Creation

On `.NET 9+`, `new X509Certificate2(byte[])` and `(path, password)` trigger
`SYSLIB0057`. Use `X509CertificateLoader.LoadPkcs12FromFile` / `LoadCertificate`
with passwords from a secret store or environment variable and
`X509KeyStorageFlags.EphemeralKeySet` on Linux containers.

```csharp
internal static class CertLoader
{
    public static X509Certificate2 LoadPfxFromEnv(string path, string passwordEnvVar)
    {
        var password = Environment.GetEnvironmentVariable(passwordEnvVar)
            ?? throw new InvalidOperationException($"Missing env var: {passwordEnvVar}");

#if NET9_0_OR_GREATER
        return X509CertificateLoader.LoadPkcs12FromFile(
            path,
            password,
            X509KeyStorageFlags.EphemeralKeySet);
#else
        return new X509Certificate2(path, password, X509KeyStorageFlags.EphemeralKeySet);
#endif
    }

    public static X509Certificate2 LoadFromStore(
        string thumbprint,
        StoreLocation location = StoreLocation.CurrentUser)
    {
        using var store = new X509Store(StoreName.My, location);
        store.Open(OpenFlags.ReadOnly);
        var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: true);
        return found.Count > 0
            ? found[0]
            : throw new InvalidOperationException("Valid certificate not found in store.");
    }
}
```

When generating internal CA -> leaf certs via `CertificateRequest`, set
`X509BasicConstraintsExtension(false, false, 0, true)`,
`X509KeyUsageFlags.DigitalSignature`, Client Authentication EKU OID
`1.3.6.1.5.5.7.3.2` (critical), and a 16-byte CSPRNG serial number.

## 2. Kestrel mTLS & `CertificateAuthenticationEvents`

Keep `CertificateTypes.Chained`, `X509RevocationMode.Online`,
`X509RevocationFlag.ExcludeRoot`, `ValidateCertificateUse = true`, and
`ValidateValidityPeriod = true`. Validate expected issuer/SAN and a rolling
set of allowed thumbprints inside `OnCertificateValidated`.

```csharp
builder.WebHost.ConfigureKestrel(kestrel =>
    kestrel.ConfigureHttpsDefaults(https =>
        https.ClientCertificateMode = ClientCertificateMode.RequireCertificate));

builder.Services.AddAuthentication(CertificateAuthenticationDefaults.AuthenticationScheme)
    .AddCertificate(options =>
    {
        options.AllowedCertificateTypes = CertificateTypes.Chained;
        options.RevocationMode = X509RevocationMode.Online;
        options.RevocationFlag = X509RevocationFlag.ExcludeRoot;
        options.ValidateCertificateUse = true;
        options.ValidateValidityPeriod = true;
        options.Events = new CertificateAuthenticationEvents
        {
            OnCertificateValidated = ctx =>
            {
                var opts = ctx.HttpContext.RequestServices
                    .GetRequiredService<IOptionsMonitor<MtlsOptions>>().CurrentValue;
                if (!opts.AllowedIssuers.Contains(ctx.ClientCertificate.IssuerName.Name) ||
                    !opts.AllowedThumbprints.Contains(ctx.ClientCertificate.Thumbprint))
                {
                    ctx.Fail("Client certificate is not authorized.");
                    return Task.CompletedTask;
                }

                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, ctx.ClientCertificate.Thumbprint, ClaimValueTypes.String, ctx.Options.ClaimsIssuer),
                    new Claim(ClaimTypes.Name, ctx.ClientCertificate.Subject, ClaimValueTypes.String, ctx.Options.ClaimsIssuer)
                };
                ctx.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, ctx.Scheme.Name));
                ctx.Success();
                return Task.CompletedTask;
            }
        };
    });
```

If `/healthz` must work without a client certificate, use
`ClientCertificateMode.AllowCertificate` on Kestrel and apply
`[Authorize(AuthenticationSchemes = CertificateAuthenticationDefaults.AuthenticationScheme)]`
to every protected route.

## 3. Reverse-Proxy Forwarding (`X-ARR-ClientCert`)

Trust forwarded client-certificate headers **only** when direct ingress to
Kestrel is network-blocked and the reverse proxy strips/overwrites incoming
client-supplied headers. Wrap `HeaderConverter` in `try/catch` for
`FormatException` and `CryptographicException` so malformed headers fail
cleanly instead of returning `500`.

On `.NET 10`, configure `ForwardedHeadersOptions.KnownIPNetworks` (replacing
obsolete `KnownNetworks`, `ASPDEPR005`). Pipeline order is mandatory:

```csharp
app.UseForwardedHeaders();
app.UseCertificateForwarding();
app.UseAuthentication();
app.UseAuthorization();
```

Never log raw `X-ARR-ClientCert` header bytes.

## 4. gRPC mTLS Server & Client

Configure Kestrel endpoints with `HttpProtocols.Http2` and
`ClientCertificateMode.RequireCertificate`, map gRPC services with
`.RequireAuthorization()`, and configure gRPC clients using
`SocketsHttpHandler` (not legacy `HttpClientHandler`) with
`PooledConnectionLifetime` and `EnableMultipleHttp2Connections = true`.

```csharp
builder.Services.AddGrpcClient<Orders.OrdersClient>(o => o.Address = grpcUri)
    .ConfigurePrimaryHttpMessageHandler(() =>
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            EnableMultipleHttp2Connections = true
        };
        handler.SslOptions.ClientCertificates = [CertLoader.LoadFromStore(thumbprint)];
        return handler;
    });
```

Never set `RemoteCertificateValidationCallback = (_, _, _, _) => true`; install
private/internal CAs into the OS/container trust store or validate explicitly
via `X509ChainTrustMode.CustomRootTrust`.

## 5. Outbound `HttpClient`, `cnf.x5t#S256` & MSAL `azpacr`

For outbound partner mTLS HTTP calls, prefer `SocketsHttpHandler.SslOptions.ClientCertificates`
(or `HttpClientHandler` with `ClientCertificateOption.Manual`). When checking
RFC 8705 sender-constrained JWTs (`cnf.x5t#S256`), compare the base64url
SHA-256 digest of `clientCert.RawData` with
`CryptographicOperations.FixedTimeEquals`. On Entra ID v2 APIs, enforce
`azpacr == "2"` so only certificate/assertion-backed callers succeed.

## 6. Signing Certificates & IoT Device Chain Verification

Use `GetECDsaPrivateKey()` / `GetECDsaPublicKey()` with `HashAlgorithmName.SHA256`
for detached signatures. For private IoT CA hierarchies (root + intermediate +
leaf), build an explicit `X509Chain` with `CustomRootTrust`, `ExtraStore`
intermediates, online revocation (`ExcludeRoot`), and ClientAuth EKU
`1.3.6.1.5.5.7.3.2`.

```csharp
public static bool VerifyDeviceChain(
    X509Certificate2 deviceLeaf,
    X509Certificate2 rootCa,
    X509Certificate2Collection intermediates)
{
    using var chain = new X509Chain();
    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
    chain.ChainPolicy.CustomTrustStore.Add(rootCa);
    chain.ChainPolicy.ExtraStore.AddRange(intermediates);
    chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
    chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
    chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.2"));
    return chain.Build(deviceLeaf);
}
```

## 7. Revocation, Pinning & Hardening Diffs

```diff
- var cert = new X509Certificate2("service.pfx", "1234");
- https.AllowAnyClientCertificate();
- options.RevocationMode = X509RevocationMode.NoCheck;
- if (cert.Thumbprint != "A1B2C3...") { ctx.Fail("Bad cert"); }
+ var cert = CertLoader.LoadPfxFromEnv(path, "SERVICE_CERT_PASSWORD");
+ options.AllowedCertificateTypes = CertificateTypes.Chained;
+ options.RevocationMode = X509RevocationMode.Online;
+ options.RevocationFlag = X509RevocationFlag.ExcludeRoot;
+ if (!opts.AllowedThumbprints.Contains(cert.Thumbprint)) { ctx.Fail("Untrusted cert"); }
```

- `[ ]` Zero hardcoded PFX passwords, `RevocationMode.NoCheck`, or `AllowAnyClientCertificate`.
- `[ ]` Support two concurrent active thumbprints/issuers during rotation windows.
- `[ ]` Alert on leaf and intermediate CA expirations within 30 days.
- `[ ]` Log safe metadata only (subject, issuer, serial, expiry, `ChainStatus` codes) -- never private key bytes or raw cert headers.
