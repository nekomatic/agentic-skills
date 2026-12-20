# MassTransit Outbox: EF Core, MongoDB & Dapper/Marten Boundaries

## Contents

- [When to Apply](#when-to-apply)
- [Support Matrix (Verified at 42e2867)](#support-matrix-verified-at-42e2867)
- [1. EF Core Transactional Bus Outbox & Receive Endpoint Inbox](#1-ef-core-transactional-bus-outbox--receive-endpoint-inbox)
- [2. MongoDB Transactional Outbox](#2-mongodb-transactional-outbox)
- [3. Dapper & Marten: What Is Built In vs Manual Outbox](#3-dapper--marten-what-is-built-in-vs-manual-outbox)
- [4. Hardening Diff: Dual Write vs Atomic Outbox](#4-hardening-diff-dual-write-vs-atomic-outbox)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference whenever an HTTP handler or consumer must commit database state and publish or send MassTransit messages atomically without losing events or producing phantom publishes on rollback.

## Support Matrix (Verified at 42e2867)

| Package | Built-in Transactional Outbox | Saga Repository | Key API |
| --- | --- | --- | --- |
| `MassTransit.EntityFrameworkCore` | `[+]` Yes (`InboxState`, `OutboxState`, `OutboxMessage`) | `[+]` Yes | `AddEntityFrameworkOutbox<TDbContext>`, `UseEntityFrameworkOutbox<TDbContext>` |
| `MassTransit.MongoDB` | `[+]` Yes (`OutboxState`, `OutboxMessage`) | `[+]` Yes | `AddMongoDbOutbox`, `UseMongoDbOutbox` |
| `MassTransit.Dapper` | `[-]` No built-in `AddDapperOutbox` | `[+]` Yes | `DapperRepository<T>`, `SetDapperSagaRepositoryProvider` |
| `MassTransit.Marten` | `[-]` No built-in `AddMartenOutbox` | `[+]` Yes | `MartenRepository<T>`, `SetMartenSagaRepositoryProvider` |

## 1. EF Core Transactional Bus Outbox & Receive Endpoint Inbox

Add all three entities (`InboxState`, `OutboxState`, `OutboxMessage`) in `OnModelCreating` using `AddTransactionalOutboxEntities`, select the lock statement provider (`UsePostgres` or `UseSqlServer`), and enable `UseBusOutbox` so HTTP/gRPC endpoints stage messages inside `DbContext.SaveChangesAsync`.

```csharp
using System.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;

internal sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.AddTransactionalOutboxEntities();
    }
}

// Program.cs registration
builder.Services.AddDbContext<OrdersDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("OrdersDb")));

builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<OrdersDbContext>(o =>
    {
        o.QueryDelay = TimeSpan.FromSeconds(1);
        o.QueryMessageLimit = 100;
        o.QueryTimeout = TimeSpan.FromSeconds(30);
        o.DuplicateDetectionWindow = TimeSpan.FromMinutes(30);
        o.IsolationLevel = IsolationLevel.RepeatableRead;
        o.UsePostgres();
        o.UseBusOutbox();
    });

    x.AddConfigureEndpointsCallback((context, _, cfg) =>
    {
        cfg.UseEntityFrameworkOutbox<OrdersDbContext>(context);
    });

    x.UsingRabbitMq((context, cfg) => cfg.ConfigureEndpoints(context));
});
```

When using multiple `DbContext` types against the same database, pass `enableSchemaCaching: false` to `UsePostgres(false)` or `UseSqlServer(false)`.

## 2. MongoDB Transactional Outbox

For MongoDB replica-set deployments (transactions require a replica set or sharded cluster), wire `AddMongoDbOutbox` and `UseMongoDbOutbox`.

```csharp
using MassTransit;

builder.Services.AddMassTransit(x =>
{
    x.AddMongoDbOutbox(o =>
    {
        o.QueryDelay = TimeSpan.FromSeconds(1);
        o.DuplicateDetectionWindow = TimeSpan.FromMinutes(30);
        o.ClientFactory(sp => sp.GetRequiredService<MongoDB.Driver.IMongoClient>());
        o.DatabaseFactory(sp => sp.GetRequiredService<MongoDB.Driver.IMongoDatabase>());
        o.UseBusOutbox();
    });

    x.AddConfigureEndpointsCallback((context, _, cfg) =>
    {
        cfg.UseMongoDbOutbox(context);
    });

    x.UsingRabbitMq((context, cfg) => cfg.ConfigureEndpoints(context));
});
```

## 3. Dapper & Marten: What Is Built In vs Manual Outbox

In `MassTransit/MassTransit` (`develop @ 42e2867`), `MassTransit.DapperIntegration` and `MassTransit.MartenIntegration` ship **saga repositories only** (`DapperRepository<T>`, `MartenRepository<T>`), NOT built-in transactional outbox delivery services.

To avoid dual-writes with Dapper or Marten while keeping MassTransit as the bus:

- **Option A (EF Core co-located transaction)**: Share the same `DbConnection` / `DbTransaction` between Dapper queries and `OrdersDbContext` so `SaveChangesAsync` flushes MassTransit's `OutboxMessage` rows atomically.
- **Option B (Explicit SQL outbox table + relay)**: Insert domain row and serialized event row inside one `IDbTransaction`, then drain the table via a `BackgroundService` that calls `IBus.Publish` and marks rows delivered using idempotent consumer keys.

```csharp
// Dapper saga registration (NOT an outbox -- use with explicit tx or EF outbox for publishes)
builder.Services.AddMassTransit(x =>
{
    x.AddSagaStateMachine<OrderStateMachine, OrderState>()
        .DapperRepository(connString, r =>
        {
            r.DatabaseFactory(() => new Npgsql.NpgsqlConnection(connString));
            r.LockStatementProvider = new MassTransit.EntityFrameworkCoreIntegration.PostgresLockStatementProvider();
        });

    x.UsingPostgres((context, cfg) => cfg.ConfigureEndpoints(context));
});
```

## 4. Hardening Diff: Dual Write vs Atomic Outbox

```csharp
// [-] BAD: DB commit succeeds, broker publish throws -> silent lost OrderCreated event
app.MapPost("/orders", async (CreateOrder req, OrdersDbContext db, IPublishEndpoint bus, CancellationToken ct) =>
{
    var order = new Order(req.Id, req.Total);
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);
    await bus.Publish(new OrderCreated(order.Id), ct); // outside DB transaction!
    return Results.Created($"/orders/{order.Id}", order.Id);
});

// [+] GOOD: With UseBusOutbox(), Publish stages into OutboxMessage and SaveChangesAsync commits both
app.MapPost("/orders", async (CreateOrder req, OrdersDbContext db, IPublishEndpoint bus, CancellationToken ct) =>
{
    var order = new Order(req.Id, req.Total);
    db.Orders.Add(order);
    await bus.Publish(new OrderCreated(order.Id), ct);
    await db.SaveChangesAsync(ct); // atomic commit of domain row + OutboxMessage
    return Results.Created($"/orders/{order.Id}", order.Id);
});
```

## Checklist & Source Attribution

- [+] Call `modelBuilder.AddTransactionalOutboxEntities` and generate EF migrations.
- [+] Call `await bus.Publish(...)` **before** `await db.SaveChangesAsync(ct)` when `UseBusOutbox` is active.
- [+] Match `UsePostgres` / `UseSqlServer` / `UseMySql` / `UseSqlite` / `UseOracle` to your database engine.
- [+] Enable `UseEntityFrameworkOutbox<TDbContext>(context)` on receive endpoints to deduplicate redeliveries via `InboxState`.
- [+] Disable inbox cleanup (`DisableInboxCleanupService`) on all but one designated worker if running massive replica counts.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/Persistence/MassTransit.EntityFrameworkCoreIntegration/EntityFrameworkOutboxOptions.cs`, `Configuration/EntityFrameworkOutboxConfigurationExtensions.cs`, `Configuration/IEntityFrameworkOutboxConfigurator.cs`, `src/Persistence/MassTransit.MongoDbIntegration/Configuration/MongoDbOutboxConfigurationExtensions.cs`, `src/Persistence/MassTransit.DapperIntegration/Configuration/DapperSagaRepositoryRegistrationExtensions.cs`, `src/Persistence/MassTransit.MartenIntegration/Configuration/MartenSagaRepositoryRegistrationExtensions.cs`. Verify exact pinned release license before upgrade.
