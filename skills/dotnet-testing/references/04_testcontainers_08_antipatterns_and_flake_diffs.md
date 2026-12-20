# Anti-Patterns and Flake Hardening Diffs

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `examples/Respawn/tests/Respawn.Tests/RespawnTest.cs` L28/L52/L56, `examples/Flyway/tests/Flyway.Tests/DbFixture.cs` L52/L69; cross-ref.

## 1. `RespawnTest.cs` L28 + L52/L56: Per-Test Init and Sync ADO .NET

### Bad (Recreates Respawner Every Theory Case & Blocks Thread)

```csharp
// Mirrors examples/Respawn/tests/Respawn.Tests/RespawnTest.cs L27-L56
public async Task UsersTableContainsOneUser(string username)
{
    var respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions { DbAdapter = DbAdapter.Postgres });
    await respawner.ResetAsync(_dbConnection);
    // ...
    insertCommand.ExecuteNonQuery();
    var count = Convert.ToInt32(selectCommand.ExecuteScalar());
}
```

### Good (Cached Fixture Respawner + Async Commands)

```csharp
public async Task UsersTableContainsOneUser(string username)
{
    await _fixture.ResetDatabaseAsync(); // Respawner created once in InitializeAsync
    // ...
    await insertCommand.ExecuteNonQueryAsync();
    var count = Convert.ToInt32(await selectCommand.ExecuteScalarAsync());
}
```

## 2. `Flyway/DbFixture.cs` L52 & L69: Unchecked Exit Code & Missing Disposal

### Bad (Silent Migration Failure & Ryuk-Only Cleanup)

```csharp
public Task DisposeAsync() => Task.CompletedTask;

private sealed class MigrationCompleted : IWaitUntil
{
    public Task<bool> UntilAsync(IContainer container) =>
        Task.FromResult(TestcontainersStates.Exited.Equals(container.State));
}
```

### Good (Assert Exit Code 0 & Explicit Reverse-Order Dispose)

```csharp
public async Task InitializeAsync()
{
    await _flyway.StartAsync().ConfigureAwait(false);
    var exitCode = await _flyway.GetExitCodeAsync().ConfigureAwait(false);
    if (exitCode != 0) throw new InvalidOperationException($"Flyway exit {exitCode}");
}

public async Task DisposeAsync()
{
    await _flyway.DisposeAsync().ConfigureAwait(false);
    await _postgres.DisposeAsync().ConfigureAwait(false);
    await _network.DisposeAsync().ConfigureAwait(false);
}
```

## 3. `EF Core InMemory` vs Real Containerized Database

### Bad (Hides SQL Translation, FK, Unique Index, and Transaction Bugs)

```csharp
services.AddDbContext<OrdersDbContext>(o => o.UseInMemoryDatabase("test"));
```

### Good (Real Postgres Container)

```csharp
services.AddDbContext<OrdersDbContext>(o => o.UseNpgsql(_postgres.GetConnectionString()));
```

## 4. `Task.Delay` Flakes vs `FakeTimeProvider`

### Bad (Slow, Flaky Under CI Load)

```csharp
await Task.Delay(TimeSpan.FromSeconds(5));
Assert.True(cache.IsExpired("k1"));
```

### Good (Instant, Deterministic)

```csharp
fakeTime.Advance(TimeSpan.FromSeconds(5));
Assert.True(cache.IsExpired("k1"));
```

## 5. Chicago (Classicist) vs London (Mockist) Balance

| Layer | Preferred Style | Reason |
| --- | --- | --- |
| Domain logic / state machines | Chicago (real objects, zero mocks) | Tests behavior, survives refactoring |
| Repositories / SQL / migrations | Real Testcontainers DB | Catches dialect, index, and concurrency bugs |
| External third-party HTTP/SaaS | Stub `HttpMessageHandler` / emulator | Keeps CI deterministic and offline-safe |
