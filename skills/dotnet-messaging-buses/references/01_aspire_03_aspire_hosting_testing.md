# Aspire.Hosting.Testing: Real-Infrastructure Integration Tests

## Context

`Aspire.Hosting.Testing` (`DistributedApplicationTestingBuilder`) boots your real `AppHost` graph inside integration tests with dynamic ports, real containerized dependencies, and built-in readiness waiting (`ResourceNotificationService`). Pattern distilled from `Aaronontheweb/dotnet-skills` (`aspire-integration-testing`, MIT) and `kevintsengtw/dotnet-testing-agent-skills` (MIT).

## 1. Linux File-Watcher Guard (`ModuleInitializer`)

Test suites that start multiple `IHost` instances can exhaust Linux `inotify` watch limits unless config file reload watching is disabled once before tests execute.

```csharp
using System.Runtime.CompilerServices;

internal static class TestEnvironmentInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE", "false");
    }
}
```

## 2. Shared Async Test Fixture

Start the distributed application once per test collection, pass override switches (`UseVolumes=false`) for clean ephemeral runs, wait for target resources to report `KnownResourceStates.Running` (healthy), and resolve clients dynamically via `CreateHttpClient("orders-api")`.

```csharp
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

internal sealed class AspireAppFixture : IAsyncDisposable
{
    private DistributedApplication? _app;

    public DistributedApplication App =>
        _app ?? throw new InvalidOperationException("Fixture not initialized.");

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Orders_AppHost>([
                "Orders:UseVolumes=false",
                "Orders:Environment=IntegrationTest"
            ], ct);

        builder.Services.ConfigureHttpClientDefaults(client =>
            client.AddStandardResilienceHandler());

        _app = await builder.BuildAsync(ct);

        using var startCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        startCts.CancelAfter(TimeSpan.FromMinutes(3));
        await _app.StartAsync(startCts.Token);

        // Wait until the API resource is healthy before any test sends traffic:
        var notifications = _app.Services.GetRequiredService<ResourceNotificationService>();
        await notifications
            .WaitForResourceHealthyAsync("orders-api", startCts.Token);
    }

    public HttpClient CreateApiClient() => App.CreateHttpClient("orders-api");

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }
}
```

## 3. Executing an Integration Test Against Dynamic Ports

```csharp
using System.Net;

internal static class OrdersSmokeTest
{
    public static async Task Get_orders_returns_ok(AspireAppFixture fixture, CancellationToken ct)
    {
        using var http = fixture.CreateApiClient();
        using var response = await http.GetAsync("/orders", ct);

        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"Expected 200 OK, got {(int)response.StatusCode}.");
    }
}
```

## 4. Bad-to-Good Hardening Diff: Hardcoded URL & `Task.Delay` Wait

```csharp
// [-] BAD: Hardcoded port fails in parallel CI; arbitrary Task.Delay flakes on cold image pull
using var badClient = new HttpClient { BaseAddress = new Uri("https://localhost:7001") };
await Task.Delay(5000);

// [+] GOOD: Dynamic endpoint discovery + deterministic health notification wait
await fixture.App.Services.GetRequiredService<ResourceNotificationService>()
    .WaitForResourceHealthyAsync("orders-api", ct);
using var goodClient = fixture.App.CreateHttpClient("orders-api");
```

## Checklist

- `[+]` Pass `UseVolumes=false` (or ephemeral DB config) in test suites so tests never inherit dirty state.
- `[+]` Always bound `StartAsync` and `WaitForResourceHealthyAsync` with an explicit timeout (`CancellationTokenSource`).
- `[+]` Add the `DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false` `ModuleInitializer` to prevent `inotify` exhaustion on Linux CI runners.
- `[-]` Never hardcode `localhost:<port>` inside integration tests.
