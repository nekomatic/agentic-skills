# Reverse Proxy & API Gateway Routing with `Ocelot` (.NET 8--10)

## Contents

- [1. Overview: `Ocelot` vs `YARP`](#1-overview-ocelot-vs-yarp)
- [2. Minimal Gateway Setup & `ocelot.json`](#2-minimal-gateway-setup--ocelotjson)
- [3. Authentication, Rate Limiting & Aggregation](#3-authentication-rate-limiting--aggregation)
- [4. Service Discovery & Production Hardening](#4-service-discovery--production-hardening)

## 1. Overview: `Ocelot` vs `YARP`

`Ocelot` is a JSON-configured `.NET` API gateway providing route mapping,
load balancing, JWT bearer enforcement, per-route rate limiting, caching,
request aggregation, and Consul/Eureka service discovery.

| Capability | `Ocelot` | `YARP` |
| --- | --- | --- |
| Config model | Primarily `ocelot.json` | JSON / code / dynamic config |
| Rate limiting | Built-in per-route options | Native ASP.NET Core `UseRateLimiter` |
| Request aggregation | Built-in (`Aggregates` + `IDefinedAggregator`) | Custom middleware/BFF |
| Native AOT / perf | Lighter ecosystem; check AOT compatibility | First-party Microsoft high-throughput proxy |

Prefer `YARP` for greenfield high-throughput or Native AOT reverse proxies;
use `Ocelot` when maintaining existing `ocelot.json` gateways or when built-in
route aggregation and Consul providers match current operations.

## 2. Minimal Gateway Setup & `ocelot.json`

Split environment-specific routes into `ocelot.{Environment}.json` and load
TLS-terminating proxy base URLs via `GlobalConfiguration.BaseUrl`.

```csharp
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(
    $"ocelot.{builder.Environment.EnvironmentName}.json",
    optional: false,
    reloadOnChange: true);

builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();
await app.UseOcelot().ConfigureAwait(false);
await app.RunAsync().ConfigureAwait(false);
```

```json
{
  "Routes": [
    {
      "DownstreamPathTemplate": "/api/products/{everything}",
      "DownstreamScheme": "https",
      "DownstreamHostAndPorts": [
        { "Host": "product-service", "Port": 443 }
      ],
      "UpstreamPathTemplate": "/products/{everything}",
      "UpstreamHttpMethod": [ "Get", "Post" ],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": "Bearer"
      },
      "RateLimitOptions": {
        "EnableRateLimiting": true,
        "Period": "1m",
        "PeriodTimespan": 5,
        "Limit": 100
      }
    }
  ],
  "GlobalConfiguration": {
    "BaseUrl": "https://api.example.com",
    "ReRoutesCaseSensitive": false,
    "RateLimitOptions": {
      "DisableRateLimitHeaders": false,
      "HttpStatusCode": 429
    }
  }
}
```

## 3. Authentication, Rate Limiting & Aggregation

- Register JWT Bearer schemes (`options.RequireHttpsMetadata = true`) before
  `await app.UseOcelot()`, and enforce `RouteClaimsRequirement` for role gates
  at the gateway edge.
- Assign unique `Key` values to routes participating in `Aggregates`. In
  custom `IDefinedAggregator` implementations, validate downstream status codes
  and deserialize/serialize JSON with `System.Text.Json` instead of raw string
  interpolation.
- Use `LeastConnection` load balancing for variable-latency services and
  `RoundRobin` for uniform stateless pools.

## 4. Service Discovery & Production Hardening

- Use `Ocelot.Provider.Consul` (`.AddConsul()`) or Eureka in dynamic container
  environments so routes reference `ServiceName` instead of static hostnames.
- Deploy behind a TLS-terminating edge proxy, configure `ForwardedHeaders`
  with explicit `KnownIPNetworks`, and keep `DownstreamScheme` set to `https`
  whenever traversing untrusted networks.
- Apply `FileCacheOptions` (`TtlSeconds`) only on public or properly partitioned
  GET endpoints to prevent cross-tenant cache leakage.
