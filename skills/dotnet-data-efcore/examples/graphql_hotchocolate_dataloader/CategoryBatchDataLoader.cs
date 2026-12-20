using GreenDonut;
using Microsoft.EntityFrameworkCore;

namespace Example.Data.GraphQlCatalog;

internal sealed class CategoryBatchDataLoader(
    IDbContextFactory<CatalogDbContext> contextFactory,
    IBatchScheduler batchScheduler,
    DataLoaderOptions options)
    : BatchDataLoader<int, CategoryDto>(batchScheduler, options)
{
    protected override async Task<IReadOnlyDictionary<int, CategoryDto>> LoadBatchAsync(
        IReadOnlyList<int> keys,
        CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
            return new Dictionary<int, CategoryDto>();

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Categories
            .AsNoTracking()
            .Where(c => keys.Contains(c.Id))
            .Select(c => new CategoryDto(c.Id, c.Name))
            .ToDictionaryAsync(c => c.Id, cancellationToken);
    }
}
