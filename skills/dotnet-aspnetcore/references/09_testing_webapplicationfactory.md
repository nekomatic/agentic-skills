# 09. Testing ASP.NET Core with WebApplicationFactory (.NET 8--10)

Build fast, parallel-safe functional tests covering authentication, IDOR
authorization, validation, middleware order, proxy headers, antiforgery, and
time-dependent behavior.

## 1. Isolated `WebApplicationFactory<Program>` with `FakeTimeProvider`

Configure a dedicated `Testing` environment, replace external auth with a
deterministic test scheme, inject `FakeTimeProvider` (from
`Microsoft.Extensions.TimeProvider.Testing`), and never mutate `static` app
state so test classes run safely in parallel:

```csharp
internal sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeTimeProvider Clock { get; } =
        new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            services.AddAuthentication(TestAuthHandler.Scheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.Scheme, _ => { });
        });
    }

    public HttpClient CreateAnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public HttpClient CreateAuthorizedClient(string subjectId, string scope = "orders.write")
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", $"{subjectId}|{scope}");
        return client;
    }
}
```

Expose `public partial class Program;` (or `InternalsVisibleTo`) in the API
project so the test assembly can host `WebApplicationFactory<Program>`.

## 2. Mandatory Negative & Boundary Assertions

| Test Category | Request / Setup | Expected Assertion |
| --- | --- | --- |
| Unauthenticated | `CreateAnonymousClient()` (`AllowAutoRedirect = false`) | `401 Unauthorized` (never `302` HTML `200`) |
| Cross-user IDOR | User B calls GET/PUT/DELETE on User A's resource URL | `403 Forbidden` or `404 Not Found` |
| `.NET 10` Validation | Invalid field, missing required, unmapped JSON property, nullable value type | `400 Bad Request` (`application/problem+json`) |
| Cross-assembly DTO | Invalid payload for DTO defined in referenced project | `400 Bad Request` (catches silent skip trap) |
| Antiforgery | Cookie-authenticated form POST without `X-CSRF-TOKEN` | `400 Bad Request` |
| Compression cap | Malformed or oversized `Content-Encoding: gzip` body | `400 Bad Request` (no `500` crash) |
| API versioning | Request `api-version=1.0` deprecated group | `200 OK` + `api-deprecated-versions` header |
| CORS + Proxy | `OPTIONS` preflight + `X-Forwarded-For` from trusted vs. untrusted IP | Trusted CIDR honored; untrusted ignored |
| Time-sensitive | Advance `factory.Clock.Advance(TimeSpan.FromMinutes(31))` | Expired token / cache / lockout behaves deterministically |
| Content negotiation | `Accept: text/csv` vs. `Accept: application/yaml` | `200 text/csv` vs. `406 Not Acceptable` |

## 3. Why `AllowAutoRedirect = false` Matters

If an API accidentally falls back to cookie login redirect middleware, the
default `HttpClient` follows `302 -> /login` and returns HTML `200 OK`, masking
an authentication bug. Setting `AllowAutoRedirect = false` fails immediately.

## 4. Direct Unit Tests + DI Scope Validation

- Assert concrete `TypedResults` branches (`Assert.IsType<Ok<OrderDto>>(res.Result)`)
  for pure handler unit tests without spinning up `TestServer`.
- Enable `ValidateScopes = true` and `ValidateOnBuild = true` in `Testing` so
  captive scoped dependencies fail test host startup immediately.

## Checklist

- `[ ]` `WebApplicationFactory` disables `AllowAutoRedirect` on API assertions.
- `[ ]` Tests verify `401`, cross-user IDOR (`403`/`404`), `400` validation, and unmapped JSON rejection.
- `[ ]` Test auth handler and fake tokens live strictly inside the test assembly (`Testing` env).
- `[ ]` `FakeTimeProvider` replaces wall-clock time for deterministic expiration tests.
- `[ ]` Zero shared mutable `static` state across parallel test classes.
