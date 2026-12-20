# 01. Core Hosting Pipelines, Lifecycle & Dependency Injection (.NET 8--10)

Understand the three distinct ASP.NET Core pipelines and DI lifetime safety
before writing custom hosting, transport, or background code.

## 1. The Three Distinct Pipelines

| Pipeline Layer | Delegate / Type | Operates On | Best For | Avoid For |
| --- | --- | --- | --- | --- |
| HTTP Request Pipeline | `RequestDelegate` (`IMiddleware`) | Parsed `HttpContext` | Auth, CORS, headers, ProblemDetails, caching, rate limits | Raw TCP framing |
| Kestrel Connection Pipeline | `ConnectionDelegate` | `ConnectionContext`, `IDuplexPipe` | L4/L7 routing, TLS/SNI checks, custom protocols | JSON DTO validation |
| I/O Byte Pipeline | `PipeReader` / `PipeWriter` | `ReadOnlySequence<byte>` | Zero-copy streaming body parsing and framing | Cross-cutting route policies |

Inspect connection metadata inside HTTP middleware through
`IHttpConnectionFeature` without blocking on sockets. Attach transport guards
beneath HTTP parsing via `listen.Use(...)` inside `ConfigureKestrel`:

```csharp
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ListenLocalhost(5001, listen =>
    {
        listen.UseHttps();
        listen.Use(next => async connection =>
        {
            using var scope = logger.BeginScope("ConnId={ConnId}", connection.ConnectionId);
            await next(connection);
        });
    });
});
```

## 2. Host Builder Selection & TLS Boundary

- `WebApplication.CreateBuilder(args)`: Default JIT host with IIS integration,
  EventLog, regex route constraints, and reflection JSON defaults.
- `WebApplication.CreateSlimBuilder(args)`: Minimal AOT-ready host omitting IIS,
  EventLog, regex route constraints, and HTTPS defaults. Terminate TLS at a
  verified ingress/service mesh OR explicitly invoke
  `builder.WebHost.UseKestrelHttpsConfiguration()`.
- `WebApplication.CreateEmptyBuilder(...)`: Bare container for specialized
  proxies and embedded HTTP listeners.

## 3. DI Lifetime Validation & `IServiceScopeFactory`

Always validate scopes and service graph construction in Development and CI so
captive scoped dependencies fail fast instead of corrupting production traffic:

```csharp
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = builder.Environment.IsDevelopment();
    options.ValidateOnBuild = true;
});
```

Never capture `HttpContext`, `DbContext`, or scoped services inside
fire-and-forget `Task.Run(...)` closures. Enqueue compact value messages into a
bounded `Channel<T>` and process them inside a `BackgroundService` creating an
isolated DI scope per item:

```csharp
internal sealed class AuditWorker(
    ChannelReader<AuditEvent> reader,
    IServiceScopeFactory scopeFactory,
    ILogger<AuditWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sink = scope.ServiceProvider.GetRequiredService<IAuditSink>();
                await sink.WriteAsync(item, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Audit write failed for {EventId}", item.EventId);
            }
        }
    }
}
```

## 4. Outbound `DelegatingHandler` Symmetry

Outbound `IHttpClientFactory` pipelines mirror server `RequestDelegate`
middleware. Propagate W3C trace/correlation IDs symmetrically across hops:

```csharp
internal sealed class CorrelationHeaderHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? accessor.HttpContext?.TraceIdentifier;
        if (!string.IsNullOrEmpty(traceId))
        {
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", traceId);
        }
        return base.SendAsync(request, cancellationToken);
    }
}
```

## 5. Conditional Compile-Time DI (`Pure.DI`)

| Apply Only When `[+]` | Do NOT Apply When `[-]` | Trade-Off |
| --- | --- | --- |
| Strict Native AOT / ultra-low cold-start services wanting compile-time lifetime checks | Heavy reliance on third-party libraries registering dynamic open generics via `IServiceCollection` | Zero reflection & cycle errors at build time, higher learning curve |

## Checklist

- `[ ]` L4/TLS work runs in `ConnectionDelegate`; HTTP policies run in `RequestDelegate`.
- `[ ]` `ValidateOnBuild = true` runs in CI and `ValidateScopes = true` in Development/Testing.
- `[ ]` Background work uses bounded `Channel<T>` + `BackgroundService` + `IServiceScopeFactory.CreateAsyncScope`.
- `[ ]` Zero `HttpContext` or scoped `DbContext` captures inside `Task.Run` / `Task.WhenAll`.
- `[ ]` `CreateSlimBuilder` explicitly configures TLS or documents verified ingress termination.
