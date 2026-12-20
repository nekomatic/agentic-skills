// MIT License - Original .NET 8-10 WinUI 3 Page code-behind with clean teardown.
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Example.WinUi3XBindDispatcher;

// XAML/CsWinRT Page stays public partial for WinUI activation.
public sealed partial class MainPage : Page
{
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly WindowStateStore _stateStore = new();

    internal DashboardViewModel ViewModel { get; }

    public MainPage()
    {
        InitializeComponent();
        ViewModel = new DashboardViewModel(DispatcherQueue, _stateStore);
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.InitializeAsync(_lifetimeCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Page unloaded while initializing.
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnPageLoaded;
        Unloaded -= OnPageUnloaded;
        _lifetimeCts.Cancel();
        _lifetimeCts.Dispose();
    }
}
