// MIT License - Original .NET 8-10 WPF ViewModel using CommunityToolkit.Mvvm.
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Example.WpfFluentVirtualized;

internal sealed partial class CatalogViewModel(ICatalogFeed feed) : ObservableObject
{
    public ObservableCollection<CatalogEntry> Entries { get; } = [];

    [ObservableProperty]
    public partial string StatusText { get; set; } = "Ready";

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken ct)
    {
        StatusText = "Loading...";
        try
        {
            IReadOnlyList<CatalogEntry> snapshot = await feed.LoadAsync(ct);
            Entries.Clear();
            foreach (CatalogEntry entry in snapshot)
            {
                Entries.Add(entry);
            }

            StatusText = $"Loaded {Entries.Count} items.";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Refresh canceled.";
        }
    }
}
