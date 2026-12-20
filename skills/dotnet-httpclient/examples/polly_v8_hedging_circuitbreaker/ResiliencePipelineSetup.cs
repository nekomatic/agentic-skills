// Licensed under the MIT License.
// Original .NET 8-10 skeleton: Polly v8 named pipeline with TotalTimeout,
// ConcurrencyLimiter, Retry+Jitter+clamped Retry-After, CircuitBreaker,
// AttemptTimeout, idempotent hedging, and non-production Simmy chaos gating.
// Note: App-vNext/Polly is BSD-3-Clause; preserve upstream notices in redistributions.

using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Simmy;
using Polly.Simmy.Latency;
using Polly.Timeout;

namespace Example.HttpClient.Resilience;

internal interface IChaosGate
{
    ValueTask<bool> IsEnabledAsync(ResilienceContext context);
}

internal static class ResiliencePipelineSetup
{
    private static readonly TimeSpan MaxServerRetryDelay = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddSearchAndOrderResilience(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddResiliencePipeline<string, HttpResponseMessage>(
            "orders-http",
            (builder, context) =>
            {
                var clock = context.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;

                // Canonical outer -> inner order:
                // TotalTimeout -> ConcurrencyLimiter -> Retry -> CircuitBreaker -> AttemptTimeout.
                builder
                    .AddTimeout(TimeSpan.FromSeconds(30))
                    .AddConcurrencyLimiter(new ConcurrencyLimiterOptions
                    {
                        PermitLimit = 50,
                        QueueLimit = 100
                    })
                    .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                    {
                        MaxRetryAttempts = 2,
                        Delay = TimeSpan.FromMilliseconds(200),
                        MaxDelay = TimeSpan.FromSeconds(10),
                        BackoffType = DelayBackoffType.Exponential,
                        UseJitter = true,
                        ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                            .Handle<HttpRequestException>()
                            .Handle<TimeoutRejectedException>()
                            .HandleResult(static r => IsRetryableResponse(r)),
                        DelayGenerator = args =>
                            ValueTask.FromResult(GetClampedRetryAfter(args.Outcome.Result, clock))
                    })
                    .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
                    {
                        FailureRatio = 0.5,
                        MinimumThroughput = 20,
                        SamplingDuration = TimeSpan.FromSeconds(30),
                        BreakDuration = TimeSpan.FromSeconds(15),
                        ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                            .Handle<HttpRequestException>()
                            .Handle<TimeoutRejectedException>()
                            .HandleResult(static r => (int)r.StatusCode >= 500)
                    })
                    .AddTimeout(TimeSpan.FromSeconds(5))
                    .AddStrategy(
                        _ => new TimingTelemetryStrategy(
                            new TimingStrategyOptions { SlowThreshold = TimeSpan.FromSeconds(2) },
                            clock),
                        new TimingStrategyOptions());

                // Chaos injection strictly disabled in Production and gated behind IChaosGate.
                if (!environment.IsProduction())
                {
                    var chaosGate = context.ServiceProvider.GetRequiredService<IChaosGate>();
                    builder.AddChaosLatency(new ChaosLatencyStrategyOptions
                    {
                        InjectionRate = 0.0,
                        Latency = TimeSpan.FromSeconds(1),
                        EnabledGenerator = args => chaosGate.IsEnabledAsync(args.Context)
                    });
                }
            });

        // Hedging strictly for idempotent GET/HEAD search replicas.
        services.AddHttpClient("search-replicas")
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(3),
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .AddStandardHedgingHandler(routing =>
            {
                routing.ConfigureOrderedGroups(groups =>
                {
                    groups.Groups.Add(new UriEndpointGroup
                    {
                        Endpoints =
                        {
                            new WeightedUriEndpoint { Uri = new Uri("https://search-a.internal/") },
                            new WeightedUriEndpoint { Uri = new Uri("https://search-b.internal/") }
                        }
                    });
                });
            })
            .Configure(static options =>
            {
                options.Hedging.MaxHedgedAttempts = 2;
                options.Hedging.Delay = TimeSpan.FromMilliseconds(250);
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(12);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(20);
            });

        return services;
    }

    public static ValueTask<HttpResponseMessage> ExecuteWithPipelineAsync(
        ResiliencePipelineProvider<string> provider,
        HttpClient http,
        Uri targetUri,
        CancellationToken cancellationToken)
    {
        var pipeline = provider.GetPipeline<HttpResponseMessage>("orders-http");
        return pipeline.ExecuteAsync(
            static async (state, ct) =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, state.Uri);
                return await state.Client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct).ConfigureAwait(false);
            },
            (Client: http, Uri: targetUri),
            cancellationToken);
    }

    private static bool IsRetryableResponse(HttpResponseMessage response)
    {
        var req = response.RequestMessage;
        var idempotent = req is null
            || req.Method == HttpMethod.Get
            || req.Method == HttpMethod.Head
            || req.Method == HttpMethod.Put
            || req.Method == HttpMethod.Delete
            || req.Headers.Contains("Idempotency-Key");

        return idempotent && response.StatusCode is
            HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
    }

    private static TimeSpan? GetClampedRetryAfter(HttpResponseMessage? response, TimeProvider clock)
    {
        var hint = response?.Headers.RetryAfter;
        if (hint is null)
        {
            return null;
        }

        var raw = hint.Delta
            ?? (hint.Date is { } date ? date - clock.GetUtcNow() : (TimeSpan?)null);

        if (raw is null || raw.Value <= TimeSpan.Zero)
        {
            return null;
        }

        return raw.Value > MaxServerRetryDelay ? MaxServerRetryDelay : raw.Value;
    }
}
