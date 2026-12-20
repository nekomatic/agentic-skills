// MIT License - Original .NET 10 Redis DI + encrypted Data Protection skeleton
using System.Security.Cryptography.X509Certificates;
using Medallion.Threading;
using Medallion.Threading.Redis;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Contoso.Distributed.Redis;

internal static class RedisLockExtensions
{
    public static IServiceCollection AddFencedRedisServices(
        this IServiceCollection services,
        string redisEndpoint,
        string aclUser,
        string aclPassword,
        X509Certificate2 keyRingCertificate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(redisEndpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(aclUser);
        ArgumentException.ThrowIfNullOrWhiteSpace(aclPassword);

        var options = ConfigurationOptions.Parse(redisEndpoint);
        options.Ssl = true;
        options.User = aclUser;
        options.Password = aclPassword;
        options.AbortOnConnectFail = false;

        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(options));

        services.AddSingleton<IDistributedLockProvider>(sp =>
        {
            var mux = sp.GetRequiredService<IConnectionMultiplexer>();
            return new RedisDistributedSynchronizationProvider(mux.GetDatabase());
        });

        services.AddDataProtection()
            .SetApplicationName("Contoso.Orders")
            .ProtectKeysWithCertificate(keyRingCertificate);

        services.AddOptions<KeyManagementOptions>()
            .Configure<IConnectionMultiplexer>((km, mux) =>
                km.XmlRepository = new RedisXmlRepository(() => mux.GetDatabase(), "dp:keys:contoso-orders"));

        return services;
    }
}
