# 04. Health Probes, Graceful Shutdown, `DATAS`, and Compression

Design health endpoints, shutdown budgets, GC sizing, and response compression
together so rolling deployments produce zero `502`/`503` spikes, zero cascading
restart storms, and zero `BREACH` side-channel leaks.

## 1. Split Liveness vs Readiness Probes

Never query Postgres, Redis, or message brokers inside a liveness probe. A brief
dependency blip will cause kubelet to restart every healthy pod at once.

| Endpoint | Predicate | External I/O | Failure Action |
| --- | --- | --- | --- |
| `/healthz/live` | `_ => false` (or `tags.Contains("live")`) | **Zero** | Restart container |
| `/healthz/ready` | `r => r.Tags.Contains("ready")` | Critical deps only (1--3s timeout) | Remove pod from LB |

```csharp
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

builder.Services.AddHealthChecks()
    .AddCheck("self", static () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<DatabaseReadinessCheck>("postgres", HealthStatus.Unhealthy, tags: ["ready"]);

app.MapHealthChecks("/healthz/live", new HealthCheckOptions
{
    Predicate = static _ => false,
    AllowCachingResponses = false
}).AllowAnonymous();

app.MapHealthChecks("/healthz/ready", new HealthCheckOptions
{
    Predicate = static r => r.Tags.Contains("ready"),
    AllowCachingResponses = false
}).AllowAnonymous();
```

## 2. Timeout-Bounded, Topology-Safe `IHealthCheck`

Honor `cancellationToken`, enforce a short linked timeout (1--3s), and return
generic error messages -- never connection strings, internal IPs, or exception
stack traces.

```csharp
using Microsoft.Extensions.Diagnostics.HealthChecks;

internal sealed class DatabaseReadinessCheck(IDbPing ping) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(2));

        try
        {
            await ping.PingAsync(timeoutCts.Token).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Database ping timed out.");
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("Database unavailable.");
        }
    }
}
```

## 3. Graceful Shutdown Drain Budget (`IHostApplicationLifetime`)

Coordinate Kubernetes `preStop` sleep, ASP.NET Core `HostOptions.ShutdownTimeout`,
and `terminationGracePeriodSeconds` so load balancers deregister the pod,
active requests drain, and telemetry exporters flush before `SIGKILL`:

```text
terminationGracePeriodSeconds (35s) >= preStop sleep (5s) + ShutdownTimeout (25s) + buffer (5s)
```

```csharp
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(25);
});
```

Hook `IHostApplicationLifetime.ApplicationStopping` if you need to flip a
readiness flag early before draining background consumers or flushing custom
telemetry buffers. Keep cleanup strictly bounded within `ShutdownTimeout`.

## 4. GC `DATAS` (Dynamic Adaptation To Application Sizes)

In `.NET 9` and `.NET 10`, Server GC enables `DATAS` by default so idle
containers shrink heap reservations automatically, cutting cloud RAM spend. On
`.NET 8`, opt in explicitly inside `*.csproj`:

```xml
<PropertyGroup>
  <ServerGarbageCollection>true</ServerGarbageCollection>
  <GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>
</PropertyGroup>
```

Disable `DATAS` only after p99 burst-load benchmarks prove a regression on your
specific host profile.

## 5. `BREACH`-Safe Response Compression

Do not enable HTTPS compression globally on endpoints carrying cookies, CSRF
tokens, API secrets, or reflected user input (`BREACH`/`CRIME` length oracle).
Keep `EnableForHttps = false` by default:

```csharp
using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = false;
    options.Providers.Add<BrotliCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(
    static o => o.Level = CompressionLevel.Fastest);
```

## Checklist

- [+] `/healthz/live` performs zero external I/O (`Predicate = _ => false`).
- [+] `/healthz/ready` uses 1--3s timeouts and emits minimal non-topology text.
- [+] `terminationGracePeriodSeconds >= preStop + ShutdownTimeout + 5s`.
- [+] `DATAS` enabled on containerized `.NET 8--10` Server GC services.
- [+] `EnableForHttps = false` on secret/CSRF/reflected-input endpoints.
