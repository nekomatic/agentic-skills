// MIT License - Immutable DTO and feed contract for WPF virtualized catalog example.
namespace Example.WpfFluentVirtualized;

internal sealed record CatalogEntry
{
    public required string Sku { get; init; }
    public required string Title { get; init; }
    public required string StockStatus { get; init; }
}

internal interface ICatalogFeed
{
    Task<IReadOnlyList<CatalogEntry>> LoadAsync(CancellationToken ct);
}

internal sealed class InMemoryCatalogFeed : ICatalogFeed
{
    public Task<IReadOnlyList<CatalogEntry>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        List<CatalogEntry> items = [];
        for (int i = 1; i <= 500; i++)
        {
            items.Add(new CatalogEntry
            {
                Sku = $"SKU-{i:D4}",
                Title = $"Hardware Module {i}",
                StockStatus = i % 7 == 0 ? "Low Stock" : "In Stock"
            });
        }

        return Task.FromResult<IReadOnlyList<CatalogEntry>>(items);
    }
}
