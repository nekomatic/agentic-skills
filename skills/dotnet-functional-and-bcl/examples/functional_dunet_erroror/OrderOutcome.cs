using Dunet;

namespace Example.FunctionalCore;

[Union]
internal partial record OrderOutcome
{
    partial record Accepted(PricedOrder Order);
    partial record Rejected(string Code, string Message);
    partial record RequiresReview(Guid OrderId, decimal Total, string Reason);
}

internal static class OrderOutcomeMapper
{
    internal static (int StatusCode, string Summary) ToHttpSummary(OrderOutcome outcome) =>
        outcome.Match(
            accepted => (201, $"accepted:{accepted.Order.OrderId}:total={accepted.Order.Total:F2}"),
            rejected => (400, $"rejected:{rejected.Code}:{rejected.Message}"),
            review => (202, $"review:{review.OrderId}:{review.Reason}"));
}
