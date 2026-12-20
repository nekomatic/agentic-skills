# 02. Health Probes, Graceful Shutdown & Compression (.NET 8--10)

## Decision Table

| Concern | Recommended Pattern | Do NOT Do | Why |
| --- | --- | --- | --- |
| Liveness probe | `/healthz/live` with `Predicate = _ => false` (Best Practice) | Query Postgres/Redis/brokers in liveness (Anti-Pattern) | DB blip causes kubelet to restart all healthy pods simultaneously |
| Readiness probe | `/healthz/ready` filtering `tags.Contains("ready")` with 2s timeout (Best Practice) | Return verbose stack traces, connection strings, or versions | Leaks internal topology; slow probe blocks traffic shedding |
| Graceful shutdown | `HostOptions.ShutdownTimeout` + K8s `preStop` sleep (Best Practice) | Default hard-kill on `SIGTERM` (Anti-Pattern) | Drops active HTTP/gRPC requests and causes rollout `502`/`503` spikes |
| HTTPS compression | Keep `EnableForHttps = false` by default (Trade-Off) | Enable globally on auth/CSRF/HTML responses (Anti-Pattern) | `BREACH`/`CRIME` length-oracle secret extraction + disables kernel `sendfile` |

## Separate Liveness vs. Readiness

```csharp
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

builder.Services.AddHealthChecks()
    .AddCheck("self", static () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddNpgSql(connString, name: "postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(2));

app.MapHealthChecks("/healthz/live", new HealthCheckOptions
{
    Predicate = _ => false // Process event loop only -- zero external I/O.
}).AllowAnonymous();

app.MapHealthChecks("/healthz/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("ready")
}).AllowAnonymous();
```

## Coordinated Kubernetes Drain Math

Match ASP.NET Core shutdown budget strictly inside Kubernetes' grace period so
in-flight requests finish before `SIGKILL`:

```text
terminationGracePeriodSeconds (35s) >= preStop sleep (5s) + ShutdownTimeout (25s) + buffer (5s)
```

```csharp
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(25);
});
```

## Selective Response Compression

Enable Brotli/gzip ONLY for public, non-secret, uncompressed JSON/text payloads
that never reflect attacker-controlled input alongside secrets or CSRF tokens.

```csharp
using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = false; // Safe default against BREACH/CRIME.
    options.Providers.Add<BrotliCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(
    o => o.Level = CompressionLevel.Fastest);
```

## Bad -> Good Diff: Coupled Health Probe

```diff
- app.MapHealthChecks("/healthz"); // Wired to BOTH livenessProbe and readinessProbe
+ app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
+ app.MapHealthChecks("/healthz/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();
```

## Verification Checklist

- [ ] Simulate DB down: `/healthz/live` returns `200`, `/healthz/ready` returns `503`.
- [ ] Health JSON emits minimal status only (no connection strings, versions, or stack traces).
- [ ] `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s`; zero `502`s under rolling restart drill.
- [ ] `EnableForHttps` stays `false` on cookie/CSRF/secret-bearing endpoints.
