# NATS TLS-First, mTLS, NKeys & Authentication

## Contents

- [When to Apply](#when-to-apply)
- [1. TLS-First (TlsMode.Implicit) & Verified CA / mTLS](#1-tls-first-tlsmodeimplicit--verified-ca--mtls)
- [2. NKeys, JWT Creds Files & Dynamic AuthCredCallback](#2-nkeys-jwt-creds-files--dynamic-authcredcallback)
- [3. TlsMode Behavior Matrix](#3-tlsmode-behavior-matrix)
- [4. Hardening Diff: InsecureSkipVerify & Opportunistic Plaintext](#4-hardening-diff-insecureskipverify--opportunistic-plaintext)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference whenever connecting `nats.net.v2` to production NATS clusters over untrusted networks, configuring NATS Server `handshake_first: true` (TLS-First), presenting mTLS client certificates, or authenticating via NKeys, decentralized JWT `.creds` files, or rotating credential callbacks.

## 1. TLS-First (TlsMode.Implicit) & Verified CA / mTLS

When NATS Server is configured with `handshake_first: true`, set `TlsOpts.Mode = TlsMode.Implicit` so the TLS handshake executes before the server sends `INFO`. Supply `CaFile` for private CAs and either `CertFile`+`KeyFile` (PEM) or `CertBundleFile` (PKCS#12) for mTLS.

```csharp
using NATS.Client.Core;

var tlsOpts = new NatsTlsOpts
{
    Mode = TlsMode.Implicit, // use TlsMode.Require for standard NATS TLS upgrade
    CaFile = builder.Configuration["Nats:Tls:CaFile"],
    CertFile = builder.Configuration["Nats:Tls:CertFile"],
    KeyFile = builder.Configuration["Nats:Tls:KeyFile"],
    KeyFilePassword = builder.Configuration["Nats:Tls:KeyFilePassword"],
    InsecureSkipVerify = false,
};

var opts = NatsOpts.Default with
{
    Url = builder.Configuration["Nats:Url"] ?? "tls://nats.internal:4222",
    TlsOpts = tlsOpts,
};

await using var nats = new NatsConnection(opts);
await nats.ConnectAsync();
```

Note: `CertFile`/`KeyFile` are mutually exclusive with `CertBundleFile`; `NatsTlsOpts` throws `ArgumentException` if both are set or if only one of `CertFile`/`KeyFile` is provided.

## 2. NKeys, JWT Creds Files & Dynamic AuthCredCallback

Prefer `.creds` files or NKeys over static username/password pairs. For short-lived/rotated tokens or vault-backed credentials that must refresh on reconnect, use `AuthCredCallback` (returning `NatsAuthCred` -- never return `default`).

```csharp
using NATS.Client.Core;

// Option A: Mounted decentralized JWT .creds file (recommended for K8s/containers)
var credsOpts = NatsOpts.Default with
{
    Url = "tls://nats.internal:4222",
    TlsOpts = new NatsTlsOpts { Mode = TlsMode.Require },
    AuthOpts = new NatsAuthOpts
    {
        CredsFile = "/var/run/secrets/nats/service.creds",
    },
};

// Option B: Dynamic credential callback (invoked on connect & reconnect)
var dynamicAuthOpts = NatsOpts.Default with
{
    Url = "tls://nats.internal:4222",
    TlsOpts = new NatsTlsOpts { Mode = TlsMode.Require },
    AuthOpts = new NatsAuthOpts
    {
        AuthCredCallback = async (uri, ct) =>
        {
            var (jwt, seed) = await secretProvider.GetNatsJwtAndSeedAsync(uri, ct);
            return NatsAuthCred.FromJwt(jwt, seed);
        },
    },
};
```

## 3. TlsMode Behavior Matrix

| `TlsMode` | Behavior | Production Safe? |
| --- | --- | --- |
| `TlsMode.Require` | Fails connection if server does not upgrade to TLS | `[+]` Yes |
| `TlsMode.Implicit` | Immediate TLS handshake before `INFO` (`handshake_first: true`) | `[+]` Yes |
| `TlsMode.Auto` | Upgrades only when certs/`tls://`/`wss://` present; otherwise `Prefer` | `[ ]` Only with `tls://`/`wss://` URLs |
| `TlsMode.Prefer` | Opportunistic; may stay plaintext based on unencrypted `INFO` | `[-]` No |
| `TlsMode.Disable` | Never attempts TLS (only valid behind a trusted TLS-terminating proxy) | `[-]` Proxy-only |

## 4. Hardening Diff: InsecureSkipVerify & Opportunistic Plaintext

```csharp
// [-] BAD: disables server certificate validation (MITM vulnerable) + allows plaintext fallback
var badOpts = NatsOpts.Default with
{
    Url = "nats://nats.prod.internal:4222",
    TlsOpts = new NatsTlsOpts { Mode = TlsMode.Implicit, InsecureSkipVerify = true },
    AuthOpts = new NatsAuthOpts { Username = "admin", Password = "hardcoded-password" },
};

// [+] GOOD: verified CA, explicit tls:// + TlsMode.Implicit/Require, mounted .creds or AuthCredCallback
var goodOpts = NatsOpts.Default with
{
    Url = "tls://nats.prod.internal:4222",
    TlsOpts = new NatsTlsOpts
    {
        Mode = TlsMode.Implicit,
        CaFile = "/etc/ssl/certs/internal-ca.pem",
        InsecureSkipVerify = false,
    },
    AuthOpts = new NatsAuthOpts { CredsFile = "/var/run/secrets/nats/orders.creds" },
};
```

## Checklist & Source Attribution

- [+] Never ship `InsecureSkipVerify = true` outside throwaway local dev experiments.
- [+] Use `TlsMode.Require` or `TlsMode.Implicit` explicitly (never rely on `Prefer` on untrusted networks).
- [+] Never return `default` from `NatsAuthOpts.AuthCredCallback`.
- [+] Note that `NatsTlsOpts` options are ignored on WebSocket (`ws://` / `wss://`) transports; rely on OS/browser trust stores and `wss://`.
- [+] Scope NATS account permissions/subjects per service (least-privilege publish/subscribe allowlists).
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.TlsFirst/Program.cs`, `src/NATS.Client.Core/NatsTlsOpts.cs`, `src/NATS.Client.Core/NatsAuthOpts.cs`.
