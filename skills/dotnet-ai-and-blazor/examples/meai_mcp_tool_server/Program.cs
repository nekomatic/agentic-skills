// MIT License - Original .NET 10 MCP stdio server with stderr-only logging
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Contoso.AiBlazor.Mcp;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        // Route all console logs to stderr so stdout stays strictly JSON-RPC.
        builder.Logging.AddConsole(static options =>
        {
            options.LogToStandardErrorThreshold = LogLevel.Trace;
        });

        builder.Services.AddHttpClient("OrdersApi", static client =>
        {
            client.BaseAddress = new Uri("https://orders.example.internal");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools<OrderStatusTools>();

        await builder.Build().RunAsync();
    }
}
