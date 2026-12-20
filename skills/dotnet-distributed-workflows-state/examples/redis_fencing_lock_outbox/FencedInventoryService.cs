// MIT License - Original .NET 10 fenced distributed lock with HandleLostToken
using Medallion.Threading;

namespace Contoso.Distributed.Redis;

internal interface IFencedInventoryStore
{
    Task<long> NextFencingTokenAsync(string sku, CancellationToken cancellationToken);
    Task<bool> ReserveWithOutboxAsync(string sku, int quantity, long fencingToken, CancellationToken cancellationToken);
}

internal sealed class FencedInventoryService(
    IDistributedLockProvider lockProvider,
    IFencedInventoryStore store)
{
    public async Task<bool> TryReserveAsync(string sku, int quantity, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        var distLock = lockProvider.CreateLock($"inv:{sku}");
        await using var handle = await distLock.TryAcquireAsync(TimeSpan.FromSeconds(5), cancellationToken);
        if (handle is null)
        {
            return false;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, handle.HandleLostToken);
        var token = await store.NextFencingTokenAsync(sku, linked.Token);

        // Database enforces WHERE last_fence_token < @token AND writes outbox row atomically.
        return await store.ReserveWithOutboxAsync(sku, quantity, token, linked.Token);
    }
}
