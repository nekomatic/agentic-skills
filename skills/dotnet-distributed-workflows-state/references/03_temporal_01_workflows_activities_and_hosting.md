# Temporal Workflows, Activities, Signals/Updates & Hosting DI

## Contents

- [Context](#context)
- [1. Workflow with Signal, Query & Update](#1-workflow-with-signal-query--update)
- [2. Activity & `Temporalio.Extensions.Hosting` Setup](#2-activity--temporalioextensionshosting-setup)
- [3. Authenticated ASP.NET Core Starter Endpoint](#3-authenticated-aspnet-core-starter-endpoint)
- [Checklist](#checklist)

## Context

`temporalio/sdk-dotnet` (`main @ 90a14d2`, MIT) separates durable orchestration (`[Workflow]`) from side-effecting work (`[Activity]`), with first-class `IServiceCollection` integration in `Temporalio.Extensions.Hosting`.

## 1. Workflow with Signal, Query & Update

Use **Signals** for fire-and-forget state notifications, **Queries** for read-only inspection (zero state mutation!), and **Updates** for validated synchronous request/response mutations against a running workflow.

```csharp
using Microsoft.Extensions.Logging;
using Temporalio.Common;
using Temporalio.Exceptions;
using Temporalio.Workflows;

internal sealed record OrderInput(string OrderId, decimal Total);

[Workflow]
internal sealed class OrderFulfillmentWorkflow
{
    private bool _approved;
    private string _status = "AwaitingApproval";

    [WorkflowRun]
    public async Task<string> RunAsync(OrderInput input)
    {
        Workflow.Logger.LogInformation("Workflow started for {OrderId}", input.OrderId);

        // Wait up to 24h using replay-safe durable timer:
        var approvedInTime = await Workflow.WaitConditionAsync(
            () => _approved,
            timeout: TimeSpan.FromHours(24));

        if (!approvedInTime)
        {
            _status = "Expired";
            return _status;
        }

        _status = "Charging";
        var receipt = await Workflow.ExecuteActivityAsync(
            (PaymentActivities act) => act.ChargeAsync(input.OrderId, input.Total),
            new ActivityOptions
            {
                StartToCloseTimeout = TimeSpan.FromSeconds(30),
                RetryPolicy = new RetryPolicy
                {
                    MaximumAttempts = 5,
                    InitialInterval = TimeSpan.FromSeconds(1),
                    BackoffCoefficient = 2.0f,
                    NonRetryableErrorTypes = ["InvalidCardException"]
                }
            });

        _status = $"Completed:{receipt}";
        return _status;
    }

    [WorkflowSignal]
    public Task ApproveAsync()
    {
        _approved = true;
        return Task.CompletedTask;
    }

    [WorkflowQuery]
    public string GetStatus() => _status;

    [WorkflowUpdate]
    public Task<string> ApproveWithAuditAsync(string approverId)
    {
        _approved = true;
        _status = $"ApprovedBy:{approverId}";
        return Task.FromResult(_status);
    }

    [WorkflowUpdateValidator(nameof(ApproveWithAuditAsync))]
    public void ValidateApprover(string approverId)
    {
        if (string.IsNullOrWhiteSpace(approverId))
            throw new ApplicationFailureException("Approver ID is required.", errorType: "InvalidApprover");
    }
}
```

## 2. Activity & `Temporalio.Extensions.Hosting` Setup

Register activities with DI so they can safely inject `HttpClient` factories, `DbContext` (scoped), or repositories. Every network/DB side effect belongs inside `[Activity]`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Temporalio.Activities;
using Temporalio.Client;
using Temporalio.Extensions.Hosting;

internal sealed class PaymentActivities(HttpClient http)
{
    [Activity]
    public async Task<string> ChargeAsync(string orderId, decimal amount)
    {
        // Forward ActivityExecutionContext.Current.CancellationToken to I/O:
        var ct = ActivityExecutionContext.Current.CancellationToken;
        _ = await http.PostAsync($"/charges/{orderId}?amount={amount}", content: null, ct);
        return $"rcpt-{orderId}";
    }
}

internal static class TemporalHostSetup
{
    public static void Configure(HostApplicationBuilder builder)
    {
        builder.Services.AddHttpClient<PaymentActivities>();

        builder.Services.AddHostedTemporalClient(
            clientTargetHost: builder.Configuration["Temporal:Address"] ?? "localhost:7233",
            clientNamespace: builder.Configuration["Temporal:Namespace"] ?? "default");

        builder.Services.AddTemporalWorker(
            clientTargetHost: builder.Configuration["Temporal:Address"] ?? "localhost:7233",
            clientNamespace: builder.Configuration["Temporal:Namespace"] ?? "default",
            taskQueue: "orders-v1")
            .AddWorkflow<OrderFulfillmentWorkflow>()
            .AddScopedActivities<PaymentActivities>();
    }
}
```

## 3. Authenticated ASP.NET Core Starter Endpoint

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Temporalio.Client;

internal static class WorkflowStarterEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/orders", async (
            OrderInput input,
            ITemporalClient client,
            CancellationToken ct) =>
        {
            var handle = await client.StartWorkflowAsync(
                (OrderFulfillmentWorkflow wf) => wf.RunAsync(input),
                new WorkflowOptions(id: $"order-{input.OrderId}", taskQueue: "orders-v1"));

            return Results.Accepted($"/orders/{handle.Id}", new { handle.Id, handle.ResultRunId });
        }).RequireAuthorization("Orders.Create");
    }
}
```

## Checklist

- `[+]` Use `AddScopedActivities<T>` when activities depend on scoped services (e.g., EF Core `DbContext`).
- `[+]` Make activities **idempotent** using `orderId` or `ActivityExecutionContext.Current.Info.ActivityId` because Temporal retries transient failures.
- `[+]` Always attach `.RequireAuthorization(...)` to endpoints starting or signaling workflows.
