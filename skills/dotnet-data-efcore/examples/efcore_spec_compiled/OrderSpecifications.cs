using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Example.Data.EfCoreSpec;

internal sealed class ActiveTenantOrdersSpec : Specification<Order, OrderSummaryDto>
{
    public ActiveTenantOrdersSpec(Guid tenantId, int page, int pageSize)
    {
        var safePage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize, 1, 100);

        Query.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.Status != OrderStatus.Cancelled)
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Skip((safePage - 1) * clampedSize)
            .Take(clampedSize)
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status));
    }
}

internal sealed class ActiveTenantOrdersCountSpec : Specification<Order>
{
    public ActiveTenantOrdersCountSpec(Guid tenantId)
    {
        Query.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.Status != OrderStatus.Cancelled);
    }
}

internal sealed class OrderByTenantAndIdSpec
    : Specification<Order, OrderSummaryDto>, ISingleResultSpecification<Order>
{
    public OrderByTenantAndIdSpec(Guid tenantId, Guid orderId)
    {
        Query.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.Id == orderId)
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status));
    }
}

internal sealed class QueryTagEvaluator : IEvaluator
{
    public static QueryTagEvaluator Instance { get; } = new();
    public bool IsCriteriaEvaluator => false;

    public IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> spec)
        where T : class =>
        query.TagWith($"Spec: {spec.GetType().Name}");
}

internal sealed class AppSpecificationEvaluator : SpecificationEvaluator
{
    public static AppSpecificationEvaluator Instance { get; } = new();

    private AppSpecificationEvaluator()
    {
        Evaluators.Add(QueryTagEvaluator.Instance);
    }
}

internal static class CompiledOrderQueries
{
    public static readonly Func<AppDbContext, Guid, Guid, CancellationToken, Task<OrderSummaryDto?>>
        FindById = EF.CompileAsyncQuery(
            (AppDbContext db, Guid tenantId, Guid orderId, CancellationToken _) =>
                db.Orders
                    .AsNoTracking()
                    .Where(o => o.TenantId == tenantId && o.Id == orderId)
                    .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
                    .FirstOrDefault());
}

internal sealed class OrderOperations(AppDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<OrderSummaryDto>> GetBatchAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> batchIds,
        CancellationToken ct)
    {
        if (batchIds.Count is 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(batchIds), "Batch size must be 1..100.");

        return await db.Orders
            .AsNoTracking()
            .Where(o => o.TenantId == tenantId && batchIds.Contains(o.Id))
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OrderSummaryDto>> FindHighValueAsync(
        Guid tenantId,
        decimal minTotal,
        CancellationToken ct) =>
        await db.Orders
            .FromSql($"SELECT * FROM orders WHERE tenant_id = {tenantId} AND total >= {minTotal}")
            .AsNoTracking()
            .OrderByDescending(o => o.Total)
            .ThenBy(o => o.Id)
            .Take(100)
            .Select(o => new OrderSummaryDto(o.Id, o.Total, o.Status))
            .ToListAsync(ct);

    public Task<int> ExpirePendingAsync(DateTimeOffset cutoffUtc, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < cutoffUtc)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Expired)
                .SetProperty(o => o.UpdatedAt, now),
                ct);
    }

    public async Task MarkPaidWithOutboxAsync(
        Order order,
        string payloadJson,
        CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var now = clock.GetUtcNow();
            order.MarkPaid(now);
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = Guid.NewGuid(),
                EventType = "OrderPaid",
                PayloadJson = payloadJson,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }
}
