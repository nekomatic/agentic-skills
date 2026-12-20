# WorkflowStreams & SystemNexus Code Generation

## Context

`temporalio/sdk-dotnet` (`main @ 90a14d2`, MIT) includes two notable advanced extensions:
1. **`Temporalio.Extensions.WorkflowStreams`** (`src/Temporalio.Extensions.WorkflowStreams/`) -- ordered pub/sub topic streams between clients and running workflows (`WorkflowStream`, `WorkflowStreamClient`, `WorkflowStreamTopicHandle<T>`, `StreamPublisher`).
2. **`Temporalio.SystemNexus.Generator`** (`src/Temporalio.SystemNexus.Generator/`) -- Roslyn source generator scaffolding strongly typed Temporal Nexus service interfaces and callers without manual boilerplate.

## 1. WorkflowStreams Client & Workflow Topic Pattern

`WorkflowStreams` lets external clients publish/subscribe typed items to named workflow stream topics with bounded buffering and explicit flush timeouts (`FlushTimeoutException`).

```csharp
using Temporalio.Extensions.WorkflowStreams;
using Temporalio.Workflows;

internal sealed record OrderEvent(string Step, DateTimeOffset Timestamp);

[Workflow]
internal sealed class StreamedOrderWorkflow
{
    [WorkflowRun]
    public async Task<string> RunAsync(string orderId)
    {
        // Obtain/configure stream state inside the workflow execution:
        var topicName = $"order-events-{orderId}";
        await Workflow.DelayAsync(TimeSpan.FromSeconds(1));
        return $"streamed:{topicName}";
    }
}

internal static class StreamClientUsage
{
    public static async Task InspectOptionsAsync()
    {
        // Key configuration types exposed by Temporalio.Extensions.WorkflowStreams:
        var streamOpts = new WorkflowStreamOptions();
        var clientOpts = new WorkflowStreamClientOptions();
        var subOpts = new WorkflowStreamSubscribeOptions();
        _ = (streamOpts, clientOpts, subOpts);
        await Task.CompletedTask;
    }
}
```

> **Experimental API note**: Verify exact topic publish/subscribe method signatures against your pinned `Temporalio.Extensions.WorkflowStreams` NuGet version, as upstream evolves topic handle helpers (`WorkflowStreamTopicHandle<T>`, `WorkflowStreamClientTopicHandle<T>`) rapidly.

## 2. Nexus Service Boundaries (`Temporalio.SystemNexus.Generator`)

When coordinating workflows **across separate Temporal namespaces or teams**, use **Nexus** instead of sharing internal task queues or coupling workflow classes directly:
- Define a narrow, versioned Nexus service contract (input/output DTO records only -- no domain entities).
- Let `Temporalio.SystemNexus.Generator` emit strongly typed stubs/handlers at compile time.
- Treat cross-namespace Nexus operations like public RPC APIs: enforce authorization, timeouts, idempotency keys, and backward-compatible DTO evolution.

## Decision Guidance

| Scenario | Recommended Mechanism |
| --- | --- |
| Notify a single workflow instance (fire-and-forget) | `[WorkflowSignal]` |
| Read workflow state (read-only) | `[WorkflowQuery]` |
| Validated request/response mutation on a workflow | `[WorkflowUpdate]` + `[WorkflowUpdateValidator]` |
| Ordered multi-item event stream on a workflow | `Temporalio.Extensions.WorkflowStreams` (experimental) |
| Cross-namespace / cross-team durable RPC | Nexus + `Temporalio.SystemNexus.Generator` |

## Checklist

- `[+]` Handle `FlushTimeoutException` explicitly when closing `WorkflowStreams` publishers.
- `[+]` Prefer `[WorkflowSignal]` / `[WorkflowUpdate]` for stable production APIs until `WorkflowStreams` exits experimental status.
- `[+]` Keep Nexus contracts small, explicit, and free of PII/secrets.
