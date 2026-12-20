// MIT License - Original .NET 10 MCP tool using IHttpClientFactory (zero new HttpClient)
using System.ComponentModel;
using System.Net.Http.Json;
using ModelContextProtocol.Server;

namespace Contoso.AiBlazor.Mcp;

public sealed record OrderStatusResponse(string OrderCode, string Status);

[McpServerToolType]
internal sealed class OrderStatusTools(IHttpClientFactory httpClientFactory)
{
    [McpServerTool(Name = "get_order_status")]
    [Description("Fetch non-sensitive fulfillment status for a validated order code.")]
    public async Task<OrderStatusResponse?> GetOrderStatusAsync(
        [Description("Alphanumeric order code, 4 to 24 characters.")] string orderCode,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderCode);
        if (orderCode.Length is < 4 or > 24 || !orderCode.All(char.IsLetterOrDigit))
        {
            throw new ArgumentException("Order code must be 4-24 alphanumeric characters.", nameof(orderCode));
        }

        using var client = httpClientFactory.CreateClient("OrdersApi");
        return await client.GetFromJsonAsync<OrderStatusResponse>(
            $"/api/orders/{Uri.EscapeDataString(orderCode)}/status",
            cancellationToken);
    }
}
