# AWS.Messaging: Polly v8 Backoff & Retry Policies

## Context

`AWS.Messaging` wraps SQS polling calls through `IBackoffHandler`. Out of the
box you can select capped exponential backoff via
`ConfigureBackoffPolicy(o => o.UseCappedExponentialBackoff(...))`. When you need
custom jitter, timeout enforcement, circuit breakers, or centralized telemetry,
register a custom `IBackoffHandler` backed by Polly v8's
`ResiliencePipelineProvider<string>`.

## 1. Custom Polly v8 `IBackoffHandler`

```csharp
using AWS.Messaging.Configuration;
using AWS.Messaging.Services.Backoff;
using Polly;
using Polly.Registry;

namespace WorkerMessaging;

internal sealed class PollyBackoffHandler(
    ResiliencePipelineProvider<string> pipelineProvider) : IBackoffHandler
{
    public const string PipelineName = "sqs-poller-backoff";

    public async Task<T> BackoffAsync<T>(
        Func<Task<T>> task,
        SQSMessagePollerConfiguration configuration,
        CancellationToken token)
    {
        var pipeline = pipelineProvider.GetPipeline(PipelineName);
        return await pipeline.ExecuteAsync(
            async ct => await task.Invoke(),
            token);
    }
}
```

## 2. Host Registration: Polly Pipeline + `TryAddSingleton<IBackoffHandler,...>`

```csharp
using AWS.Messaging.Services.Backoff;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Polly;
using Polly.Retry;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddResiliencePipeline(PollyBackoffHandler.PipelineName, pipeline =>
{
    pipeline
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 5,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromMilliseconds(500),
            MaxDelay = TimeSpan.FromSeconds(30)
        })
        .AddTimeout(TimeSpan.FromSeconds(10));
});

// Register custom IBackoffHandler before AddAWSMessageBus so TryAddSingleton wins.
builder.Services.TryAddSingleton<IBackoffHandler, PollyBackoffHandler>();

builder.Services.AddAWSMessageBus(bus =>
{
    var queueUrl = builder.Configuration["AWS:Resources:OrdersQueueUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrdersQueueUrl");

    bus.AddSQSPoller(queueUrl);
    bus.AddMessageHandler<OrderCreatedHandler, OrderCreated>("orderCreated");
});

await builder.Build().RunAsync();
```

## 3. Built-In Capped Exponential Backoff (No Custom Handler Needed)

```csharp
builder.Services.AddAWSMessageBus(bus =>
{
    var queueUrl = builder.Configuration["AWS:Resources:OrdersQueueUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrdersQueueUrl");

    bus.AddSQSPoller(queueUrl);
    bus.AddMessageHandler<OrderCreatedHandler, OrderCreated>("orderCreated");

    bus.ConfigureBackoffPolicy(options =>
    {
        options.UseCappedExponentialBackoff(cfg =>
        {
            cfg.CapBackoffTime = 60;
        });
    });
});
```

## 4. Bad-to-Good Hardening Diff: Tight Polling vs. Jittered Backoff

```csharp
// BAD: Unbounded constant retry without jitter creates thundering-herd spikes
// against SQS during regional throttling or downstream outages.
pipeline.AddRetry(new RetryStrategyOptions
{
    MaxRetryAttempts = 10,
    BackoffType = DelayBackoffType.Constant,
    UseJitter = false,
    Delay = TimeSpan.FromMilliseconds(100)
});

// GOOD: Bounded exponential backoff with jitter + per-attempt timeout
// spreads recovery traffic and cancels hung HTTP calls cleanly.
pipeline
    .AddRetry(new RetryStrategyOptions
    {
        MaxRetryAttempts = 5,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        Delay = TimeSpan.FromMilliseconds(500),
        MaxDelay = TimeSpan.FromSeconds(30)
    })
    .AddTimeout(TimeSpan.FromSeconds(10));
```

## Production Checklist

- `[+]` Register `TryAddSingleton<IBackoffHandler, PollyBackoffHandler>`
 **before** `AddAWSMessageBus(...)` so DI uses your handler instead of the
 framework default.
- `[+]` Always enable `UseJitter = true` in Polly retry options to prevent
 synchronized retry storms across replicas.
- `[+]` Keep per-attempt timeout shorter than the SQS long-poll + handler
 budget so cancellation tokens propagate cleanly during shutdown.
- `[+]` Do not use retry pipelines to mask non-transient poison messages;
 let permanent deserialization/validation failures return
 `MessageProcessStatus.Failed` to reach the DLQ.

## Attribution

Distilled from `awslabs/aws-dotnet-messaging` (`main @ a4d8057`, Apache-2.0):
`sampleapps/PollyIntegration/PollyBackoffHandler.cs`,
`sampleapps/PollyIntegration/Program.cs`, and
`sampleapps/SubscriberService/Program.cs`.
