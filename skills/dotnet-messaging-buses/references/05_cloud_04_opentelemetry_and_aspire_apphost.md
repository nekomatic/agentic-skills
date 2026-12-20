# AWS.Messaging: OpenTelemetry & .NET Aspire AppHost

## Context

`AWS.Messaging.Telemetry.OpenTelemetry` exposes
`TracerProviderBuilder.AddAWSMessagingInstrumentation`, which registers
`ITelemetryProvider` (`OpenTelemetryProvider`) and subscribes OpenTelemetry to
the `AWS.Messaging` `ActivitySource` so trace context propagates automatically
across SQS, SNS, and EventBridge hops. For local distributed development,
`.NET Aspire` orchestrates AWS SDK config, CloudFormation dev resources,
Lambda functions, and `.NET 10` publisher/subscriber projects from a single
`AppHost`.

## 1. Enabling OpenTelemetry Tracing in Publisher or Worker

```csharp
using AWS.Messaging.Telemetry.OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddAWSMessageBus(bus =>
{
    var queueUrl = builder.Configuration["AWS:Resources:OrdersQueueUrl"]
        ?? throw new InvalidOperationException("Missing AWS:Resources:OrdersQueueUrl");

    bus.AddSQSPoller(queueUrl);
    bus.AddMessageHandler<OrderCreatedHandler, OrderCreated>("orderCreated");
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("orders-worker"))
    .WithTracing(tracing => tracing
        .AddAWSMessagingInstrumentation()
        .AddOtlpExporter());

await builder.Build().RunAsync();
```

## 2. .NET Aspire `AppHost` Orchestrating AWS Messaging + Lambda

```csharp
using Amazon;

#pragma warning disable CA2252 // AWS Aspire preview APIs require explicit opt-in

var builder = DistributedApplication.CreateBuilder(args);

var awsConfig = builder.AddAWSSDKConfig()
    .WithProfile("default")
    .WithRegion(RegionEndpoint.USWest2);

var awsResources = builder.AddAWSCloudFormationTemplate(
        "MessagingDevResources",
        "app-resources.template")
    .WithReference(awsConfig);

builder.AddAWSLambdaFunction<Projects.OrdersLambda>(
        "OrdersLambda",
        lambdaHandler: "OrdersLambda::OrdersLambda.Function_FunctionHandler_Generated::FunctionHandler")
    .WithReference(awsConfig);

builder.AddDotnetProject("PublisherAPI", "../PublisherAPI")
    .WithBuildEnvironment("TargetFramework", "net10.0")
    .WithReference(awsResources);

builder.AddDotnetProject("SubscriberService", "../SubscriberService")
    .WithBuildEnvironment("TargetFramework", "net10.0")
    .WithReference(awsResources);

builder.Build().Run();
```

## 3. Verifying Instrumentation Source in Integration Tests

```csharp
using System.Diagnostics;
using AWS.Messaging.Telemetry.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;

var exportedActivities = new List<Activity>();

var services = new ServiceCollection();
services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAWSMessagingInstrumentation()
        .AddInMemoryExporter(exportedActivities));

using var provider = services.BuildServiceProvider();
var tracerProvider = provider.GetRequiredService<TracerProvider>();
var telemetryProvider = provider.GetRequiredService<ITelemetryProvider>();

// Assert telemetryProvider is registered and force flush after publishing test messages.
tracerProvider.ForceFlush();
```

## 4. Bad-to-Good Hardening Diff: Console Exporter & Duplicate Consumers

```csharp
// BAD: Shipping ConsoleExporter in production and running two competing
// sample subscribers (SubscriberService + PollyIntegration) against one queue.
tracing
    .AddAWSMessagingInstrumentation()
    .AddConsoleExporter(); // Noisy stdout overhead in containers

// GOOD: Export via OTLP to your collector, keep ConsoleExporter gated to Development,
// and avoid starting duplicate competing workers unintentionally in AppHost.
tracing.AddAWSMessagingInstrumentation();
if (builder.Environment.IsDevelopment())
    tracing.AddConsoleExporter();
else
    tracing.AddOtlpExporter();
```

## Production Checklist

- `[+]` Call `AddAWSMessagingInstrumentation` on **both** publisher APIs and
 consumer workers so parent/child spans link across SQS/SNS hops.
- `[+]` Use `AddOtlpExporter` in production; restrict `AddConsoleExporter`
 to local development.
- `[+]` Remember `AWS.Messaging` keeps message-body tags off traces by default;
 add only non-sensitive metadata (order ID, message type, correlation ID).
- `[+]` Scope Aspire `AppHost` profiles (`WithProfile("default")`) strictly to
 local development -- production deployments must rely on IAM roles / IRSA.

## Attribution

Distilled from `awslabs/aws-dotnet-messaging` (`main @ a4d8057`, Apache-2.0):
`src/AWS.Messaging.Telemetry.OpenTelemetry/TracerProviderBuilderExtensions.cs`,
`sampleapps/PollyIntegration/Program.cs`, and
`sampleapps/AppHost/Program.cs`.
