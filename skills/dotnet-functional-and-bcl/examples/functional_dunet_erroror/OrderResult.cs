using System.Collections.Immutable;
using ErrorOr;

namespace Example.FunctionalCore;

internal readonly record struct SkuCode
{
    public string Value { get; }

    private SkuCode(string value) => Value = value;

    public static ErrorOr<SkuCode> Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Error.Validation("Sku.Empty", "SKU is required.");
        }

        string normalized = raw.Trim().ToUpperInvariant();
        if (normalized.Length is < 2 or > 32)
        {
            return Error.Validation("Sku.Length", "SKU must be between 2 and 32 characters.");
        }

        return new SkuCode(normalized);
    }
}

internal sealed record OrderLineInput(string? Sku, int Quantity, decimal UnitPrice);

internal sealed record ValidatedOrderLine(SkuCode Sku, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => Quantity * UnitPrice;
}

internal sealed record PricedOrder(
    Guid OrderId,
    ImmutableArray<ValidatedOrderLine> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    DateTimeOffset QuotedAtUtc,
    DateTimeOffset ExpiresAtUtc);
