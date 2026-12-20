using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace CrossPlatformDesktop.AvaloniaMvvm;

// Public solely because XAML loader instantiates Application subclasses.
public sealed partial class App : Application
{
    private ServiceProvider? _services;

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var uiContext = SynchronizationContext.Current
                ?? throw new InvalidOperationException("Avalonia UI SynchronizationContext is unavailable.");

            var collection = new ServiceCollection();
            collection.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
            collection.AddSingleton(uiContext);
            collection.AddSingleton<ItemCacheService>();
            collection.AddTransient<MainViewModel>();

            _services = collection.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

            var mainViewModel = _services.GetRequiredService<MainViewModel>();
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            desktop.ShutdownRequested += OnShutdownRequested;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        if (sender is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownRequested -= OnShutdownRequested;
        }

        _services?.Dispose();
        _services = null;
    }
}
