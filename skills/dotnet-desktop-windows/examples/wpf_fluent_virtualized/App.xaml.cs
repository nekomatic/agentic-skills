// MIT License - Original .NET 8-10 WPF skeleton (not a standalone project).
// Requires Microsoft.Extensions.Hosting and Microsoft.Extensions.DependencyInjection.
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Example.WpfFluentVirtualized;

public partial class App : Application
{
    private readonly IHost _host;

    public App()
    {
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(static services =>
            {
                services.AddSingleton(TimeProvider.System);
                services.AddSingleton<ICatalogFeed, InMemoryCatalogFeed>();
                services.AddSingleton<CatalogViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        try
        {
            await _host.StartAsync();
            var window = _host.Services.GetRequiredService<MainWindow>();
            window.DataContext = _host.Services.GetRequiredService<CatalogViewModel>();
            window.Show();
            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Startup failed: {ex.Message}",
                "Catalog Viewer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _host.Dispose();
            base.OnExit(e);
        }
    }
}
