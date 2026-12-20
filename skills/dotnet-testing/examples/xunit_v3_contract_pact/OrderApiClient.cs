// MIT License - Original .NET 9 typed HTTP client under contract verification
using System.Net.Http.Json;

namespace Contoso.Testing.Contracts;

public sealed record OrderSummaryDto(Guid OrderId, string Status, decimal Total);

internal sealed class OrderApiClient(HttpClient httpClient)
{
    public async Task<OrderSummaryDto?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await httpClient.GetFromJsonAsync<OrderSummaryDto>(
            $"/api/orders/{orderId}",
            cancellationToken);
    }
}
