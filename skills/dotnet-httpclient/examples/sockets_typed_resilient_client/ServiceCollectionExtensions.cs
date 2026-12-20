// Licensed under the MIT License.
// Original .NET 8-10 skeleton: factory registration with fresh
// SocketsHttpHandler, extended redacted logging, latency telemetry, and
// outer-resilience / inner-auth handler ordering.

using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Diagnostics;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.ServiceDiscovery;
using Polly;

namespace Example.HttpClient.Catalog;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCatalogClient(
        this IServiceCollection services,
        Action<CatalogClientOptions> configure)
    {
        services.AddOptions<CatalogClientOptions>()
            .Configure(configure)
            .Validate(
                static o => o.BaseAddress.IsAbsoluteUri
                    && string.Equals(o.BaseAddress.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                    && o.AllowedHosts.Count > 0,
                "BaseAddress must be an absolute HTTPS URI and AllowedHosts must be non-empty.")
            .ValidateOnStart();

        services.Configure<ServiceDiscoveryOptions>(static o =>
        {
            o.AllowedSchemes = ["https"];
        });

        services.AddLatencyContext();
        services.AddHttpClientLatencyTelemetry(static o =>
        {
            o.EnableDetailedLatencyBreakdown = true;
        });

        services.TryAddTransient<DeprecationWarningHandler>();
        services.TryAddTransient<TrustedBearerTokenHandler>();

        var clientBuilder = services.AddHttpClient<ICatalogClient, CatalogClient>((sp, client) =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<CatalogClientOptions>>().Value;
            client.BaseAddress = opts.BaseAddress;
            client.Timeout = TimeSpan.FromSeconds(30);
        })
        .ConfigurePrimaryHttpMessageHandler(sp =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<CatalogClientOptions>>().Value;
            return new SocketsHttpHandler
            {
                PooledConnectionLifetime = opts.PooledConnectionLifetime,
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(60),
                ConnectTimeout = opts.ConnectTimeout,
                MaxConnectionsPerServer = 100,
                EnableMultipleHttp2Connections = true,
                KeepAlivePingDelay = TimeSpan.FromSeconds(30),
                KeepAlivePingTimeout = TimeSpan.FromSeconds(10),
                KeepAlivePingPolicy = HttpKeepAlivePingPolicy.Always,
                AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip,
                AllowAutoRedirect = false,
                UseCookies = false
            };
        })
        .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
        .RemoveAllLoggers()
        .AddExtendedHttpClientLogging(static o =>
        {
            o.LogBody = false;
            o.RequestPathLoggingMode = OutgoingPathLoggingMode.Formatted;
            o.RequestPathParameterRedactionMode = HttpRouteParameterRedactionMode.Strict;
        });

        // Order (outer -> inner): deprecation log -> resilience (retry) -> bearer token refresh.
        clientBuilder.AddHttpMessageHandler<DeprecationWarningHandler>();
        clientBuilder.AddStandardResilienceHandler(static o =>
        {
            o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
            o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
            o.Retry.MaxRetryAttempts = 2;
            o.Retry.BackoffType = DelayBackoffType.Exponential;
            o.Retry.UseJitter = true;
            o.Retry.DisableForUnsafeHttpMethods();
            o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
        });
        clientBuilder.AddHttpMessageHandler<TrustedBearerTokenHandler>();

        return services;
    }
}
