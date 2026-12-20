# Aspire AppHost Resources, Ordering & Service Discovery

## Context

The `.NET Aspire` `AppHost` project models your entire local distributed application topology in C# using `DistributedApplication.CreateBuilder(args)`. Resources (`AddProject`, `AddPostgres`, `AddRedis`) wire connection strings, environment variables, and service-discovery URLs automatically via `.WithReference(...)` and coordinate startup order via `.WaitFor(...)`.

## 1. Minimal AppHost Topology (`AppHost/Program.cs`)

Declare infrastructure resources, attach database children, and sequence dependent APIs and workers explicitly with `WaitFor`.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var dbPassword = builder.AddParameter("postgres-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: dbPassword)
    .WithDataVolume("orders-pg-data")
    .AddDatabase("ordersdb");

var cache = builder.AddRedis("cache")
    .WithRedisCommander();

var api = builder.AddProject<Projects.Orders_Api>("orders-api")
    .WithReference(postgres)
    .WithReference(cache)
    .WaitFor(postgres)
    .WaitFor(cache)
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.Orders_Web>("orders-web")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
```

## 2. One-Shot Migration Job Ordering (`WaitForCompletion`)

When running EF Core or Flyway database migrations as a dedicated console project or container, use `WaitForCompletion` so APIs wait until the migration process **exits with code 0** rather than merely opening a socket.

```csharp
var migrations = builder.AddProject<Projects.Orders_Migrations>("orders-migrations")
    .WithReference(postgres)
    .WaitFor(postgres);

var api = builder.AddProject<Projects.Orders_Api>("orders-api")
    .WithReference(postgres)
    .WaitForCompletion(migrations);
```

## 3. Conditional Configuration for Tests vs Local Dev

Accept configuration switches (e.g., `Orders:UseVolumes=false`) so `Aspire.Hosting.Testing` runs stay completely ephemeral while local dev preserves data between restarts.

```csharp
var builder = DistributedApplication.CreateBuilder(args);
var useVolumes = builder.Configuration["Orders:UseVolumes"] != "false";

var pg = builder.AddPostgres("postgres");
if (useVolumes)
    pg.WithDataVolume("orders-pg-data");

var ordersDb = pg.AddDatabase("ordersdb");
builder.Build().Run();
```

## 4. Bad-to-Good Hardening Diff: Missing `WaitFor` & Plaintext Password

```csharp
// [-] BAD: Hardcoded password + API races Postgres startup on every cold boot
var badPg = builder.AddPostgres("postgres").WithEnvironment("POSTGRES_PASSWORD", "P@ssw0rd!");
var badApi = builder.AddProject<Projects.Orders_Api>("api").WithReference(badPg);

// [+] GOOD: Secret parameter + WaitFor readiness sequencing
var secretPwd = builder.AddParameter("postgres-password", secret: true);
var goodPg = builder.AddPostgres("postgres", password: secretPwd);
var goodApi = builder.AddProject<Projects.Orders_Api>("api")
    .WithReference(goodPg)
    .WaitFor(goodPg);
```

## Checklist

- `[+]` Name every resource concisely in lowercase kebab-case (`orders-api`, `ordersdb`) -- names become DNS/service-discovery keys.
- `[+]` Use `WaitFor(...)` for long-running dependencies and `WaitForCompletion(...)` for one-shot migration/seed jobs.
- `[+]` Gate `WithDataVolume(...)` behind a config flag so automated test suites stay isolated and repeatable.
- `[-]` Do not hardcode credentials or machine-specific localhost ports inside `AppHost/Program.cs`.
