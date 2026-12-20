// MIT License - Original .NET 9 replay-safe Temporal workflow skeleton
using Temporalio.Common;
using Temporalio.Workflows;

namespace Contoso.Distributed.Temporal;

[Workflow]
internal sealed class OrderFulfillmentWorkflow
{
    private bool _cancelled;

    [WorkflowRun]
    public async Task<FulfillmentResult> RunAsync(FulfillmentInput input)
    {
        var activityOptions = new ActivityOptions
        {
            StartToCloseTimeout = TimeSpan.FromMinutes(2),
            RetryPolicy = new RetryPolicy
            {
                InitialInterval = TimeSpan.FromSeconds(1),
                BackoffCoefficient = 2.0f,
                MaximumInterval = TimeSpan.FromMinutes(1),
                MaximumAttempts = 5,
            },
        };

        var reservationId = await Workflow.ExecuteActivityAsync(
            (FulfillmentActivities a) => a.ReserveInventoryAsync(input),
            activityOptions);

        // Replay-safe timer instead of Task.Delay or DateTime.UtcNow.
        await Workflow.WaitConditionAsync(() => _cancelled, TimeSpan.FromSeconds(5));
        if (_cancelled)
        {
            await Workflow.ExecuteActivityAsync(
                (FulfillmentActivities a) => a.ReleaseInventoryAsync(reservationId),
                activityOptions);
            return new FulfillmentResult(input.OrderId, reservationId, Shipped: false);
        }

        var shipped = await Workflow.ExecuteActivityAsync(
            (FulfillmentActivities a) => a.DispatchShipmentAsync(input.OrderId, reservationId),
            activityOptions);

        return new FulfillmentResult(input.OrderId, reservationId, shipped);
    }

    [WorkflowSignal]
    public Task CancelAsync()
    {
        _cancelled = true;
        return Task.CompletedTask;
    }
}
