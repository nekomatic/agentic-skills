# Durable Task Unit Testing & History Export

## Context

Orchestrations should be fast and deterministic to unit test **without** spinning up Azurite, DTS, or Azure Functions. Upstream patterns inspected: `samples/AzureFunctionsUnitTests/SampleUnitTests.cs` and `samples/ExportHistoryWebApp/`.

## 1. Unit Testing `TaskOrchestrator` with a Mock `TaskOrchestrationContext`

Stub `CallActivityAsync`, `CurrentUtcDateTime`, `NewGuid`, and `CreateReplaySafeLogger` via `Moq` (or a small fake subclass) to verify branching, retries, and timeout paths in milliseconds.

```csharp
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

internal static class ApprovalOrchestratorTests
{
    public static async Task Approves_when_event_arrives_before_deadline()
    {
        var contextMock = new Mock<TaskOrchestrationContext>(MockBehavior.Strict);
        var fixedNow = new DateTime(2026, 4, 1, 12, 0, 0, DateTimeKind.Utc);

        contextMock.SetupGet(c => c.CurrentUtcDateTime).Returns(fixedNow);
        contextMock.SetupGet(c => c.ReplaySafeLoggerFactory).Returns(NullLoggerFactory.Instance);
        contextMock.Setup(c => c.CreateTimer(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Returns(new TaskCompletionSource().Task); // Never expires during this test
        contextMock.Setup(c => c.WaitForExternalEvent<ApprovalDecision>("ApprovalEvent", default))
            .ReturnsAsync(new ApprovalDecision(Approved: true, ActorId: "mgr-42"));

        var orchestrator = new ApprovalOrchestrator();
        var result = await orchestrator.RunAsync(
            contextMock.Object,
            new ApprovalRequest("req-1", "Finance"));

        if (result != "Approved:mgr-42")
            throw new InvalidOperationException($"Unexpected result: {result}");
    }
}
```

> **Note**: `context.CreateReplaySafeLogger<T>` is an extension method over `LoggerFactory` / `ReplaySafeLoggerFactory`, so stubbing `ReplaySafeLoggerFactory` to `NullLoggerFactory.Instance` handles typed logger calls cleanly.

## 2. Diagnostic History Export (`ExportHistoryWebApp`)

When diagnosing stuck or non-deterministic orchestrations in staging/production:
- Restrict history export endpoints to admin/operator authorization roles (`.RequireAuthorization("Ops.ExportHistory")`) -- histories can contain sensitive metadata.
- Redact or exclude PII fields before attaching exported JSON to support tickets or CI test fixtures.
- Sanitize filenames and stream responses instead of buffering multi-MB histories in memory strings.

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.DurableTask.Client;

internal static class HistoryAdminEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/ops/orchestrations/{instanceId}/metadata", async (
            string instanceId,
            DurableTaskClient client,
            CancellationToken ct) =>
        {
            var meta = await client.GetInstanceAsync(instanceId, getInputsAndOutputs: false, ct);
            return meta is null
                ? Results.NotFound()
                : Results.Ok(new { meta.InstanceId, meta.Name, meta.RuntimeStatus, meta.CreatedAt, meta.LastUpdatedAt });
        }).RequireAuthorization("Ops.Read");
    }
}
```

## Checklist

- `[+]` Pass `getInputsAndOutputs: false` on diagnostic status endpoints unless the caller specifically needs payload contents and is authorized for them.
- `[+]` Unit test both the **event-wins** and **timer-wins** branches of every `WaitForExternalEvent` + `CreateTimer` race.
- `[-]` Do not expose raw history export routes publicly or commit unredacted production histories into git.
