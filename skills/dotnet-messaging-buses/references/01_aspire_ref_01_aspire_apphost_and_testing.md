# .NET Aspire AppHost, ServiceDefaults & Testing (.NET 8-10)

Reference distilled from ( and `04-gap-analysis-and-enrichment-blueprint.md`).

## AppHost Resource Wiring & Secret Parameters

Declare projects, backing databases, and startup ordering declaratively inside `AppHost`. Always mark secrets with `secret: true` and avoid hardcoding ports.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var pgPassword = builder.AddParameter("pg-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: pgPassword)
    .WithDataVolume("orders-pg-data")
    .AddDatabase("ordersdb");

var redis = builder.AddRedis("cache");

builder.AddProject<Projects.Orders_Api>("orders-api")
    .WithReference(postgres)
    .WithReference(redis)
    .WaitFor(postgres)
    .WaitFor(redis)
    .WithExternalHttpEndpoints();

builder.Build().Run();
```

## ServiceDefaults Baseline

Share one `ServiceDefaults` project across all services for OpenTelemetry OTLP export, `AddStandardResilienceHandler`, service discovery, and split `/healthz/live` vs `/healthz/ready` endpoints (see `dotnet-observability-and-testing`).

## Integration Testing (`Aspire.Hosting.Testing`)

Boot the full distributed topology inside automated tests using `DistributedApplicationTestingBuilder` and wait for resource readiness instead of sleeping with `Task.Delay`.

```csharp
[Fact]
public async Task OrdersApi_ReturnsHealthy_WhenPostgresReady()
{
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    var appHost = await DistributedApplicationTestingBuilder
        .CreateAsync<Projects.Orders_AppHost>(cts.Token);

    await using var app = await appHost.BuildAsync(cts.Token);
    var notifications = app.Services.GetRequiredService<ResourceNotificationService>();
    await app.StartAsync(cts.Token);

    await notifications.WaitForResourceHealthyAsync("orders-api", cts.Token);

    using var http = app.CreateHttpClient("orders-api");
    using var resp = await http.GetAsync("/healthz/live", cts.Token);
    Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
}
```

## Isolated Multi-Worktree CLI Runs

When running multiple developer branches or AI agent worktrees on one machine, pass `--isolated` so Aspire allocates non-colliding ports and isolated dashboard instances:

```text
aspire start --isolated
```

## Hardening & Anti-Patterns

- Never deploy `AppHost` directly as a production container orchestrator without mapping secrets, TLS, and ingress through your target platform (Kubernetes/ACA/manifest).
- Never use `await Task.Delay(5000)` to wait for Postgres/Redis startup in tests.
- Never hardcode `localhost:5001` inside `HttpClient.BaseAddress`; rely on Aspire `WithReference` + `ServiceDiscovery`.
