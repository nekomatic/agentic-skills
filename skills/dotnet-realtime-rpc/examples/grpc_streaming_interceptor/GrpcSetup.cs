// Original .NET 8--10 MIT illustration.
// DI registration for bounded gRPC server/client, HTTP/2 keep-alive, and call-context propagation.

using Grpc.Core;
using Grpc.Net.Client.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Example.Realtime.Grpc;

internal static class GrpcSetup
{
    public const int MaxMessageBytes = 4 * 1024 * 1024;

    public static void ConfigureServer(WebApplicationBuilder builder)
    {
        builder.Services.AddGrpc(options =>
        {
            options.MaxReceiveMessageSize = MaxMessageBytes;
            options.MaxSendMessageSize = MaxMessageBytes;
            options.EnableDetailedErrors = builder.Environment.IsDevelopment();
            options.Interceptors.Add<CorrelationServerInterceptor>();
        });
    }

    public static void ConfigureDownstreamClient<TClient>(
        IServiceCollection services,
        Uri serviceAddress,
        string serviceName,
        string idempotentReadMethod)
        where TClient : ClientBase<TClient>
    {
        services.AddTransient<CorrelationClientInterceptor>();

        services.AddGrpcClient<TClient>(options =>
        {
            options.Address = serviceAddress;
        })
        .AddInterceptor<CorrelationClientInterceptor>()
        .EnableCallContextPropagation(options =>
        {
            options.SuppressContextNotFoundErrors = false;
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
            KeepAlivePingDelay = TimeSpan.FromSeconds(60),
            KeepAlivePingTimeout = TimeSpan.FromSeconds(30),
            EnableMultipleHttp2Connections = true
        })
        .ConfigureChannel(channel =>
        {
            channel.MaxReceiveMessageSize = MaxMessageBytes;
            channel.MaxSendMessageSize = MaxMessageBytes;
            channel.Credentials = ChannelCredentials.SecureSsl;
            channel.ServiceConfig = new ServiceConfig
            {
                MethodConfigs =
                {
                    new MethodConfig
                    {
                        Names = { new MethodName { Service = serviceName, Method = idempotentReadMethod } },
                        RetryPolicy = new RetryPolicy
                        {
                            MaxAttempts = 4,
                            InitialBackoff = TimeSpan.FromMilliseconds(200),
                            MaxBackoff = TimeSpan.FromSeconds(2),
                            BackoffMultiplier = 2.0,
                            RetryableStatusCodes = { StatusCode.Unavailable }
                        }
                    }
                }
            };
        });
    }

    public static CallOptions CreateBoundedCallOptions(TimeSpan timeout, CancellationToken ct) =>
        new(deadline: DateTime.UtcNow.Add(timeout), cancellationToken: ct);
}
