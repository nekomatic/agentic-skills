// Original .NET 8--10 MIT illustration.
// Safe Unix Domain Socket ConnectCallback (disposes Socket on error) and hardened DNS-caching factory.

using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Example.Realtime.Ipc;

internal static class UnixSocketClientFactory
{
    public static SocketsHttpHandler CreateHandler(string socketPath) => new()
    {
        ConnectCallback = async (_, cancellationToken) =>
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                var endpoint = new UnixDomainSocketEndPoint(socketPath);
                await socket.ConnectAsync(endpoint, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };
}

internal sealed class SafeDnsCachingConnectionFactory(
    IConnectionFactory inner,
    TimeSpan ttl) : IConnectionFactory, IDisposable
{
    private readonly MemoryCache _cache = new(Options.Create(new MemoryCacheOptions
    {
        SizeLimit = 1024
    }));

    public async ValueTask<ConnectionContext> ConnectAsync(
        EndPoint endpoint,
        CancellationToken cancellationToken = default)
    {
        if (endpoint is not DnsEndPoint dns)
        {
            return await inner.ConnectAsync(endpoint, cancellationToken);
        }

        var cacheKey = $"{dns.Host}:{dns.Port}";
        if (_cache.TryGetValue(cacheKey, out IPEndPoint? cached) && cached is not null)
        {
            try
            {
                return await inner.ConnectAsync(cached, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                _cache.Remove(cacheKey);
            }
        }

        var entry = await Dns.GetHostEntryAsync(dns.Host, cancellationToken);
        foreach (var address in entry.AddressList)
        {
            var candidate = new IPEndPoint(address, dns.Port);
            try
            {
                var ctx = await inner.ConnectAsync(candidate, cancellationToken);
                _cache.Set(cacheKey, candidate, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ttl,
                    Size = 1
                });
                return ctx;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Try the next resolved IP address.
            }
        }

        throw new InvalidOperationException($"Unable to connect to {dns.Host}:{dns.Port}.");
    }

    public void Dispose() => _cache.Dispose();
}
