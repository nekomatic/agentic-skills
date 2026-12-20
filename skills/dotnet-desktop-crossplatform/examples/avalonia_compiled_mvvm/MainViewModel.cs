using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace CrossPlatformDesktop.AvaloniaMvvm;

internal sealed record StatusBroadcastMessage(string Text);

internal sealed partial class MainViewModel :
    ObservableObject,
    IRecipient<StatusBroadcastMessage>,
    IDisposable
{
    private readonly ItemCacheService _cache;
    private readonly IMessenger _messenger;

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Ready";

    internal MainViewModel(ItemCacheService cache, IMessenger messenger)
    {
        _cache = cache;
        _messenger = messenger;
        _messenger.Register<StatusBroadcastMessage>(this);
    }

    public ReadOnlyObservableCollection<CatalogItem> VisibleItems => _cache.VisibleItems;

    partial void OnSearchQueryChanged(string value) => _cache.SetFilter(value);

    [RelayCommand(IncludeCancelCommand = true, AllowConcurrentExecutions = false)]
    private async Task RefreshAsync(CancellationToken ct)
    {
        StatusMessage = "Loading...";
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(120), ct).ConfigureAwait(true);

            IReadOnlyList<CatalogItem> batch =
            [
                new CatalogItem { Id = "CAT-01", Name = "Signal Analyzer", Category = "Hardware", UnitPrice = 249.00m },
                new CatalogItem { Id = "CAT-02", Name = "Audio Interface", Category = "Studio", UnitPrice = 179.50m },
                new CatalogItem { Id = "CAT-03", Name = "Field Recorder", Category = "Studio", UnitPrice = 319.00m }
            ];

            _cache.ReplaceAll(batch);
            StatusMessage = $"Loaded {batch.Count} items";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Cancelled";
        }
    }

    public void Receive(StatusBroadcastMessage message) => StatusMessage = message.Text;

    public void Dispose() => _messenger.UnregisterAll(this);
}
