using System.Collections.Immutable;
using Uno.Extensions.Reactive;

namespace CrossPlatformDesktop.UnoMvux;

internal sealed partial record CatalogModel(ICatalogService Catalog)
{
    public IState<string> SearchTerm => State<string>.Value(this, () => string.Empty);

    public IState<string> LastError => State<string>.Value(this, () => string.Empty);

    public IState<ImmutableArray<CatalogEntry>> PinnedEntries =>
        State<ImmutableArray<CatalogEntry>>.Value(this, () => ImmutableArray<CatalogEntry>.Empty);

    public IFeed<ImmutableArray<CatalogEntry>> Entries =>
        SearchTerm.SelectAsync(async (query, ct) =>
        {
            var outcome = await Catalog.SearchAsync(query, ct).ConfigureAwait(false);
            switch (outcome)
            {
                case CatalogOutcome<ImmutableArray<CatalogEntry>>.Ok ok:
                    await LastError.SetAsync(string.Empty, ct).ConfigureAwait(false);
                    return ok.Value;
                case CatalogOutcome<ImmutableArray<CatalogEntry>>.Failed failed:
                    await LastError.SetAsync(failed.Reason, ct).ConfigureAwait(false);
                    return ImmutableArray<CatalogEntry>.Empty;
                default:
                    return ImmutableArray<CatalogEntry>.Empty;
            }
        });

    public ValueTask ClearSearchAsync(CancellationToken ct) =>
        SearchTerm.SetAsync(string.Empty, ct);

    public ValueTask PinEntryAsync(CatalogEntry entry, CancellationToken ct) =>
        PinnedEntries.UpdateMessageAsync(msg =>
        {
            var current = msg.CurrentData.SomeOrDefault(ImmutableArray<CatalogEntry>.Empty);
            return current.Any(existing => string.Equals(existing.Code, entry.Code, StringComparison.Ordinal))
                ? msg.Data(current)
                : msg.Data(current.Add(entry));
        }, ct);
}
