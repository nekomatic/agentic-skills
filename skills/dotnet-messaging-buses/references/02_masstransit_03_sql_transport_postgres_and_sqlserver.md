# MassTransit SQL Transport (PostgreSQL & SQL Server)

## Contents

- [When to Apply](#when-to-apply)
- [1. PostgreSQL Transport with NpgsqlDataSource & Migrations](#1-postgresql-transport-with-npgsqldatasource--migrations)
- [2. SQL Server Transport & Options Binding](#2-sql-server-transport--options-binding)
- [3. Consumer & Publish Flow on SQL Transport](#3-consumer--publish-flow-on-sql-transport)
- [4. Hardening Diff: Admin Credentials & Connection Limit](#4-hardening-diff-admin-credentials--connection-limit)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use `MassTransit.SqlTransport.PostgreSql` or `MassTransit.SqlTransport.SqlServer` when you want durable queues, topic fan-out, scheduled delivery, and dead-letter handling backed by your existing relational database -- without operating RabbitMQ, Service Bus, or SQS.

## 1. PostgreSQL Transport with NpgsqlDataSource & Migrations

Bind `SqlTransportOptions` from configuration, register `AddPostgresMigrationHostedService` only in the bootstrapper/migrator host (not every app replica in locked-down production), and pass `NpgsqlDataSource` or options to `UsingPostgres`.

```csharp
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<SqlTransportOptions>(
    builder.Configuration.GetSection("SqlTransport"));

// Run schema/infrastructure creation explicitly in dev or a one-shot migration job
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddPostgresMigrationHostedService(options =>
    {
        options.CreateDatabase = true;
        options.CreateSchema = true;
        options.CreateInfrastructure = true;
        options.DeleteDatabase = false;
    });
}

builder.Services.AddSingleton(sp =>
{
    var cs = builder.Configuration.GetConnectionString("TransportPg")
        ?? throw new InvalidOperationException("Missing TransportPg connection string.");
    return NpgsqlDataSource.Create(cs);
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<InvoiceGeneratedConsumer>();

    x.UsingPostgres((context, cfg) =>
    {
        cfg.UsePostgres(context.GetRequiredService<NpgsqlDataSource>());
        cfg.ConfigureEndpoints(context);
    });
});

await builder.Build().RunAsync();
```

## 2. SQL Server Transport & Options Binding

`UsingSqlServer` reads `SqlTransportOptions` (`Host`, `Port`, `Database`, `Schema`, `Username`, `Password`, `ConnectionString`, `ConnectionLimit`, `DisableMaintenance`). Keep runtime service credentials least-privilege and separate `AdminUsername`/`AdminPassword` strictly for migration jobs.

```csharp
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<SqlTransportOptions>(o =>
{
    o.ConnectionString = builder.Configuration.GetConnectionString("TransportSql");
    o.Schema = "transport";
    o.ConnectionLimit = 10;
    o.DisableMaintenance = false;
});

builder.Services.AddSqlServerMigrationHostedService(options =>
{
    options.CreateDatabase = false; // managed externally in prod
    options.CreateSchema = true;
    options.CreateInfrastructure = true;
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<InvoiceGeneratedConsumer>();

    x.UsingSqlServer((context, cfg) =>
    {
        cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(1)));
        cfg.ConfigureEndpoints(context);
    });
});

await builder.Build().RunAsync();
```

## 3. Consumer & Publish Flow on SQL Transport

Because `SqlTransport` implements MassTransit's full transport abstraction, consumers and publishers stay transport-agnostic. You can swap between `UsingPostgres`, `UsingSqlServer`, and `UsingRabbitMq` without rewriting business consumers.

```csharp
using MassTransit;

public sealed record InvoiceGenerated(Guid InvoiceId, string TenantId, decimal Amount);

internal sealed class InvoiceGeneratedConsumer(ILogger<InvoiceGeneratedConsumer> logger)
    : IConsumer<InvoiceGenerated>
{
    public Task Consume(ConsumeContext<InvoiceGenerated> context)
    {
        logger.LogInformation(
            "Processed invoice {InvoiceId} for tenant {TenantId}",
            context.Message.InvoiceId,
            context.Message.TenantId);
        return Task.CompletedTask;
    }
}
```

## 4. Hardening Diff: Admin Credentials & Connection Limit

```csharp
// [-] BAD: enables DDL/delete on every replica and leaves default connection pool uncapped across 50 pods
builder.Services.AddPostgresMigrationHostedService(create: true, delete: true);
builder.Services.Configure<SqlTransportOptions>(o =>
{
    o.ConnectionString = connString;
    o.ConnectionLimit = 50; // 50 pods * 50 = 2500 DB connections!
});

// [+] GOOD: no DeleteDatabase, migrations isolated, explicit per-pod connection budget
builder.Services.Configure<SqlTransportOptions>(o =>
{
    o.ConnectionString = runtimeLeastPrivConnString;
    o.Schema = "transport";
    o.ConnectionLimit = 6; // 50 pods * 6 = 300 bounded connections
    o.DisableMaintenance = !isDesignatedMaintenanceWorker;
});
```

## Checklist & Source Attribution

- [+] Never set `DeleteDatabase = true` outside ephemeral test hosts.
- [+] Size `ConnectionLimit * replicaCount` safely below DB `max_connections` (leave headroom for EF Core app queries).
- [+] Use a dedicated schema (for example `transport`) to isolate queue tables and indexes from domain tables.
- [+] Run `AddPostgresMigrationHostedService` / `AddSqlServerMigrationHostedService` with `AdminUsername`/`AdminPassword` only during deployment jobs, not runtime pods.
- [+] Set `DisableMaintenance = true` on short-lived/scaled worker replicas if a single dedicated instance handles maintenance consolidation.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/MassTransit/SqlTransport/Configuration/SqlTransportOptions.cs`, `src/Transports/MassTransit.SqlTransport.PostgreSql/Configuration/PostgresBusFactoryConfiguratorExtensions.cs`, `PostgresSqlTransportConfigurationExtensions.cs`, `src/Transports/MassTransit.SqlTransport.SqlServer/Configuration/SqlServerBusFactoryConfiguratorExtensions.cs`, `SqlServerDbTransportConfigurationExtensions.cs`. Verify exact pinned release license before upgrade.
