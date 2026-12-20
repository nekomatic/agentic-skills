// Licensed under the MIT License.
// Original .NET 8-10 skeleton: immutable options for a typed HttpClient.

namespace Example.HttpClient.Catalog;

internal sealed record CatalogClientOptions
{
    public required Uri BaseAddress { get; init; }
    public required IReadOnlySet<string> AllowedHosts { get; init; }
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan PooledConnectionLifetime { get; init; } = TimeSpan.FromMinutes(2);
    public int MaxBatchSize { get; init; } = 100;
    public long MaxDownloadBytes { get; init; } = 50L * 1024 * 1024;
}
