# Mutual TLS and Secure Orleans Dashboard

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/TransportLayerSecurity/TLS.Server/Program.cs`, `TLS.Client/Program.cs`, and `docs/site/src/content/docs/dashboard/snippets/secure-dashboard/Program.cs`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Silo-to-Silo and Client-to-Silo TLS (`UseTls`)](#1-silo-to-silo-and-client-to-silo-tls-usetls)
- [2. TLS Client Configuration (`UseOrleansClient` + `UseTls`)](#2-tls-client-configuration-useorleansclient--usetls)
- [3. Authenticated & Authorized Orleans Dashboard](#3-authenticated--authorized-orleans-dashboard)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Apply this reference before deploying any Orleans cluster outside a single loopback machine. Every non-dev silo/client link should be protected by mutual TLS (`UseTls`), and every dashboard endpoint must enforce HTTPS, authentication, role/policy authorization, and `HideTrace = true`.

## 1. Silo-to-Silo and Client-to-Silo TLS (`UseTls`)

`UseTls` accepts a certificate store/subject or `X509Certificate2`. In multi-silo clusters, set `sslOptions.TargetHost` appropriately in `OnAuthenticateAsClient` so certificate hostname validation succeeds without disabling verification.

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Hosting;
using Orleans.Hosting;

internal static class OrleansTlsExtensions
{
    public static void ConfigureProductionTls(
        this ISiloBuilder siloBuilder,
        IHostEnvironment environment,
        StoreName storeName,
        StoreLocation storeLocation,
        string certificateSubject,
        string targetHost)
    {
        var isDev = environment.IsDevelopment();

        siloBuilder.UseTls(
            storeName,
            certificateSubject,
            allowInvalid: isDev,
            storeLocation,
            options =>
            {
                options.OnAuthenticateAsClient = (_, sslOptions) =>
                    sslOptions.TargetHost = targetHost;

                // Strictly gate self-signed bypass to local development only.
                if (isDev)
                {
                    options.AllowAnyRemoteCertificate();
                }
            });
    }
}
```

## 2. TLS Client Configuration (`UseOrleansClient` + `UseTls`)

External clients connecting to TLS-enabled silos must also call `UseTls` with a trusted client certificate and expected server `TargetHost`.

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Hosting;
using Orleans.Hosting;

internal static class OrleansClientTlsSetup
{
    public static IHostApplicationBuilder AddSecureOrleansClient(
        this IHostApplicationBuilder builder,
        string certificateSubject,
        string targetHost)
    {
        var isDev = builder.Environment.IsDevelopment();

        builder.UseOrleansClient(clientBuilder =>
        {
            clientBuilder.UseTls(
                StoreName.My,
                certificateSubject,
                allowInvalid: isDev,
                StoreLocation.CurrentUser,
                options =>
                {
                    options.OnAuthenticateAsClient = (_, sslOptions) =>
                        sslOptions.TargetHost = targetHost;

                    if (isDev)
                    {
                        options.AllowAnyRemoteCertificate();
                    }
                });
        });

        return builder;
    }
}
```

## 3. Authenticated & Authorized Orleans Dashboard

Never call `MapOrleansDashboard("/dashboard")` without `.RequireAuthorization(...)`. Set `HideTrace = true` in production so live trace logs (which may contain PII or tokens) are never streamed to the browser.

```csharp
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orleans.Dashboard;
using Orleans.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("DashboardOperators", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("OrleansOperator");
    });
});

builder.UseOrleans(siloBuilder =>
{
    siloBuilder
        .AddDashboard(options =>
        {
            options.HideTrace = true;
            options.CounterUpdateIntervalMs = 2_000;
            options.HistoryLength = 100;
        });
});

var app = builder.Build();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapOrleansDashboard("/dashboard")
    .RequireAuthorization("DashboardOperators");

await app.RunAsync();
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Unencrypted cluster traffic, AllowAnyRemoteCertificate unconditionally, anonymous dashboard with live traces.
siloBuilder.UseTls(cert, opts => opts.AllowAnyRemoteCertificate()); // Disables TLS auth in production!
siloBuilder.AddDashboard(opts => opts.HideTrace = false); // Exposes trace stream!
app.MapOrleansDashboard("/dashboard"); // Publicly readable cluster topology & grain methods!

// GOOD: Validated mutual TLS, HideTrace = true, HTTPS + role-gated authorization policy.
siloBuilder.UseTls(cert, opts =>
    opts.OnAuthenticateAsClient = (_, ssl) => ssl.TargetHost = expectedHost);
siloBuilder.AddDashboard(opts => opts.HideTrace = true);
app.MapOrleansDashboard("/dashboard").RequireAuthorization("DashboardOperators");
```

## Checklist

- [ ] `UseTls` is enabled on both silos and external clients in staging and production.
- [ ] `allowInvalid: true` and `options.AllowAnyRemoteCertificate` are unreachable outside `Development`.
- [ ] `OnAuthenticateAsClient` sets `TargetHost` matching the peer certificate SAN/CN.
- [ ] `MapOrleansDashboard` is gated by `.RequireAuthorization("<OperatorPolicy>")` over HTTPS.
- [ ] `HideTrace = true` is set in production dashboard options (and prefer internal/VPN ingress).
