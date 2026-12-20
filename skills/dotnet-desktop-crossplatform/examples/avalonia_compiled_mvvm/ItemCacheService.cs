using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using DynamicData;
using DynamicData.Binding;

namespace CrossPlatformDesktop.AvaloniaMvvm;

internal sealed record CatalogItem
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required decimal UnitPrice { get; init; }
}

internal sealed class ItemCacheService : IDisposable
{
    private readonly SourceCache<CatalogItem, string> _cache = new(static item => item.Id);
    private readonly BehaviorSubject<string> _filterSubject = new(string.Empty);
    private readonly ReadOnlyObservableCollection<CatalogItem> _visibleItems;
    private readonly CompositeDisposable _subscriptions = [];

    internal ItemCacheService(SynchronizationContext uiContext)
    {
        var predicateStream = _filterSubject
            .Throttle(TimeSpan.FromMilliseconds(150))
            .DistinctUntilChanged()
            .Select(static term => new Func<CatalogItem, bool>(item =>
                string.IsNullOrWhiteSpace(term) ||
                item.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(term, StringComparison.OrdinalIgnoreCase)));

        _cache.Connect()
            .Filter(predicateStream)
            .Sort(SortExpressionComparer<CatalogItem>.Ascending(static item => item.Name))
            .ObserveOn(uiContext)
            .Bind(out _visibleItems)
            .Subscribe()
            .DisposeWith(_subscriptions);
    }

    internal ReadOnlyObservableCollection<CatalogItem> VisibleItems => _visibleItems;

    internal void SetFilter(string query) => _filterSubject.OnNext(query);

    internal void ReplaceAll(IReadOnlyList<CatalogItem> items) =>
        _cache.Edit(updater =>
        {
            updater.Clear();
            updater.AddOrUpdate(items);
        });

    internal bool TryLookup(string id, out CatalogItem item)
    {
        var found = _cache.Lookup(id);
        if (found.HasValue)
        {
            item = found.Value;
            return true;
        }

        item = new CatalogItem
        {
            Id = string.Empty,
            Name = string.Empty,
            Category = string.Empty,
            UnitPrice = 0m
        };
        return false;
    }

    public void Dispose()
    {
        _subscriptions.Dispose();
        _filterSubject.Dispose();
        _cache.Dispose();
    }
}
