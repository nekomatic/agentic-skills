# Respawn Database Reset and Fixture Reuse

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `examples/Respawn/tests/Respawn.Tests/DbFixture.cs`, `RespawnTest.cs`.

## 1. Create `Respawner` Once Per Fixture (After Schema Migration)

Inspecting foreign-key metadata in `Respawner.CreateAsync(...)` is relatively expensive. Create it once inside `IAsyncLifetime.InitializeAsync` after tables exist, then reuse `ResetAsync(...)` before each test.

```csharp
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

public sealed class RespawnDbFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16.8-alpine")
        .WithDatabase("app_test")
        .Build();

    private Respawner? _respawner;

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync().ConfigureAwait(false);
        await ApplySchemaAsync().ConfigureAwait(false);

        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync().ConfigureAwait(false);
        _respawner = await Respawner.CreateAsync(conn, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory", "flyway_schema_history"]
        }).ConfigureAwait(false);
    }

    public async Task ResetDatabaseAsync()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync().ConfigureAwait(false);
        var respawner = _respawner ?? throw new InvalidOperationException("Fixture not initialized.");
        await respawner.ResetAsync(conn).ConfigureAwait(false);
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private async Task ApplySchemaAsync()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS users (
                id SERIAL PRIMARY KEY,
                username TEXT NOT NULL UNIQUE
            );
            """;
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
```

## 2. Async Test Class Using the Shared Fixture

Use async ADO .NET calls (`ExecuteNonQueryAsync`, `ExecuteScalarAsync`) inside `async Task` tests so thread-pool threads are never blocked.

```csharp
using Npgsql;

public sealed class UserRepositoryTests(RespawnDbFixture fixture) : IClassFixture<RespawnDbFixture>
{
    [Theory]
    [InlineData("alice")]
    [InlineData("bob")]
    public async Task Insert_StartsFromCleanState(string username)
    {
        await fixture.ResetDatabaseAsync();

        await using var conn = new NpgsqlConnection(fixture.ConnectionString);
        await conn.OpenAsync();

        await using (var insert = conn.CreateCommand())
        {
            insert.CommandText = "INSERT INTO users (username) VALUES (@username)";
            insert.Parameters.AddWithValue("username", username);
            await insert.ExecuteNonQueryAsync();
        }

        await using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM users";
        var count = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
        Assert.Equal(1, count);
    }
}
```

## Checklist

- [+] Cache `Respawner` once per fixture, ignoring migration history tables.
- [+] Use `await ExecuteNonQueryAsync` / `ExecuteScalarAsync` in async tests.
- [+] Disable parallelization across tests sharing one mutable DB fixture (or isolate per-database).
- [-] Never run `Respawner.CreateAsync(...)` inside every `[Theory]` case.
