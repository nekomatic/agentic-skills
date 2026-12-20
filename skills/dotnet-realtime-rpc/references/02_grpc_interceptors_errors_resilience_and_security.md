# 02: gRPC Interceptors, Rich Errors, Retries, LB & Security (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `grpc/grpc-dotnet` (`master @ 7c1a477`, Apache-2.0)

## Contents

- [1. Server & Client Interceptors with Context Propagation](#1-server--client-interceptors-with-context-propagation)
- [2. Rich Errors & Field Validation (Google.Rpc.Status)](#2-rich-errors--field-validation-googlerpcstatus)
- [3. Retries, Deadlines & Client-Side Load Balancing](#3-retries-deadlines--client-side-load-balancing)
- [4. JWT Bearer & Mutual TLS (mTLS) Security](#4-jwt-bearer--mutual-tls-mtls-security)
- [5. Bad-to-Good Hardening Diffs & Checklist](#5-bad-to-good-hardening-diffs--checklist)

## 1. Server & Client Interceptors with Context Propagation

Use `Interceptor` subclasses for structured logging, correlation ID forwarding,
and timing metrics. Never log raw `RequestHeaders` (which can carry
`authorization` or cookies) or full protobuf payloads. Register overrides for
all call shapes (`Unary`, `ClientStreaming`, `ServerStreaming`,
`DuplexStreaming`) when auditing streams too.

```csharp
using System.Diagnostics;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Logging;

internal sealed class CorrelationServerInterceptor(ILogger<CorrelationServerInterceptor> logger)
    : Interceptor
{
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var correlationId = context.RequestHeaders.GetValue("x-correlation-id")
            ?? Activity.Current?.TraceId.ToString()
            ?? "none";
        var start = Stopwatch.GetTimestamp();

        try
        {
            return await continuation(request, context);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(
                "gRPC {Method} failed with {Status} (corr={CorrelationId})",
                context.Method, ex.StatusCode, correlationId);
            throw;
        }
        finally
        {
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            logger.LogInformation(
                "gRPC {Method} completed in {ElapsedMs:F1}ms (corr={CorrelationId})",
                context.Method, elapsedMs, correlationId);
        }
    }
}
```

Client interceptor plus intermediate-hop deadline/cancellation propagation:

```csharp
using Grpc.Core;
using Grpc.Core.Interceptors;

internal sealed class CorrelationClientInterceptor : Interceptor
{
    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var headers = context.Options.Headers ?? new Metadata();
        if (headers.Get("x-correlation-id") is null)
        {
            headers.Add("x-correlation-id", Guid.NewGuid().ToString("N"));
        }

        var nextOptions = context.Options.WithHeaders(headers);
        var nextContext = new ClientInterceptorContext<TRequest, TResponse>(
            context.Method, context.Host, nextOptions);
        return continuation(request, nextContext);
    }
}

// Intermediate service DI wiring:
// builder.Services.AddGrpc(o => o.Interceptors.Add<CorrelationServerInterceptor>());
// builder.Services.AddGrpcClient<Inventory.InventoryClient>(o => o.Address = uri)
//     .AddInterceptor<CorrelationClientInterceptor>()
//     .EnableCallContextPropagation(o => o.SuppressContextNotFoundErrors = false);
```

## 2. Rich Errors & Field Validation (Google.Rpc.Status)

Install `Grpc.StatusProto` on both server and client to transmit
machine-readable `Google.Rpc.Status` payloads with `BadRequest.FieldViolation`
entries. Keep descriptions free of table names, SQL text, secrets, or PII.

```csharp
using System.Runtime.CompilerServices;
using Google.Protobuf.WellKnownTypes;
using Google.Rpc;
using Grpc.Core;

internal static class GrpcFieldGuard
{
    public static void RequireNonEmpty(
        string? value,
        [CallerArgumentExpression(nameof(value))] string? field = null)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var status = new Google.Rpc.Status
        {
            Code = (int)Code.InvalidArgument,
            Message = "Request validation failed.",
            Details =
            {
                Any.Pack(new BadRequest
                {
                    FieldViolations =
                    {
                        new BadRequest.Types.FieldViolation
                        {
                            Field = field ?? "unknown",
                            Description = "Value must not be empty."
                        }
                    }
                })
            }
        };

        throw status.ToRpcException();
    }
}
```

Client unpacking (always handle `richStatus is null` for proxy-generated errors):

```csharp
using Google.Rpc;
using Grpc.Core;

public static async Task<IReadOnlyList<string>> CallWithErrorDetailsAsync(
    Orders.OrdersClient client,
    CreateOrderRequest request,
    CancellationToken ct)
{
    try
    {
        await client.CreateOrderAsync(
            request,
            deadline: DateTime.UtcNow.AddSeconds(5),
            cancellationToken: ct);
        return [];
    }
    catch (RpcException ex)
    {
        var richStatus = ex.GetRpcStatus();
        var badRequest = richStatus?.GetDetail<BadRequest>();
        if (badRequest is null)
        {
            return [$"{ex.StatusCode}: {ex.Status.Detail}"];
        }

        return badRequest.FieldViolations
            .Select(v => $"{v.Field}: {v.Description}")
            .ToArray();
    }
}
```

## 3. Retries, Deadlines & Client-Side Load Balancing

Scope `RetryPolicy` strictly to explicit **idempotent** methods (never
`MethodName.Default` over mutating writes), retry `StatusCode.Unavailable`
only with `BackoffMultiplier > 1`, and bound every call with a deadline that
covers the retry budget. Pair `dns:///` headless service discovery with a
bounded `DnsResolverFactory` refresh interval.

```csharp
using Grpc.Core;
using Grpc.Net.Client.Balancer;
using Grpc.Net.Client.Configuration;
using Microsoft.Extensions.DependencyInjection;

builder.Services.AddSingleton<ResolverFactory>(_ =>
    new DnsResolverFactory(refreshInterval: TimeSpan.FromSeconds(30)));

builder.Services.AddGrpcClient<Orders.OrdersClient>(options =>
{
    options.Address = new Uri("dns:///orders-headless:5001");
})
.ConfigureChannel(channel =>
{
    channel.Credentials = ChannelCredentials.SecureSsl;
    channel.ServiceConfig = new ServiceConfig
    {
        LoadBalancingConfigs = { new RoundRobinConfig() },
        MethodConfigs =
        {
            new MethodConfig
            {
                Names = { new MethodName { Service = "orders.Orders", Method = "GetOrder" } },
                RetryPolicy = new RetryPolicy
                {
                    MaxAttempts = 4,
                    InitialBackoff = TimeSpan.FromMilliseconds(200),
                    MaxBackoff = TimeSpan.FromSeconds(2),
                    BackoffMultiplier = 2.0,
                    RetryableStatusCodes = { StatusCode.Unavailable }
                }
            }
        }
    };
});
```

Reading retry attempt counts from response metadata:

```csharp
using var call = client.GetOrderAsync(
    new GetOrderRequest { OrderId = orderId },
    deadline: DateTime.UtcNow.AddSeconds(5),
    cancellationToken: ct);

var reply = await call.ResponseAsync;
var headers = await call.ResponseHeadersAsync;
var attempts = int.TryParse(headers.GetValue("grpc-previous-rpc-attempts"), out var n) ? n : 0;
```

## 4. JWT Bearer & Mutual TLS (mTLS) Security

Use JWT Bearer authentication for user-delegated or OAuth2 service calls and
mTLS client certificates for workload-to-workload identity. Never transmit
`CallCredentials` bearer tokens over plaintext HTTP/2 (`h2c`).

```csharp
using Grpc.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

builder.Services.AddGrpc();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters.ValidateAudience = true;
    });
builder.Services.AddAuthorization();

[Authorize(Policy = "tickets.write")]
internal sealed class TicketerService : Ticketer.TicketerBase
{
    public override Task<BuyTicketsResponse> BuyTickets(
        BuyTicketsRequest request,
        ServerCallContext context)
    {
        var subject = context.GetHttpContext().User.FindFirst("sub")?.Value;
        return Task.FromResult(new BuyTicketsResponse { Success = subject is not null });
    }
}
```

Mutual TLS server and `.NET 9/10` client certificate loading:

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authentication.Certificate;
using Microsoft.AspNetCore.Server.Kestrel.Https;

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ConfigureHttpsDefaults(https =>
    {
        https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
    });
});
builder.Services.AddAuthentication(CertificateAuthenticationDefaults.AuthenticationScheme)
    .AddCertificate(options =>
    {
        options.AllowedCertificateTypes = CertificateTypes.Chained;
        options.RevocationMode = X509RevocationMode.Online;
    });

var clientCert = X509CertificateLoader.LoadPkcs12FromFile(
    builder.Configuration["Tls:ClientCertPath"]
        ?? throw new InvalidOperationException("Missing config key 'Tls:ClientCertPath'."),
    builder.Configuration["Tls:ClientCertPassword"]);
var handler = new SocketsHttpHandler();
handler.SslOptions.ClientCertificates = [clientCert];
```

## 5. Bad-to-Good Hardening Diffs & Checklist

```diff
- // BAD: Logs headers/payloads, disables TLS validation, global non-idempotent retries.
- logger.LogInformation("Headers={Headers} Body={Request}", context.RequestHeaders, request);
- handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
- options.TokenValidationParameters.ValidateAudience = false;
- Names = { MethodName.Default }, RetryableStatusCodes = { StatusCode.Unavailable, StatusCode.Internal }
+ // GOOD: Correlation ID only, strict TLS/Audience, explicit idempotent retry target.
+ logger.LogInformation("Method={Method} Status={Status} Corr={CorrelationId}", context.Method, status, corr);
+ options.RequireHttpsMetadata = true;
+ options.TokenValidationParameters.ValidateAudience = true;
+ Names = { new MethodName { Service = "orders.Orders", Method = "GetOrder" } },
+ RetryableStatusCodes = { StatusCode.Unavailable }
```

- [ ] Interceptors log method, status, duration, and correlation ID only (zero raw headers/payloads).
- [ ] Intermediate gRPC hops enable `EnableCallContextPropagation` with `SuppressContextNotFoundErrors = false`.
- [ ] `Google.Rpc.Status` field violations contain zero internal schema, secret, or PII strings.
- [ ] `RetryPolicy` targets explicit idempotent methods with `BackoffMultiplier > 1` and `Unavailable` only.
- [ ] `dns:///` load balancing sets a finite `DnsResolverFactory` refresh interval.
- [ ] JWT validation enforces `RequireHttpsMetadata = true` and `ValidateAudience = true`; never hardcode dev signing keys.
- [ ] mTLS uses `X509CertificateLoader` (`.NET 9/10`), `CertificateTypes.Chained`, and `X509RevocationMode.Online`.
