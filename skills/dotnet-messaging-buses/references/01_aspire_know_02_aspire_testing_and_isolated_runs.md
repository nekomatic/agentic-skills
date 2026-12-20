# 02. Aspire Integration Testing & Isolated Multi-Worktree Runs (.NET 8--10)

`Aspire.Hosting.Testing` boots your real `AppHost` topology (containers,
service discovery, health checks) inside automated integration tests so HTTP
clients test real wiring without mocking downstream dependencies.

## 1. `DistributedApplicationTestingBuilder` Fixture

Wait explicitly for target resources to enter `KnownResourceStates.Running`
before issuing requests (never use `Task.Delay`!):

```csharp
using Aspire.Hosting;
using Aspire.Hosting.Testing;

public sealed class OrdersAppFixture : IAsyncLifetime
{
    private DistributedApplication? _app;

    public DistributedApplication App =>
        _app ?? throw new InvalidOperationException("Fixture not initialized. Await InitializeAsync first.");

    public async Task InitializeAsync()
    {
        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.OrdersAppHost>();

        appHost.Services.ConfigureHttpClientDefaults(http =>
            http.AddStandardResilienceHandler());

        var app = await appHost.BuildAsync();
        await app.StartAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await app.ResourceNotifications
            .WaitForResourceHealthyAsync("orders-api", cts.Token);

        _app = app;
    }

    public HttpClient CreateApiClient() => App.CreateHttpClient("orders-api");

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
```

## 2. Ephemeral vs. Persistent Test Resources

| Resource Type | Local Dev Loop | Automated CI / Parallel Tests |
| --- | --- | --- |
| Postgres / Redis | Optional `.WithDataVolume(...)` | **Omit** data volumes (clean ephemeral state per run) |
| Mailpit / fake SMTP | Inspect captured mail in UI | Query Mailpit HTTP API for asserted reset/welcome mail |
| External cloud emulators | Azurite / LocalStack container | Pin exact immutable image tags, never `:latest` |

## 3. Isolated Multi-Worktree Runs (`aspire start --isolated`)

When running parallel git worktrees, feature branches, or agentic verification
loops on one developer machine, standard fixed ports collide and corrupt state:

- Use **`aspire start --isolated`** (Aspire CLI) so each worktree receives
 isolated dynamic ports, container names, and dashboard endpoints.
- Capture dashboard/resource logs briefly for startup triage, then cleanly tear
 down the isolated instance before ending the verification step.
- Do **not** commit ephemeral port overrides into `launchSettings.json`.

## 4. Avoiding Test-Host Coupling Traps

- **Trap**: Sharing a single mutable database across parallel test classes
 causes flaky ordering failures. Reset state (`Respawn` or unique tenant IDs)
 or isolate per fixture.
- **Trap**: Waiting only for `WaitForResourceAsync(..., Running)` instead of
 `WaitForResourceHealthyAsync(...)` lets tests hit Kestrel before migrations
 or readiness probes finish.
- **Trap**: Infinite hang on CI startup failure -- always pass a bounded
 `CancellationTokenSource` timeout to `WaitForResourceHealthyAsync`.

## Verification Checklist

- `[ ]` Tests use `WaitForResourceHealthyAsync` with bounded `CancellationToken`.
- `[ ]` Zero `Task.Delay` sleeps used to await container/API readiness.
- `[ ]` Parallel test suites omit persistent named Docker volumes.
- `[ ]` Multi-worktree or agent smoke runs use `aspire start --isolated`.
