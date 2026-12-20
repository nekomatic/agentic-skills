# 03. Testcontainers & WebApplicationFactory (.NET 8--10)

## Decision Table

| Approach | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `WebApplicationFactory` + pinned `Testcontainers` (Best Practice) | Verifying real SQL constraints, transactions, RLS, migrations, routing, middleware, and `401`/`403` authZ | Environments lacking Docker for rapid local inner-loop smoke tests | Highest fidelity; MIT license; slower cold boot amortized via Trade-Off |
| Shared `ICollectionFixture` + `Respawn` / tx reset (Trade-Off) | Suites with 10+ DB integration tests needing fast CI runtime | Tests mutating global roles/schemas/singletons without reset | Cuts CI minutes sharply; requires strict per-test isolation |
| SQLite in-memory (fallback note) | Quick local smoke checks when Docker is unavailable | Proving PostgreSQL/SQL Server dialect, locking, JSON columns, or migrations | Fast but diverges from prod SQL semantics |
| `EF Core InMemory` alone (Anti-Pattern) | Never for relational/transaction/constraint verification | Any integration suite | Silent false-greens on broken SQL, FKs, unique indexes, and concurrency |

## Production-Grade Fixture

- Always pin an **exact image tag** (`postgres:17-alpine`, never `:latest`).
- Swap `DbContextOptions` strictly inside `ConfigureWebHost` in `*.Tests`.
- Register `EphemeralDataProtectionProvider` in test hosts so parallel test runs never contend on filesystem key rings.
- Exercise **real HTTP requests** (including negative `401`, `403`, `400`, `422`, and cross-tenant IDOR paths) instead of calling controller/handler methods directly.

```csharp
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

public sealed class OrdersApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine") // Pin explicit tag; never :latest.
        .Build();

    public Task InitializeAsync() => _pg.StartAsync();
    public new Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseNpgsql(_pg.GetConnectionString()));
        });
    }
}
```

## Per-User Test Auth Without Prod Backdoors

Attach test-only auth handlers inside `*.Tests` via `CreateDefaultClient(new TestAuthHandler(userId, role))`. Never weaken Identity password rules or add token-minting shortcuts inside production `Program.cs`.

## Bad -> Good Diff: Fake InMemory DB

```diff
- services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase("orders-test"));
+ services.RemoveAll<DbContextOptions<AppDbContext>>();
+ services.AddDbContext<AppDbContext>(o => o.UseNpgsql(_pg.GetConnectionString()));
```

## Verification Checklist

- [ ] Container image tags pinned explicitly (zero `:latest`).
- [ ] Shared `ICollectionFixture` resets rows (unique IDs, tx rollback, or `Respawn`) so tests pass in any order.
- [ ] Negative authZ (`401`/`403`) and validation (`400`/`422`) paths run through `CreateClient` over real middleware.
- [ ] Zero `EF Core InMemory` relied upon for FK/unique-index/transaction/RLS checks.
- [ ] Zero test-only password relaxations or fake token minters leaked into production assemblies.
