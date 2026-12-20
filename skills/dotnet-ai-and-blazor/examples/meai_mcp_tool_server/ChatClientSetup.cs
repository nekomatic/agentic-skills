// MIT License - Original .NET 10 ChatClientBuilder canonical middleware pipeline
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace Contoso.AiBlazor.Mcp;

internal static class ChatClientSetup
{
    public const string ActivitySourceName = "Contoso.AiBlazor.Chat";

    public static IServiceCollection AddSafeChatClient(
        this IServiceCollection services,
        IChatClient innerClient)
    {
        services.AddChatClient(innerClient)
            .UseOpenTelemetry(
                sourceName: ActivitySourceName,
                configure: static options => options.EnableSensitiveData = false)
            .UseDistributedCache()
            .UseFunctionInvocation(configure: static invoker =>
            {
                invoker.MaximumIterationsPerRequest = 5;
            });

        return services;
    }
}
