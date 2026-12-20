# Flyway One-Shot Migrations and Container Networks

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `examples/Flyway/tests/Flyway.Tests/DbFixture.cs`, `FlywayTest.cs`.

## 1. Shared `INetwork`, `WithResourceMapping`, and `DependsOn`

Connect the database container and the Flyway migration container over a private Docker `INetwork`. Use `WithNetworkAliases` for stable DNS resolution inside the network, and copy SQL migration scripts via `WithResourceMapping`.

```csharp
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Testcontainers.PostgreSql;

public sealed class FlywayDbFixture : IAsyncLifetime
{
    private const string DbAlias = "postgres-db";
    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _postgres;
    private readonly IContainer _flyway;

    public FlywayDbFixture()
    {
        _postgres = new PostgreSqlBuilder("postgres:16.8-alpine")
            .WithNetwork(_network)
            .WithNetworkAliases(DbAlias)
            .Build();

        _flyway = new ContainerBuilder("flyway/flyway:10-alpine")
            .WithResourceMapping(
                source: new DirectoryInfo("migrate"),
                target: "/flyway/sql")
            .WithCommand(
                $"-url=jdbc:postgresql://{DbAlias}/",
                $"-user={PostgreSqlBuilder.DefaultUsername}",
                $"-password={PostgreSqlBuilder.DefaultPassword}",
                "-connectRetries=5",
                "migrate")
            .WithNetwork(_network)
            .DependsOn(_postgres)
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .AddCustomWaitStrategy(
                        new ExitedWaitStrategy(),
                        o => o.WithMode(WaitStrategyMode.OneShot)))
            .Build();
    }

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _flyway.StartAsync().ConfigureAwait(false);
        var exitCode = await _flyway.GetExitCodeAsync().ConfigureAwait(false);
        if (exitCode != 0)
        {
            var (stdout, stderr) = await _flyway.GetLogsAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Flyway failed with exit code {exitCode}.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
        }
    }

    public async Task DisposeAsync()
    {
        // Reverse dependency order: migration -> database -> network.
        await _flyway.DisposeAsync().ConfigureAwait(false);
        await _postgres.DisposeAsync().ConfigureAwait(false);
        await _network.DisposeAsync().ConfigureAwait(false);
    }

    private sealed class ExitedWaitStrategy : IWaitUntil
    {
        public Task<bool> UntilAsync(IContainer container) =>
            Task.FromResult(container.State == TestcontainersStates.Exited);
    }
}
```

## 2. Why Exit Code Verification Matters

`WaitStrategyMode.OneShot` completes as soon as the container reaches `TestcontainersStates.Exited` -- whether Flyway succeeded (`0`) or crashed on a bad SQL syntax error (`1`). Checking `GetExitCodeAsync` immediately surfaces broken migrations with actionable logs.

## Checklist

- [+] Use `DependsOn(_postgres)` so Testcontainers starts PostgreSQL before Flyway.
- [+] Verify `await _flyway.GetExitCodeAsync == 0` and include logs on failure.
- [+] Dispose `_flyway`, `_postgres`, then `_network` in reverse order.
- [-] Do not rely on `return Task.CompletedTask;` inside `DisposeAsync`.
