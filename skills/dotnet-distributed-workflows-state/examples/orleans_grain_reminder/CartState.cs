// MIT License - Original .NET 9 Orleans state model skeleton
using Orleans;

namespace Contoso.Distributed.Orleans;

[GenerateSerializer]
public sealed record CartItem(
    [property: Id(0)] string Sku,
    [property: Id(1)] int Quantity);

[GenerateSerializer]
public sealed class CartState
{
    [Id(0)]
    public List<CartItem> Items { get; set; } = [];

    [Id(1)]
    public DateTimeOffset? LastUpdatedAt { get; set; }
}
