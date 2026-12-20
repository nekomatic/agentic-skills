# 06. Jobs Scheduling and Workflows

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Scheduled Jobs with Kestrel HTTP/2 Callback](#1-scheduled-jobs-with-kestrel-http2-callback)
- [2. Durable Workflow Hosting and External Events](#2-durable-workflow-hosting-and-external-events)
- [3. Replay-Safe Unit Testing with Mocked WorkflowContext](#3-replay-safe-unit-testing-with-mocked-workflowcontext)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `Dapr.Jobs` for cron or fixed-duration callbacks persisted by the Dapr
scheduler. Use `Dapr.Workflow` for multi-step durable orchestrations with retries,
sub-workflows, external approval events, and replay-safe execution.

## 1. Scheduled Jobs with Kestrel HTTP/2 Callback

When running `--app-protocol grpc` without TLS, Kestrel must explicitly use
`HttpProtocols.Http2`; `Http1AndHttp2` rejects cleartext HTTP/2 (h2c).

```csharp
using System.Text;
using Dapr.Jobs;
using Dapr.Jobs.Extensions;
using Dapr.Jobs.Models;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Required only when using plaintext gRPC callbacks (--app-protocol grpc).
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listen => listen.Protocols = HttpProtocols.Http2);
});

builder.Services.AddDaprJobsClient();

var app = builder.Build();

app.MapDaprScheduledJobHandler(async (string jobName, ReadOnlyMemory<byte> payload, ILogger? logger, CancellationToken ct) =>
{
    var text = Encoding.UTF8.GetString(payload.Span);
    logger?.LogInformation("Executing job {JobName} with payload length {Length}", jobName, text.Length);
    await Task.Yield();
}, TimeSpan.FromSeconds(5));

app.MapPost("/jobs/{name}", async (string name, DaprJobsClient jobs, CancellationToken ct) =>
{
    await jobs.ScheduleJobAsync(
        name,
        DaprJobSchedule.FromDuration(TimeSpan.FromMinutes(1)),
        Encoding.UTF8.GetBytes("sync"),
        repeats: 10,
        cancellationToken: ct);
    var active = await jobs.ListJobsAsync(ct);
    return Results.Accepted(value: new { Job = name, TotalActive = active.Count });
});

app.Run();
```

## 2. Durable Workflow Hosting and External Events

```csharp
using Dapr.Client;
using Dapr.Workflow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateDefaultBuilder(args).ConfigureServices(services =>
{
    services.AddDaprClient();
    services.AddDaprWorkflow(options =>
    {
        options.RegisterWorkflow<ApprovalWorkflow>();
        options.RegisterActivity<ChargeActivity>();
    });
});

// Client starter and external event signaling:
// await workflowClient.ScheduleNewWorkflowAsync(nameof(ApprovalWorkflow), order, instanceId: orderId);
// await workflowClient.WaitForWorkflowStartAsync(orderId);
// await workflowClient.RaiseEventAsync(orderId, "ManagerApproval", true);
// var state = await workflowClient.WaitForWorkflowCompletionAsync(orderId);

internal sealed record ApprovalOrder(string OrderId, decimal Amount);

internal sealed class ApprovalWorkflow : Workflow<ApprovalOrder, bool>
{
    public override async Task<bool> RunAsync(WorkflowContext context, ApprovalOrder input)
    {
        var log = context.CreateReplaySafeLogger<ApprovalWorkflow>();
        log.LogInformation("Awaiting approval for {OrderId}", input.OrderId);
        var approved = await context.WaitForExternalEventAsync<bool>("ManagerApproval", TimeSpan.FromHours(24));
        if (!approved)
        {
            return false;
        }

        return await context.CallActivityAsync<bool>(nameof(ChargeActivity), input);
    }
}

internal sealed class ChargeActivity : WorkflowActivity<ApprovalOrder, bool>
{
    public override Task<bool> RunAsync(WorkflowActivityContext context, ApprovalOrder input) =>
        Task.FromResult(input.Amount > 0);
}
```

## 3. Replay-Safe Unit Testing with Mocked WorkflowContext

```csharp
using Dapr.Workflow;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

internal sealed class ApprovalWorkflowTests
{
    [Fact]
    public async Task Approved_order_calls_charge_activity()
    {
        var mockCtx = new Mock<WorkflowContext>();
        mockCtx.Setup(c => c.CreateReplaySafeLogger<ApprovalWorkflow>())
            .Returns(NullLogger<ApprovalWorkflow>.Instance);
        mockCtx.Setup(c => c.WaitForExternalEventAsync<bool>("ManagerApproval", It.IsAny<TimeSpan>()))
            .ReturnsAsync(true);
        mockCtx.Setup(c => c.CallActivityAsync<bool>(nameof(ChargeActivity), It.IsAny<ApprovalOrder>(), It.IsAny<WorkflowTaskOptions>()))
            .ReturnsAsync(true);

        var ok = await new ApprovalWorkflow().RunAsync(mockCtx.Object, new ApprovalOrder("ord-1", 42m));
        Assert.True(ok);
        mockCtx.Verify(c => c.CallActivityAsync<bool>(nameof(ChargeActivity), It.IsAny<ApprovalOrder>(), It.IsAny<WorkflowTaskOptions>()), Times.Once);
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: non-deterministic DateTime.UtcNow and direct HTTP/DB I/O inside workflow RunAsync breaks replay!
// var now = DateTime.UtcNow;
// await httpClient.PostAsync("https://payments/charge", content);

// GOOD: use deterministic workflow context clock and delegate all I/O to activities.
// var now = context.CurrentUtcDateTime;
// await context.CallActivityAsync<bool>(nameof(ChargeActivity), input);
```

## Checklist

- [+] Set `listen.Protocols = HttpProtocols.Http2` for plaintext gRPC `Dapr.Jobs` callbacks.
- [+] Never call `DateTime.UtcNow`, `Guid.NewGuid`, `Random`, or network I/O directly inside `Workflow.RunAsync`.
- [+] Use `context.CreateReplaySafeLogger<T>` to prevent duplicate log spam on replay.
- [+] Avoid logging sensitive payload contents inside scheduled job handlers.
- [+] Always bound `WaitForExternalEventAsync` with a timeout so workflows do not stall indefinitely.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Jobs/JobsSample/Program.cs`,
`examples/Workflow/WorkflowConsoleApp/Program.cs`, and
`examples/Workflow/WorkflowUnitTest/OrderProcessingTests.cs`.
