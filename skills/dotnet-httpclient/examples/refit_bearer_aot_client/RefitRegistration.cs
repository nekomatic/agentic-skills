// Licensed under the MIT License.
// Original .NET 8-10 skeleton: Native AOT Refit registration with cloned
// JsonSerializerOptions, low-cardinality metrics tags, safe ExceptionFactory,
// and outer-resilience / inner-bearer handler ordering.

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Refit;

namespace Example.HttpClient.Inventory;

internal sealed class RefitMetricsTagsHandler(Meter meter) : DelegatingHandler
{
    private readonly Histogram<double> _durationMs =
        meter.CreateHistogram<double>("refit.request.duration.ms");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        var start = Stopwatch.GetTimestamp();
        var response = await base.SendAsync(request, ct).ConfigureAwait(false);

        var route = request.Options.TryGetValue(HttpRequestOptions.RestMethodInfo, out var info)
            ? info.RelativePath
            : "unknown";

        _durationMs.Record(
            Stopwatch.GetElapsedTime(start).TotalMilliseconds,
            new KeyValuePair<string, object?>("http.route", route),
            new KeyValuePair<string, object?>("http.status_code", (int)response.StatusCode));

        return response;
    }
}

internal sealed class InventoryBearerHandler(
    IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        if (request.RequestUri is { Scheme: "https", Host: "inventory.internal" }
            && accessor.HttpContext is { } ctx)
        {
            var token = await ctx.GetTokenAsync("access_token");
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        return await base.SendAsync(request, ct).ConfigureAwait(false);
    }
}

internal static class RefitRegistration
{
    public static IServiceCollection AddInventoryRefitClient(
        this IServiceCollection services,
        JsonSerializerOptions? existingOptions = null)
    {
        var jsonOptions = existingOptions is null
            ? new JsonSerializerOptions(JsonSerializerDefaults.Web)
            : new JsonSerializerOptions(existingOptions);

        jsonOptions.MaxDepth = 32;
        jsonOptions.TypeInfoResolverChain.Insert(0, InventoryJsonContext.Default);

        // On .NET 10+, also set: jsonOptions.AllowDuplicateProperties = false;

        var settings = new RefitSettings
        {
            ContentSerializer = new SystemTextJsonContentSerializer(jsonOptions),
            ExceptionFactory = static resp =>
                resp.IsSuccessStatusCode
                    ? Task.FromResult<Exception?>(null)
                    : Task.FromResult<Exception?>(
                        new DownstreamInventoryException((int)resp.StatusCode, "Upstream request failed."))
        };

        services.TryAddTransient<RefitMetricsTagsHandler>();
        services.TryAddTransient<InventoryBearerHandler>();
        services.TryAddTransient<InventoryService>();

        services.AddRefitGeneratedClient<IInventoryApi>(settings)
            .ConfigureHttpClient(static client =>
            {
                client.BaseAddress = new Uri("https://inventory.internal/");
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(5),
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
            // Outer -> inner: metrics -> resilience (retry) -> bearer token refresh.
            .AddHttpMessageHandler<RefitMetricsTagsHandler>()
            .AddStandardResilienceHandler(static o =>
            {
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
                o.Retry.MaxRetryAttempts = 2;
                o.Retry.UseJitter = true;
                o.Retry.DisableForUnsafeHttpMethods();
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
            })
            .AddHttpMessageHandler<InventoryBearerHandler>();

        return services;
    }
}
