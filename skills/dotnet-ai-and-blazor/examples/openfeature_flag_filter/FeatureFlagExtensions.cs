// MIT License - Original .NET 9 OpenFeature DI registration skeleton
using Microsoft.Extensions.DependencyInjection;
using OpenFeature;

namespace Contoso.AiBlazor.Flags;

internal static class FeatureFlagExtensions
{
    public static IServiceCollection AddFeatureFlags(
        this IServiceCollection services,
        FeatureProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        services.AddOpenFeature(builder =>
        {
            builder.AddProvider(provider);
        });

        return services;
    }
}
