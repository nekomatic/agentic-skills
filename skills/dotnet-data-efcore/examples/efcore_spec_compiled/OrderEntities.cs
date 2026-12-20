namespace Example.Data.EfCoreSpec;

internal enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Expired = 2,
    Cancelled = 3
}

internal interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class Order : IAuditable
{
    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required decimal Total { get; init; }
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public void MarkPaid(DateTimeOffset nowUtc)
    {
        Status = OrderStatus.Paid;
        UpdatedAt = nowUtc;
    }
}

internal sealed class OutboxMessage
{
    public required Guid Id { get; init; }
    public required string EventType { get; init; }
    public required string PayloadJson { get; init; }
    public required DateTimeOffset OccurredAt { get; init; }
}

internal sealed record OrderSummaryDto(Guid Id, decimal Total, OrderStatus Status);

internal sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public bool HasNext => Page * PageSize < TotalCount;
}
