// MIT License - Original .NET 9 Orleans grain with persistence and durable reminder
using Orleans;
using Orleans.Runtime;

namespace Contoso.Distributed.Orleans;

internal sealed class CartGrain(
    [PersistentState("cart", "cartStore")] IPersistentState<CartState> state,
    TimeProvider timeProvider) : Grain, ICartGrain, IRemindable
{
    private const string ExpirationReminderName = "cart-expiration";
    private static readonly TimeSpan ReminderDelay = TimeSpan.FromHours(24);

    public async Task AddItemAsync(CartItem item)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Sku);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Quantity);

        state.State.Items.Add(item);
        state.State.LastUpdatedAt = timeProvider.GetUtcNow();
        await state.WriteStateAsync();

        await this.RegisterOrUpdateReminder(
            ExpirationReminderName,
            dueTime: ReminderDelay,
            period: ReminderDelay);
    }

    public Task<IReadOnlyList<CartItem>> GetItemsAsync() =>
        Task.FromResult<IReadOnlyList<CartItem>>(state.State.Items.ToArray());

    public async Task ClearAsync()
    {
        state.State.Items.Clear();
        state.State.LastUpdatedAt = timeProvider.GetUtcNow();
        await state.ClearStateAsync();

        var existing = await this.GetReminder(ExpirationReminderName);
        if (existing is not null)
        {
            await this.UnregisterReminder(existing);
        }
    }

    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (string.Equals(reminderName, ExpirationReminderName, StringComparison.Ordinal))
        {
            await ClearAsync();
        }
    }
}
