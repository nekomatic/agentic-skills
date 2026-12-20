using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Uno.Extensions.Hosting;
using Uno.Extensions.Navigation;

namespace CrossPlatformDesktop.UnoMvux;

internal static class UnoAppHost
{
    internal static IHost Build(Func<IApplicationBuilder> createBuilder, CatalogApiOptions apiOptions)
    {
        if (!string.Equals(apiOptions.BaseAddress.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Catalog API BaseAddress must use HTTPS.");
        }

        return createBuilder()
            .Configure(host => host
                .UseConfiguration(configure: config => config.EmbeddedSource<UnoHostMarker>())
                .UseSerialization()
                .ConfigureServices((_, services) =>
                {
                    services.AddSingleton(apiOptions);
                    services.AddHttpClient<ICatalogService, CatalogService>(client =>
                    {
                        client.BaseAddress = apiOptions.BaseAddress;
                        client.Timeout = apiOptions.Timeout;
                    });
                    services.AddTransient<CatalogModel>();
                })
                .UseNavigation(RegisterRoutes))
            .Build();
    }

    private static void RegisterRoutes(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap<CatalogPage, CatalogModel>(),
            new DataViewMap<CatalogDetailPage, CatalogDetailModel, CatalogSelection>());

        routes.Register(
            new RouteMap(string.Empty, Nested:
            [
                new RouteMap("Catalog", View: views.FindByViewModel<CatalogModel>()),
                new RouteMap("CatalogDetail", View: views.FindByViewModel<CatalogDetailModel>())
            ]));
    }
}

internal sealed class UnoHostMarker;

// Minimal XAML page boundary stubs (replaced by generated partial classes in a full Uno head).
public sealed class CatalogPage;
public sealed class CatalogDetailPage;
internal sealed record CatalogDetailModel(CatalogSelection Selection);
