using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Example.Data.EfCoreSpec;

internal interface IReadRepository<T> : IReadRepositoryBase<T> where T : class;
internal interface IRepository<T> : IRepositoryBase<T> where T : class;

internal sealed class EfRepository<T>(AppDbContext db)
    : RepositoryBase<T>(db, AppSpecificationEvaluator.Instance),
      IReadRepository<T>,
      IRepository<T>
    where T : class;

internal static class EfCoreSpecServiceRegistration
{
    public static IServiceCollection AddOrderDataAccess(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditInterceptor>();

        services.AddDbContextPool<AppDbContext>((sp, options) =>
            options.UseNpgsql(connectionString, npgsql =>
                    npgsql.EnableRetryOnFailure(maxRetryCount: 3))
                .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

        services.AddDbContextFactory<AppDbContext>((sp, options) =>
            options.UseNpgsql(connectionString, npgsql =>
                    npgsql.EnableRetryOnFailure(maxRetryCount: 3))
                .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));

        return services;
    }

    public static async Task<PagedResult<OrderSummaryDto>> GetPageAsync(
        IReadRepository<Order> readRepo,
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        var items = await readRepo.ListAsync(new ActiveTenantOrdersSpec(tenantId, safePage, safeSize), ct);
        var total = await readRepo.CountAsync(new ActiveTenantOrdersCountSpec(tenantId), ct);
        return new PagedResult<OrderSummaryDto>(items, safePage, safeSize, total);
    }
}
