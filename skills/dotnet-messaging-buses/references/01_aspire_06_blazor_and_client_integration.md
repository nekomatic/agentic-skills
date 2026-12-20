# Aspire Blazor & Typed HttpClient Service Discovery

## Context

`Microsoft.Extensions.ServiceDiscovery` lets Blazor Server, BFF hosts, and backend APIs address peer services by logical Aspire resource name (`https+http://orders-api`) instead of hardcoded URLs or manual `appsettings.json` port tables.

## 1. AppHost Wiring (`WithExternalHttpEndpoints`)

Expose only the edge frontend/BFF with `.WithExternalHttpEndpoints`; keep internal APIs referenced privately via `.WithReference(api)`.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddProject<Projects.Orders_Api>("orders-api");

builder.AddProject<Projects.Orders_Web>("orders-web")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
```

## 2. Typed `HttpClient` Using Logical Discovery URI

`AddServiceDefaults` registers `AddServiceDiscovery` globally on `ConfigureHttpClientDefaults`. Point your typed client's `BaseAddress` to `"https+http://<resource-name>"` -- preferring HTTPS when available and falling back to HTTP for local containers/dev if allowed.

```csharp
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal sealed record OrderDto(Guid Id, string Status);

internal sealed class OrdersApiClient(HttpClient http)
{
    public async Task<OrderDto[]> GetOrdersAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<OrderDto[]>("/orders", ct) ?? [];
}

internal static class WebClientSetup
{
    public static void Configure(WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();

        builder.Services.AddHttpClient<OrdersApiClient>(client =>
        {
            // Logical name matches AddProject(..., "orders-api") in AppHost:
            client.BaseAddress = new Uri("https+http://orders-api");
        });
    }
}
```

> **Production TLS Note**: In Production, change `"https+http://orders-api"` to `"https://orders-api"` (HTTPS only) so service-to-service traffic can never downgrade silently to plaintext HTTP if an endpoint misconfigures TLS.

## 3. Blazor Server Streaming / Cancellation Hygiene

Pass component disposal `CancellationToken` (via `IDisposable` + `CancellationTokenSource`) into typed client calls so navigating away from a Blazor page cancels in-flight backend requests immediately.

```csharp
// In a Blazor component or facade service:
internal sealed class OrdersLoader(OrdersApiClient client) : IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    public Task<OrderDto[]> LoadAsync() => client.GetOrdersAsync(_cts.Token);

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
```

## Checklist

- `[+]` Mark only edge gateways/UI/BFF projects with `.WithExternalHttpEndpoints`; keep internal microservices private.
- `[+]` Use `"https://<service>"` in Production and reserve `"https+http://<service>"` for local development.
- `[+]` Cancel in-flight typed `HttpClient` calls when Blazor components dispose.
- `[-]` Never hardcode `https://localhost:7255` in `OrdersApiClient` or `appsettings.json`.
