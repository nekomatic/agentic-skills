# 07. API Versioning, Deprecation & Client Testing

## Contents

- [1. `Asp.Versioning.Http` & RFC 8594 `Sunset` Headers](#1-aspversioninghttp--rfc-8594-sunset-headers)
- [2. Client `DeprecationWarningHandler` & `410 Gone`](#2-client-deprecationwarninghandler--410-gone)
- [3. `WebApplicationFactory` & Test Auth Isolation](#3-webapplicationfactory--test-auth-isolation)
- [4. `FakeTimeProvider` & `StubHttpMessageHandler`](#4-faketimeprovider--stubhttpmessagehandler)
- [5. `Testcontainers` vs. SQLite vs. EF `InMemory`](#5-testcontainers-vs-sqlite-vs-ef-inmemory)
- [6. Essential Client Test Matrix](#6-essential-client-test-matrix)

## 1. `Asp.Versioning.Http` & RFC 8594 `Sunset` Headers

Configure explicit versioning so clients never drift silently onto an assumed
default version:

```csharp
builder.Services.AddApiVersioning(o =>
{
    o.DefaultApiVersion = new ApiVersion(2, 0);
    o.AssumeDefaultVersionWhenUnspecified = false;
    o.ReportApiVersions = true;
});

var v1 = app.MapGroup("/api/v1/orders")
    .HasDeprecatedApiVersion(1, 0)
    .RequireAuthorization()
    .AddEndpointFilter(async (ctx, next) =>
    {
        ctx.HttpContext.Response.Headers["Sunset"] = "Wed, 30 Jun 2027 00:00:00 GMT";
        ctx.HttpContext.Response.Headers.Append(
            "Link", "</api/v2/orders>; rel=\"successor-version\"");
        return await next(ctx);
    });
```

## 2. Client `DeprecationWarningHandler` & `410 Gone`

Attach a transient `DelegatingHandler` checking `Sunset` and `Deprecation`
response headers, logging **only** `request.RequestUri?.GetLeftPart(UriPartial.Path)`
so query-string tokens/PII never reach log aggregators. Keep deprecated `v1`
routes live until per-version OpenTelemetry traffic drops to zero, then return
`410 Gone` on the published schedule.

## 3. `WebApplicationFactory` & Test Auth Isolation

Exercise real routing, middleware ordering, authZ, validation, and JSON
serialization in-process using `WebApplicationFactory<Program>`. Register
`EphemeralDataProtectionProvider` to avoid parallel key-ring lock contention.

```csharp
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public HttpClient CreateUserClient(string userId, string role = "User") =>
        CreateDefaultClient(new TestAuthHeaderHandler(userId, role));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
            services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>());

    private sealed class TestAuthHeaderHandler(string userId, string role) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage req, CancellationToken ct)
        {
            req.Headers.Add("X-Test-User", userId);
            req.Headers.Add("X-Test-Role", role);
            return base.SendAsync(req, ct);
        }
    }
}
```

Keep relaxed password rules, fake token minters, and test auth handlers
strictly inside `*.Tests` projects via `ConfigureWebHost` /
`ConfigureTestServices` -- never compiled into production `Program.cs`.

## 4. `FakeTimeProvider` & `StubHttpMessageHandler`

Inject `TimeProvider.System` in production and advance `FakeTimeProvider` in
unit tests to verify JWT expiry, token refresh windows, `Retry-After` HTTP-date
deltas, and circuit-breaker break durations in microseconds with zero
`Task.Delay` or wall-clock `DateTime.UtcNow` flakiness.

```csharp
var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
var cache = new SlidingTokenCache(clock, TimeSpan.FromMinutes(5));
cache.Set("tok-1");

clock.Advance(TimeSpan.FromMinutes(4));
Assert.True(cache.TryGet(out _));

clock.Advance(TimeSpan.FromMinutes(2));
Assert.False(cache.TryGet(out _));
```

## 5. `Testcontainers` vs. SQLite vs. EF `InMemory`

| Test Backend | Apply When | Do NOT Apply When |
| --- | --- | --- |
| `Testcontainers` (pinned tag, `IClassFixture` + `Respawn`) | Real SQL dialect, migrations, unique constraints, row locks | Using `:latest`, one container per test, or no Docker in CI |
| SQLite in-memory | Fast local relational smoke tests without Docker | Claiming Postgres/SQL Server concurrency or dialect parity |
| EF Core `InMemory` | **Never** for integration or constraint tests | Ignores FKs, transactions, collation, unique indexes, raw SQL |

Always pin exact container tags (e.g., `postgres:16.4-alpine`), never `:latest`.

## 6. Essential Client Test Matrix

- [ ] **Auth-refresh retry test**: Attempt 1 returns `401` or `503`; assert
  attempt 2 carries a **fresh** token/proof (proves retry outer, auth inner).
- [ ] **Concurrency header-bleed test**: Send parallel requests for User A and
  User B; assert zero cross-request `Authorization` or cookie leakage.
- [ ] **`Retry-After` clamping test**: Verify delta `86400` clamps to `<= 30s`,
  HTTP-date parses without throwing, and past/negative dates fall back to jitter.
- [ ] **Unsafe method test**: Verify `POST` without `Idempotency-Key` is not
  retried on timeout or `503`.
- [ ] **Error discrimination test**: Test transport failure (`!IsReceived`),
  HTTP `4xx`/`5xx` (`!IsSuccessStatusCode`), and HTTP `200` malformed JSON
  (`!IsSuccessful`).
- [ ] **Path-only log test**: Assert `?token=secret` does not appear in
  deprecation or error logs.
- [ ] **Cancellation & size-cap test**: Verify canceled `CancellationToken`
  aborts promptly and oversized streams throw before buffering.
