# 01. .NET Aspire AppHost & ServiceDefaults (.NET 8--10)

`.NET Aspire` standardizes local distributed orchestration (`AppHost`), service
discovery, OpenTelemetry, resilience, and health endpoints across APIs,
workers, and backing containers without brittle ad-hoc Docker Compose scripts.

## 1. `AppHost` Resource Graph & Startup Ordering

Use `WaitFor(...)` to avoid startup race crashes when services depend on
Postgres, Redis, or message brokers:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var dbPassword = builder.AddParameter("postgres-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: dbPassword)
    .WithDataVolume("orders-pg-data")
    .AddDatabase("ordersdb");

var redis = builder.AddRedis("cache");
var api = builder.AddProject<Projects.OrdersApi>("orders-api")
    .WithReference(postgres)
    .WithReference(redis)
    .WaitFor(postgres)
    .WaitFor(redis)
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.OrdersWorker>("orders-worker")
    .WithReference(postgres)
    .WaitFor(postgres);

builder.Build().Run();
```

## 2. Shared `ServiceDefaults` Extension Contract

Centralize cross-cutting host defaults in a shared `ServiceDefaults` project:

- **Service Discovery**: `builder.Services.AddServiceDiscovery` +
 `ConfigureHttpClientDefaults(http => { http.AddStandardResilienceHandler; http.AddServiceDiscovery; })`.
- **OpenTelemetry**: Metrics (ASP.NET Core, `HttpClient`, runtime) + traces
 (excluding `/health` and `/alive` noise!) + conditional OTLP exporter only
 when `OTEL_EXPORTER_OTLP_ENDPOINT` is configured.
- **Health Endpoints**: Split `/alive` (`Predicate = r => r.Tags.Contains("live")`)
 from `/health` (all readiness checks). Gate `MapDefaultEndpoints` carefully
 in production so detailed dependency health does not leak publicly.

## 3. Typed `HttpClient` With Logical Service Names

```csharp
builder.Services.AddHttpClient<ICatalogClient, CatalogClient>(client =>
{
    // Resolved automatically via Aspire service discovery ("https+http://catalog-api")
    client.BaseAddress = new Uri("https+http://catalog-api");
});
```

## Design Trade-Offs

| Concern | Aspire `AppHost` | Manual Docker Compose |
| --- | --- | --- |
| Local C# debug loop | Single F5 / `dotnet run` with dashboard | Separate compose + manual env vars |
| Typed resource refs | Compile-time `Projects.*` references | Untyped YAML hostnames/ports |
| Prod deployment | Generates manifests / Azure Container Apps / K8s | Direct Compose or separate Helm/K8s |
| Non-.NET team adoption | Requires .NET SDK on orchestrator host | Universal CLI |

## Verification Checklist

- `[ ]` Every secret parameter uses `AddParameter(..., secret: true)`.
- `[ ]` Dependent services call `.WaitFor(...)` on databases and brokers.
- `[ ]` Zero hardcoded `localhost:<port>` URLs remain in `appsettings*.json` or code.
- `[ ]` OTel tracing filters out `/health` and `/alive` scrape spam.
- `[ ]` Production readiness/liveness routes remain isolated from public ingress.
