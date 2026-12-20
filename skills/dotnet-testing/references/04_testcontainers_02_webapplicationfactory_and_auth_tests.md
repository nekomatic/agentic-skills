# WebApplicationFactory, Auth Handlers, and FakeTimeProvider

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `examples/WeatherForecast/src/WeatherForecast/DatabaseContainer.cs`, `Program.cs`; cross-ref (`WebApplicationFactory`, `FakeTimeProvider`).

## 1. Sharing One Container Across `WebApplicationFactory<Program>`

Start the database container once per test collection/class fixture, then inject its dynamic connection string via `ConfigureAppConfiguration` or `ConfigureTestServices`.

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

public sealed class OrdersApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16.8-alpine")
        .WithDatabase("orders")
        .Build();

    public FakeTimeProvider TimeProvider { get; } =
        new(new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero));

    public Task InitializeAsync() => _postgres.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:OrdersDb", _postgres.GetConnectionString());
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        await _postgres.DisposeAsync().ConfigureAwait(false);
    }
}
```

## 2. Scoped Test Authentication Scheme (Zero Production Bypass)

Register a test-only `AuthenticationHandler<AuthenticationSchemeOptions>` strictly inside `ConfigureTestServices` so production code contains zero `#if DEBUG` auth bypasses.

```csharp
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "TestScheme";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-user-01"),
            new Claim(ClaimTypes.Role, "OrdersWriter")
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
```

## 3. Deterministic Expiry Test Using `FakeTimeProvider`

Advance simulated clock time cleanly instead of sleeping with `Task.Delay`.

```csharp
factory.TimeProvider.Advance(TimeSpan.FromMinutes(16));
using var client = factory.CreateClient();
var response = await client.GetAsync("/v1/tokens/status", TestContext.Current.CancellationToken);
// Assert expired status deterministically without real waiting.
```

## Checklist

- [+] Inject `FakeTimeProvider` via `ConfigureTestServices`, replacing `TimeProvider`.
- [+] Override connection strings via `builder.UseSetting(...)` after container start.
- [+] Keep test authentication handlers strictly in the test project.
- [-] Never add test-mode bypass flags to production auth middleware.
