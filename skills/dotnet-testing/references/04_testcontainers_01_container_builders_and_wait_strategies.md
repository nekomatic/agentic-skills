# Container Builders and Wait Strategies

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `docs/modules/*.md`, `tests/Testcontainers.Commons/CommonImages.cs`, `examples/Flyway/tests/Flyway.Tests/DbFixture.cs`.

## 1. Pinned Image Builder with Deterministic Readiness

Always pin exact tags (or `@sha256:...` digests) so CI runs are reproducible and protected against unexpected major-version breaks.

```csharp
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Testcontainers.PostgreSql;

internal static class PostgresTestContainer
{
    public const string PinnedImage = "postgres:16.8-alpine";

    public static PostgreSqlContainer Create() =>
        new PostgreSqlBuilder(PinnedImage)
            .WithDatabase("orders_test")
            .WithUsername("test_user")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilCommandIsCompleted("pg_isready -U test_user -d orders_test"))
            .Build();
}
```

## 2. Custom HTTP Readiness Wait Strategy

For custom service images, combine port availability with an HTTP readiness probe check and explicit retry/timeout bounds so hung containers fail fast.

```csharp
using System.Net;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

public static IContainer CreateApiContainer(string pinnedImage) =>
    new ContainerBuilder(pinnedImage)
        .WithPortBinding(8080, assignRandomHostPort: true)
        .WithEnvironment("ASPNETCORE_URLS", "http://+:8080")
        .WithWaitStrategy(
            Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(req => req
                    .ForPort(8080)
                    .ForPath("/healthz/ready")
                    .ForStatusCode(HttpStatusCode.OK)))
        .Build();
```

## 3. Explicit `IAsyncLifetime` Disposal and Log Capture

Always dispose containers deterministically inside `DisposeAsync` rather than relying exclusively on Ryuk, and pass a `CancellationToken` or timeout for CI reliability.

```csharp
using DotNet.Testcontainers.Containers;

public sealed class SafeContainerFixture : IAsyncLifetime
{
    public IContainer Container { get; } = PostgresTestContainer.Create();

    public async Task InitializeAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await Container.StartAsync(cts.Token).ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        await Container.DisposeAsync().ConfigureAwait(false);
    }
}
```

## Checklist

- [+] Use pinned tags or digests; centralize image constants in a shared helper (like `CommonImages.cs`).
- [+] Use random host ports (`assignRandomHostPort: true`) so parallel test classes never collide.
- [+] Always bound `StartAsync(cts.Token)` and explicitly call `DisposeAsync`.
- [-] Never hardcode host port `5432` or `:latest` in shared CI fixtures.
