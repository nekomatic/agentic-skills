# OpenTelemetry, FinOps, Health Probes & Graceful Shutdown (<= .NET 10)

- **Domain**: `observability-and-testing`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (`DATAS` default in `.NET 9`/`10`; no `.NET 11`-only APIs)
- **Side**: Server-side ASP.NET Core C# + C# Client / Worker Telemetry
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md) (`Correctness/Concurrency`, `Security`, `Performance/Memory`, `Maintainability/AOT`, `Ops/Licensing/Cost`)
- **Primary Evidence**: `INV-005/04`, `INV-001/01`, `INV-004/02`

## 1. Context & When to Apply

Apply these practices when preparing any ASP.NET Core API, gRPC service, or .NET worker for production Kubernetes/container hosting: vendor-neutral telemetry (`OpenTelemetry` OTLP), container memory/CPU cost optimization (`DATAS` GC & selective compression), Kubernetes health probes, and zero-downtime graceful shutdown/draining.

**Core tension:** Observability samples frequently default to `AlwaysOnSampler()` and plaintext `OTLP`, exploding cloud ingest bills and leaking tokens; naive `/healthz` endpoints probe the database on liveness and trigger cluster-wide restart cascades during brief DB blips; and enabling HTTPS Brotli compression blindly re-introduces `BREACH` side-channel risk.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Class | Pattern / Practice | Correctness | Security | Perf / Mem | Maint / AOT | Ops / License / Cost | Primary Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | OpenTelemetry OTLP + `ParentBasedSampler` | W3C trace continuity | Redacted tags + TLS | Low exporter overhead | Vendor-neutral Apache-2.0 | Cuts ingest spend 80-95% | `INV-005/04` P01 |
| `BP-02` | `[+]` | Separated `/healthz/live` vs. `/healthz/ready` Probes | Prevents restart storms | Unauth minimal JSON | Process-only liveness | Built-in tag filtering | Safe K8s rolling updates | `INV-005/04` P03 |
| `BP-03` | `[+]` | Graceful Shutdown & Kestrel Request Draining | Finishes in-flight reqs | Clean socket close | Zero abrupt reset | `HostOptions` + `preStop` | Zero-downtime rollouts | `INV-005/04` P04 |
| `BP-04` | `[+]` | `DATAS` Dynamic GC (.NET 9/10 Default) | Stable container RSS | Less OOM risk | Returns idle heap | Zero code changes | Cuts container RAM bills | `INV-005/04` P02 |
| `CP-01` | `[ ]` | Selective Response Compression (`br`/`gzip`, `EnableForHttps=false`) | Proper `Vary` header | **BREACH** safe default | 60-80% smaller JSON | Disables kernel sendfile | Cuts egress cost | `INV-005/04` P02 |
| `CP-02` | `[ ]` | Tail-Based Sampling in OTel Collector | Keeps 100% errors/slow | Collector TLS/auth | Offloads app CPU | Infra config outside app | Optimal FinOps ratio | `INV-005/04` P01 |
| `AP-01` | `[-]` | `AlwaysOnSampler()` in High-QPS Production | Unneeded noise | More PII blast radius | Exporter backpressure | Hardcoded sampler | Runaway APM/OTLP bill | `INV-005/04` P01 |
| `AP-02` | `[-]` | Plaintext `http://` OTLP Exporter or Token Tags | Unencrypted telemetry | Sniffed traces/secrets | N/A | Violates zero-trust | Compliance failure | `INV-005/04` P01 |
| `AP-03` | `[-]` | Single `/healthz` Probing DB for Liveness | DB blip kills all pods | Leaks topology if verbose | DB probe storm | Misconfigured K8s YAML | Cluster-wide outage | `INV-005/04` P03 |
| `AP-04` | `[-]` | `EnableForHttps = true` on Secret-Bearing Responses | Exposes secret lengths | **BREACH/CRIME** attack | Extra TLS CPU | Unsafe global toggle | High breach risk | `INV-005/04` P02 |
| `AP-05` | `[-]` | Hard Kill Shutdown (No `ShutdownTimeout` / `preStop`) | Dropped HTTP/gRPC/jobs | Partial writes/audits | Client retry storm | Flaky deploys | Visible 502s on rollout | `INV-005/04` P04 |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]` OpenTelemetry OTLP with Cost-Aware `ParentBasedSampler` & TLS

- **Why Best Practice**: Exports traces, metrics, and structured logs over vendor-neutral OTLP (`https://` / mTLS) using DI-owned `ActivitySource`/`Meter` and `ParentBasedSampler(new TraceIdRatioBasedSampler(0.1))` (configurable via env). Eliminates vendor lock-in (`Maintainability`), cuts trace storage/egress bills drastically (`Ops/Cost`), keeps per-request overhead tiny (`Performance`), and scrubs sensitive tags/headers (`Security`).
- **Why Not Alternatives**: `Console.WriteLine` breaks structured correlation; vendor-locked proprietary agents raise license costs; `AlwaysOnSampler()` generates runaway APM bills (`AP-01`).

```csharp
// Original .NET 8-10 cost-aware OTel setup with HTTPS OTLP endpoint
var otlpEndpoint = new Uri(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
    ?? throw new InvalidOperationException("OTLP endpoint is required."));
var sampleRatio = builder.Configuration.GetValue("OTEL_SAMPLE_RATIO", 0.1);

builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
        .AddAspNetCoreInstrumentation(o => o.RecordException = false) // Avoid leaking raw secrets
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlpEndpoint))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlpEndpoint));
```

### `BP-02` `[+]` Separate `/healthz/live` vs. `/healthz/ready` Probes

- **Why Best Practice**: Registers liveness with `Predicate = _ => false` (proves the process event loop is alive, zero external calls) and readiness with `tags.Contains("ready")` (checks critical DB/broker dependencies) returning minimal HTTP status codes without leaking connection strings or internal versions. Eliminates cascading pod restarts during DB failover (`Correctness`/`Ops`) and cuts probe load (`Performance`/`Security`).
- **Why Not Alternatives**: Pointing Kubernetes `livenessProbe` at a DB-checking `/healthz` restarts every healthy web pod whenever Postgres/Redis blips (`AP-03`).

```csharp
// Original .NET 8-10 tag-filtered Kubernetes health checks
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(2));

app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();
```

### `BP-03` `[+]` Graceful Shutdown, Kestrel Draining & `preStop` Delay

- **Why Best Practice**: Configures `HostOptions.ShutdownTimeout` (matching Kubernetes `terminationGracePeriodSeconds` minus `preStop` sleep) so endpoints stop accepting new traffic, load balancers finish deregistering, and in-flight HTTP/gRPC/background tasks drain cleanly. Eliminates rollout `502 Bad Gateway` errors (`Correctness`/`Ops`) and protects partial DB/outbox commits (`Security`).
- **Why Not Alternatives**: Immediate `SIGTERM` termination severs active requests and causes client retry amplification (`AP-05`).

```csharp
// Original .NET 8-10 graceful shutdown window
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(25); // Pair with K8s terminationGracePeriodSeconds: 35 + preStop sleep 5
});
```

### `BP-04` `[+]` `DATAS` Dynamic GC Sizing (`.NET 9`/`10` Default)

- **Why Best Practice**: `DATAS` (`Dynamic Adaptation to Application Sizes`) dynamically expands and shrinks the Server GC heap to match real workload demand rather than hoarding memory permanently after a peak. Default-on in `.NET 9` and `.NET 10` (opt-in on `.NET 8` via `<GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>`). Directly cuts container RAM reservations and FinOps spend (`Performance`/`Cost`) with zero code changes (`Maintainability`).
- **Why Not Alternatives**: Classic Server GC clings to peak heap sizes forever, forcing teams to over-provision pod memory limits or hit surprise OOMKills.

### `CP-01` `[ ]` Selective Response Compression (`br` `Fastest` / `gzip`)

- **Apply Only When**: Returning large uncompressed JSON/HTML/text payloads over constrained links where 60-80% bandwidth savings outweigh CPU cost, **and** responses do NOT combine attacker-controlled input with secrets/CSRF tokens.
- **Do NOT Apply When**: Global `EnableForHttps = true` on auth/token/HTML endpoints vulnerable to `BREACH`/`CRIME` (`AP-04`), already-compressed binary assets (PNG/JPEG/ZIP), or high-throughput internal LAN RPC where user-space buffering disables kernel `sendfile`.
- **Why Conditional**: Significant egress FinOps win on safe JSON/static routes, conditional on strict `BREACH` exclusion and CPU headroom.

### `CP-02` `[ ]` Tail-Based Sampling in the OpenTelemetry Collector

- **Apply Only When**: You operate an OTel Collector gateway tier and want 100% capture of error/high-latency traces alongside low-percentage (1-5%) sampling of healthy traffic.
- **Do NOT Apply When**: Small single-service deployments without a collector tier (head-based `BP-01` is far simpler).
- **Why Conditional**: Maximizes diagnostic value per dollar (`Ops/Cost`), traded against stateful collector memory/load-balancing complexity (all spans for a `trace_id` must route to the same collector instance).

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]` `AlwaysOnSampler()` in Production

- **What It Looks Like**: Copying sample quickstarts that call `.SetSampler(new AlwaysOnSampler())` into high-traffic production services (`INV-005/04` P01).
- **Why It Is a Bad Practice**: Violates **Ops/Cost** and **Performance** -- ships millions of repetitive `200 OK` spans to paid APM backends, saturates exporter queues, and inflates PII retention surface.
- **Replace With**: `ParentBasedSampler(new TraceIdRatioBasedSampler(...))` (`BP-01`) or collector tail-based sampling (`CP-02`).

### `AP-02` `[-]` Plaintext `OTLP` Exporter or Secret/PII Span Attributes

- **What It Looks Like**: Using `http://collector:4317` over untrusted networks or tagging spans with `Authorization` headers, raw query strings, emails, or tokens (`INV-005/04` P01 L123).
- **Why It Is a Bad Practice**: Violates **Security** -- leaks credentials and PII in transit and permanently into observability indexes.
- **Replace With**: TLS/mTLS `https://` OTLP endpoints (or verified loopback/mTLS mesh sidecar) and strict attribute allowlisting/redaction (`BP-01`).

### `AP-03` `[-]` Single `/healthz` Endpoint Coupling DB Checks to Liveness

- **What It Looks Like**: Pointing both Kubernetes `livenessProbe` and `readinessProbe` at one endpoint that queries Postgres/Redis (`INV-005/04` P03).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Ops** -- a transient DB slowdown causes kubelet to kill and restart all pods simultaneously, turning a minor hiccup into a full outage.
- **Replace With**: Separate `/healthz/live` (`Predicate = _ => false`) and `/healthz/ready` (`tags.Contains("ready")`) (`BP-02`).

### `AP-04` `[-]` Global `EnableForHttps = true` on Secret-Bearing Responses (`BREACH`)

- **What It Looks Like**: Enabling `ResponseCompressionOptions.EnableForHttps = true` globally on web apps returning CSRF tokens, session IDs, or secrets alongside reflected input (`INV-005/04` P02).
- **Why It Is a Bad Practice**: Violates **Security** -- enables length-oracle `BREACH`/`CRIME` side-channel secret extraction over HTTPS.
- **Replace With**: Leave `EnableForHttps = false` by default, or apply compression selectively only to public non-secret API routes (`CP-01`).

### `AP-05` `[-]` Hard-Kill Container Shutdown Without Draining

- **What It Looks Like**: Zero `ShutdownTimeout` tuning and missing Kubernetes `preStop` hook, dropping active HTTP/gRPC/queue calls during rolling deploys (`INV-005/04` P04).
- **Why It Is a Bad Practice**: Violates **Correctness** and **Ops** -- produces user-visible `502`/`503` spikes on every deployment and orphans background work.
- **Replace With**: Coordinated `preStop` sleep + `HostOptions.ShutdownTimeout` + `terminationGracePeriodSeconds` (`BP-03`).

## 5. Production Hardening & Review Checklist

- [ ] OpenTelemetry exports over TLS/mTLS OTLP with `ParentBasedSampler` and zero tokens/PII in span tags (`BP-01`, `AP-02`).
- [ ] `/healthz/live` runs zero dependency checks; `/healthz/ready` checks critical dependencies with tight timeouts (`BP-02`, `AP-03`).
- [ ] Health responses return minimal status without exposing secrets, stack traces, or internal topology (`BP-02`).
- [ ] `HostOptions.ShutdownTimeout` aligns with Kubernetes `preStop` + `terminationGracePeriodSeconds` (`BP-03`).
- [ ] `.NET 8` workloads explicitly enable `DATAS` (`.NET 9`/`10` enable it by default) (`BP-04`).
- [ ] Response compression keeps `EnableForHttps = false` on secret-bearing or user-input-reflecting endpoints (`CP-01`, `AP-04`).

## 6. Source Citations

- `INV-005/04`: INV-005/04: Production Gaps -- Cost, Observability, Testing & Lifecycle (`open-telemetry/opentelemetry-dotnet @ 4820316`, `dotnet/AspNetCore.Docs @ 52ce13b`, `DATAS`, `BREACH`, Health Checks, Request Draining)
- `INV-001/01`: INV-001/01: REST, Minimal APIs & SSE (baseline health/endpoint conventions)
- `INV-004/02`: INV-004/02: Messaging, Event Buses (On-Prem & Cloud) (OTel `traceparent` propagation)
- [5-Pillar Stage 3 Methodology](../../methodology.md)
