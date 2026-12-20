// Licensed under the MIT License.
// Original .NET 8-10 skeleton: typed HttpClient with bounded batch queries,
// ResponseHeadersRead streaming, null-safe STJ context parsing, and metadata.

using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Http.Diagnostics;
using Microsoft.Extensions.Options;

namespace Example.HttpClient.Catalog;

public interface ICatalogClient
{
    Task<CatalogItemDto?> GetByIdAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<CatalogItemDto>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct);
    Task DownloadArtifactAsync(string artifactId, Stream destination, CancellationToken ct);
}

internal sealed class CatalogClient(
    HttpClient http,
    IOptions<CatalogClientOptions> options) : ICatalogClient
{
    public async Task<CatalogItemDto?> GetByIdAsync(int id, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/catalog/items/{id}");
        request.SetRequestMetadata(new RequestMetadata
        {
            DependencyName = "CatalogApi",
            RequestName = "GetItemById",
            RequestRoute = "/api/catalog/items/{id}"
        });

        using var response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(
            CatalogJsonContext.Default.CatalogItemDto,
            ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CatalogItemDto>> GetByIdsAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        if (ids.Count > options.Value.MaxBatchSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ids),
                $"Batch size must be <= {options.Value.MaxBatchSize}.");
        }

        var query = string.Join("&", ids.Select(static id => $"ids={id}"));
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/catalog/items/batch?{query}");
        request.SetRequestMetadata(new RequestMetadata
        {
            DependencyName = "CatalogApi",
            RequestName = "GetItemsByIds",
            RequestRoute = "/api/catalog/items/batch"
        });

        using var response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
        var items = await response.Content.ReadFromJsonAsync(
            CatalogJsonContext.Default.IReadOnlyListCatalogItemDto,
            ct).ConfigureAwait(false);

        return items ?? [];
    }

    public async Task DownloadArtifactAsync(
        string artifactId,
        Stream destination,
        CancellationToken ct)
    {
        var maxBytes = options.Value.MaxDownloadBytes;
        var escapedId = Uri.EscapeDataString(artifactId);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/catalog/artifacts/{escapedId}");
        request.SetRequestMetadata(new RequestMetadata
        {
            DependencyName = "CatalogApi",
            RequestName = "DownloadArtifact",
            RequestRoute = "/api/catalog/artifacts/{artifactId}"
        });

        using var response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is { } declaredLength && declaredLength > maxBytes)
        {
            throw new InvalidDataException("Artifact exceeds maximum allowed download size.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await CopyBoundedAsync(source, destination, maxBytes, ct).ConfigureAwait(false);
    }

    private static async Task CopyBoundedAsync(
        Stream source,
        Stream destination,
        long maxBytes,
        CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        long totalRead = 0;

        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
            if (totalRead > maxBytes)
            {
                throw new InvalidDataException("Artifact stream exceeded maximum allowed size.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
        }
    }
}
