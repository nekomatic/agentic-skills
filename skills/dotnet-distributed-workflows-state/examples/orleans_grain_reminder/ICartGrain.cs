// MIT License - Original .NET 9 Orleans grain interface skeleton
using Orleans;

namespace Contoso.Distributed.Orleans;

public interface ICartGrain : IGrainWithStringKey
{
    Task AddItemAsync(CartItem item);
    Task<IReadOnlyList<CartItem>> GetItemsAsync();
    Task ClearAsync();
}
