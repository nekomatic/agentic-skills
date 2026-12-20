using System.Collections.Immutable;
using ErrorOr;

namespace Example.FunctionalCore;

internal static class OrderWorkflow
{
    private const decimal ManualReviewThreshold = 10_000m;
    private static readonly TimeSpan QuoteLifetime = TimeSpan.FromDays(7);

    internal static ErrorOr<OrderOutcome> EvaluateQuote(
        IReadOnlyList<OrderLineInput> rawLines,
        decimal discountRate,
        DateTimeOffset nowUtc)
    {
        if (rawLines.Count == 0)
        {
            return Error.Validation("Order.Empty", "At least one order line is required.");
        }

        if (discountRate is < 0m or > 0.50m)
        {
            return Error.Validation("Order.DiscountRange", "Discount rate must be between 0.00 and 0.50.");
        }

        List<Error> errors = [];
        ImmutableArray<ValidatedOrderLine>.Builder lines = ImmutableArray.CreateBuilder<ValidatedOrderLine>(rawLines.Count);

        foreach (OrderLineInput raw in rawLines)
        {
            ErrorOr<SkuCode> skuResult = SkuCode.Parse(raw.Sku);
            if (skuResult.IsError)
            {
                errors.AddRange(skuResult.Errors);
                continue;
            }

            if (raw.Quantity <= 0)
            {
                errors.Add(Error.Validation("Order.LineQuantity", "Line quantity must be positive."));
                continue;
            }

            if (raw.UnitPrice <= 0m)
            {
                errors.Add(Error.Validation("Order.LinePrice", "Line unit price must be positive."));
                continue;
            }

            lines.Add(new ValidatedOrderLine(skuResult.Value, raw.Quantity, raw.UnitPrice));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        ImmutableArray<ValidatedOrderLine> validated = lines.ToImmutable();
        decimal subtotal = validated.Sum(static line => line.LineTotal);
        decimal discount = Math.Round(subtotal * discountRate, 2, MidpointRounding.AwayFromZero);
        decimal total = subtotal - discount;

        if (total <= 0m)
        {
            return new OrderOutcome.Rejected("Order.NonPositiveTotal", "Order total must exceed zero.");
        }

        Guid orderId = Guid.CreateVersion7(nowUtc);
        if (total >= ManualReviewThreshold)
        {
            return new OrderOutcome.RequiresReview(orderId, total, "Exceeds automatic approval threshold.");
        }

        var priced = new PricedOrder(
            OrderId: orderId,
            Lines: validated,
            Subtotal: subtotal,
            Discount: discount,
            Total: total,
            QuotedAtUtc: nowUtc,
            ExpiresAtUtc: nowUtc + QuoteLifetime);

        return new OrderOutcome.Accepted(priced);
    }
}
