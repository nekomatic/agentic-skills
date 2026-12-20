# AWS.Messaging.Lambda: Serverless SQS Processing

## Context

When consuming SQS from AWS Lambda instead of a long-running polling worker,
use `AWS.Messaging.Lambda` together with `Amazon.Lambda.Annotations`.
`AddLambdaMessageProcessor` replaces the SQS poller loop, dispatches records
from the incoming `SQSEvent` to the same `IMessageHandler<T>` classes used in
worker services, and returns an `SQSBatchResponse` so Lambda reports **only**
failed record IDs for retry (partial batch failure).

## 1. Lambda Startup Registration

```csharp
using Amazon.Lambda.Annotations;
using AWS.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OrdersLambda;

[LambdaStartup]
internal sealed class Startup
{
    public HostApplicationBuilder ConfigureHostBuilder()
    {
        var builder = new HostApplicationBuilder();

        builder.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Information);
            logging.AddLambdaLogger();
        });

        builder.Services.AddAWSMessageBus(bus =>
        {
            bus.AddMessageHandler<OrderEventHandler, OrderEvent>("orderEvent");

            bus.AddLambdaMessageProcessor(options =>
            {
                // Bound concurrency to match downstream DB pool and Lambda memory.
                options.MaxNumberOfConcurrentMessages = 2;
            });
        });

        return builder;
    }
}
```

## 2. Lambda Entry Function Returning Partial Batch Failures

```csharp
using Amazon.Lambda.Annotations;
using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using AWS.Messaging.Lambda;

[assembly: LambdaSerializer(
    typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace OrdersLambda;

internal sealed class Function(ILambdaMessaging messaging)
{
    [LambdaFunction(Policies = "AWSLambdaSQSQueueExecutionRole")]
    public Task<SQSBatchResponse> FunctionHandler(
        SQSEvent evnt,
        ILambdaContext context)
    {
        return messaging.ProcessLambdaEventWithBatchResponseAsync(evnt, context);
    }
}
```

## 3. Shared Portable Message Handler

```csharp
using AWS.Messaging;
using Microsoft.Extensions.Logging;

namespace OrdersLambda;

internal sealed class OrderEventHandler(ILogger<OrderEventHandler> logger)
    : IMessageHandler<OrderEvent>
{
    public async Task<MessageProcessStatus> HandleAsync(
        MessageEnvelope<OrderEvent> messageEnvelope,
        CancellationToken token = default)
    {
        if (messageEnvelope?.Message is null)
            return MessageProcessStatus.Failed();

        var orderId = messageEnvelope.Message.OrderId;
        logger.LogInformation("Handling order event {OrderId} ({MessageId})",
            orderId, messageEnvelope.Id);

        // Execute idempotent domain update; check token for Lambda remaining-time cancellation.
        await Task.CompletedTask;
        return MessageProcessStatus.Success();
    }
}
```

## 4. Bad-to-Good Hardening Diff: Whole-Batch vs. Partial Batch Failure

```csharp
// BAD: Throwing on a single poison message fails the entire SQS batch,
// causing already-processed sibling records to be redelivered and billed again.
public async Task BadHandler(SQSEvent evnt, ILambdaContext context)
{
    foreach (var record in evnt.Records)
    {
        await ProcessRecordOrThrowAsync(record);
    }
}

// GOOD: Delegate to ILambdaMessaging and return SQSBatchResponse
// with ReportBatchItemFailures enabled on the SQS event source mapping.
public Task<SQSBatchResponse> GoodHandler(SQSEvent evnt, ILambdaContext context)
{
    return messaging.ProcessLambdaEventWithBatchResponseAsync(evnt, context);
}
```

## Production Checklist

- `[+]` Enable `ReportBatchItemFailures` (`FunctionResponseTypes: ["ReportBatchItemFailures"]`)
 on the Lambda SQS event source mapping; returning `SQSBatchResponse` alone has
 no effect without that setting.
- `[+]` Set SQS `VisibilityTimeout` to at least **6x** the Lambda function
 timeout to prevent duplicate deliveries during throttled retries.
- `[+]` Keep `LogLevel.Information` (not `Trace`) in production Lambda to
 control CloudWatch cost and prevent accidental SDK payload logging.
- `[+]` Set `MaxNumberOfConcurrentMessages` conservatively when handlers share
 an RDS connection pool or non-thread-safe resources.
- `[+]` Attach a DLQ (`maxReceiveCount`) to the source SQS queue and alert on
 `ApproximateNumberOfMessagesVisible` > 0.

## Attribution

Distilled from `awslabs/aws-dotnet-messaging` (`main @ a4d8057`, Apache-2.0):
`sampleapps/LambdaMessaging/Startup.cs`,
`sampleapps/LambdaMessaging/Function.cs`, and
`sampleapps/LambdaMessaging/ChatMessageHandler.cs`.
