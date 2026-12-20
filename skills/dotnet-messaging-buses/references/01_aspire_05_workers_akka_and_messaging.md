# Aspire Workers, Akka .NET Clusters & Messaging Integration

## Context

Background workers (`BackgroundService`, broker consumers, `Akka .NET` actor nodes) participate in Aspire orchestration just like web APIs: they call `AddServiceDefaults`, consume injected connection strings via `WithReference(...)`, and expose readiness signals. Pattern distilled from `Aaronontheweb/dotnet-skills` (`akka-aspire-configuration`, MIT).

## 1. Wiring a Background Worker & Broker in `AppHost`

Pass existing external connection strings with `AddConnectionString("...")` when connecting to shared staging brokers/DBs, or Aspire-managed containers for local dev.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var rabbit = builder.AddRabbitMQ("messaging");
var db = builder.AddPostgres("postgres").AddDatabase("ordersdb");

// Existing external resource example (value comes from user-secrets / env var):
// var externalBus = builder.AddConnectionString("external-bus");

builder.AddProject<Projects.Orders_Worker>("orders-worker")
    .WithReference(rabbit)
    .WithReference(db)
    .WaitFor(rabbit)
    .WaitFor(db)
    .WithReplicas(2);

builder.Build().Run();
```

## 2. Worker Host Calling `AddServiceDefaults` + Options Validation

In a worker using `Host.CreateApplicationBuilder(args)`, validate the injected connection string at startup (fail-fast) so misconfigured deployments never spin silently.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

internal sealed class BrokerOptions
{
    public required string ConnectionString { get; init; }
}

internal static class WorkerProgram
{
    public static void Configure(HostApplicationBuilder builder)
    {
        builder.AddServiceDefaults();

        builder.Services.AddOptions<BrokerOptions>()
            .Configure(opts => { /* Bind from builder.Configuration.GetConnectionString("messaging") */ })
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "ConnectionStrings:messaging is required.")
            .ValidateOnStart();

        builder.Services.AddHostedService<OrderConsumerService>();
    }
}

internal sealed class OrderConsumerService : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Delay(Timeout.Infinite, stoppingToken);
}
```

## 3. Multi-Replica `Akka .NET` Cluster Note

When orchestrating multi-replica `Akka .NET` nodes under Aspire:
- Keep actor definitions in a standalone class library (`MyApp.Actors`), DI/hosting config in the service project (`Akka.Hosting`), and cluster topology in `AppHost`.
- Inject `Akka.Remote` / `Akka.Management` endpoint ports via Aspire's `.WithEndpoint(...)` rather than hardcoding `8081` across replicas (multi-replica startup crashes on port bind conflict!).
- Register readiness health checks for `Akka.Cluster` member-up status and `Akka.Persistence` journal connectivity so traffic shifts only after a node joins the cluster.

## Checklist

- `[+]` Use `builder.AddConnectionString("name")` for pre-existing external infrastructure; never commit the value in `AppHost/Program.cs`.
- `[+]` Validate injected connection strings with `.ValidateOnStart` inside every worker.
- `[+]` Give every `Akka .NET` replica dynamic remote/management ports or single-host DNS discovery.
- `[-]` Do not call `MapDefaultEndpoints` on pure console workers with no HTTP server; emit readiness via Aspire health checks or heartbeats if non-HTTP.
