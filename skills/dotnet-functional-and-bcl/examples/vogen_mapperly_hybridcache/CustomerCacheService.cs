using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Example.CustomerCache;

internal interface ICustomerRepository
{
    Task<CustomerEntity?> FindAsync(string tenantId, CustomerId customerId, CancellationToken ct);
}

internal static class CustomerCacheRegistration
{
    internal static IServiceCollection AddCustomerCaching(this IServiceCollection services)
    {
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 256 * 1024;
            options.MaximumKeyLength = 256;
            options.ReportTagMetrics = false;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(10),
                LocalCacheExpiration = TimeSpan.FromMinutes(2)
            };
        });

        return services;
    }
}

internal sealed class CustomerCacheService(
    HybridCache cache,
    ICustomerRepository repository)
{
    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(10),
        LocalCacheExpiration = TimeSpan.FromMinutes(2)
    };

    internal async ValueTask<CustomerSummaryDto?> GetSummaryAsync(
        string tenantId,
        CustomerId customerId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        // Versioned, length-prefixed key prevents ("42", "123") vs ("421", "23") collisions.
        string key = BuildCacheKey(tenantId, customerId);
        string tenantTag = $"tenant:v1:{tenantId.Length}:{tenantId}";

        return await cache.GetOrCreateAsync(
            key,
            state: (tenantId, customerId, repository),
            factory: static async (s, token) =>
            {
                CustomerEntity? entity = await s.repository.FindAsync(s.tenantId, s.customerId, token)
                    .ConfigureAwait(false);
                return entity is null ? null : CustomerMapper.ToSummaryDto(entity);
            },
            options: EntryOptions,
            tags: [tenantTag],
            cancellationToken: ct).ConfigureAwait(false);
    }

    internal ValueTask InvalidateTenantAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        string tenantTag = $"tenant:v1:{tenantId.Length}:{tenantId}";
        return cache.RemoveByTagAsync(tenantTag, ct);
    }

    private static string BuildCacheKey(string tenantId, CustomerId customerId) =>
        $"customer:v1:{tenantId.Length}:{tenantId}:{customerId.Value:N}";
}
