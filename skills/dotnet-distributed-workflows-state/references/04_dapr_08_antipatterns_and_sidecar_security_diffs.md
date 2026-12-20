# 08. Antipatterns and Sidecar Security Diffs

## Contents

- [Context: Sidecar Trust Boundary](#context-sidecar-trust-boundary)
- [1. Missing dapr-api-token Authentication](#1-missing-dapr-api-token-authentication)
- [2. Raw Header and Payload Logging](#2-raw-header-and-payload-logging)
- [3. Unnecessary Sidecar on Pure .NET Apps](#3-unnecessary-sidecar-on-pure-net-apps)
- [4. Missing DeadLetterTopic and Unbounded Retries](#4-missing-deadlettertopic-and-unbounded-retries)
- [5. Sidecar Security Review Checklist](#5-sidecar-security-review-checklist)
- [Upstream Attribution](#upstream-attribution)

## Context: Sidecar Trust Boundary

Every Dapr building block routes traffic across a local HTTP/gRPC hop between
the app and its sidecar (`daprd`). Without `DAPR_API_TOKEN`, app-callback auth,
and header redaction, any co-located workload or debug log can impersonate the
sidecar or leak credentials.

## 1. Missing dapr-api-token Authentication

```csharp
using Dapr.Client;

// BAD: creates a DaprClient without attaching DAPR_API_TOKEN and skips callback header checks.
var badClient = new DaprClientBuilder().Build();

// GOOD: binds DAPR_API_TOKEN from environment/secret store and validates APP_API_TOKEN on callbacks.
var daprApiToken = Environment.GetEnvironmentVariable("DAPR_API_TOKEN")
    ?? throw new InvalidOperationException("DAPR_API_TOKEN must be configured in production.");

var goodClient = new DaprClientBuilder()
    .UseDaprApiToken(daprApiToken)
    .Build();

// App callback middleware (compare in constant time):
// var expected = Encoding.UTF8.GetBytes(appApiToken);
// var provided = Encoding.UTF8.GetBytes(ctx.Request.Headers["dapr-api-token"].ToString());
// if (!CryptographicOperations.FixedTimeEquals(expected, provided)) { ctx.Response.StatusCode = 401; return; }
```

## 2. Raw Header and Payload Logging

```csharp
using Microsoft.Extensions.Logging;

// BAD: dumps every inbound header (including dapr-api-token, Authorization, cookies) and raw event body.
void LogBad(ILogger logger, HttpRequest request, string rawBody)
{
    foreach (var header in request.Headers)
    {
        logger.LogInformation("Header {Key}={Value}", header.Key, header.Value.ToString());
    }
    logger.LogInformation("Body: {Body}", rawBody);
}

// GOOD: logs only non-sensitive correlation metadata with strict allow-listing.
void LogGood(ILogger logger, HttpRequest request, int bodyLength)
{
    var traceId = request.Headers["traceparent"].ToString();
    var ceId = request.Headers["ce-id"].ToString();
    logger.LogInformation("Received callback trace={TraceId} ceId={EventId} bytes={Length}", traceId, ceId, bodyLength);
}
```

## 3. Unnecessary Sidecar on Pure .NET Apps

Adding a Dapr sidecar adds an extra process per pod, localhost serialization
overhead, port allocation, and sidecar version management.

| Scenario | Recommended Choice | Why |
| --- | --- | --- |
| Polyglot services needing portable pub/sub, state, secrets | `[+]` Dapr sidecar | Eliminates per-language SDK drift |
| Single `.NET` app calling Postgres + Redis directly | `[-]` Skip Dapr | Use EF Core / `StackExchange.Redis` directly |
| `.NET` microservices needing broker outbox | `[-]` Skip Dapr | Prefer `MassTransit` or `NATS net` |
| Pure `.NET` stateful actors without polyglot callers | `[-]` Consider Orleans | Prefer `orleans` for lower hop latency |
| `.NET` app needing durable workflows across runtimes | `[+]` Dapr Workflows or Temporal | Match ops maturity to team skills |

## 4. Missing DeadLetterTopic and Unbounded Retries

```csharp
// BAD: unhandled exception or unconditional Retry loops poison messages indefinitely.
// [DaprTopic("pubsub", "invoices")]
// public Task<TopicResponseAction> HandleAsync(Invoice m, TopicContext c, CancellationToken ct) =>
//     Task.FromResult(TopicResponseAction.Retry);

// GOOD: explicit DeadLetterTopic + distinguish permanent validation errors (Drop) from transient errors (Retry).
// [DaprTopic("pubsub", "invoices", DeadLetterTopic = "invoices-dlq")]
// if (!IsValid(m)) return Task.FromResult(TopicResponseAction.Drop);
```

## 5. Sidecar Security Review Checklist

- [+] Set `DAPR_API_TOKEN` for app-to-sidecar calls and verify `APP_API_TOKEN` via `CryptographicOperations.FixedTimeEquals` on sidecar-to-app callbacks.
- [+] Never log `dapr-api-token`, `Authorization`, `Cookie`, secret values, or unredacted CloudEvent payloads.
- [+] Never expose `MapActorsHandlers`, `MapSubscribeHandler`, or `MapDaprScheduledJobHandler` on public ingress routes.
- [+] Do not return `GetSecretAsync` or `GetBulkSecretAsync` directly from HTTP endpoints.
- [+] Configure `DeadLetterTopic` on every `[DaprTopic]` and `DaprSubscriptionOptions`.
- [+] Keep `Dapr.Client` instances registered as singletons via DI (`AddDaprClient` / `AddDaprStateManagementClient`) instead of creating per request.
- [+] Remove the Dapr sidecar entirely if the workload is a pure `.NET` service that only wraps one fixed database or broker.

## Upstream Attribution

Security patterns grounded statically in `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Workflow/WorkflowConsoleApp/Program.cs` (`UseDaprApiToken`),
`examples/Messaging/03-RoutingAndDeadLetter/Handlers.cs`,
`examples/Messaging/07-DynamicStreaming/DynamicSubscriberService.cs`, and
`examples/SecretManagement/SecretManagementSample/Program.cs`.
