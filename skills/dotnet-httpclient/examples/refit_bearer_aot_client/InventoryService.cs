// Licensed under the MIT License.
// Original .NET 8-10 skeleton: safe IApiResponse<T> error discrimination,
// deterministic disposal, sanitized filename upload, and bounded paging.

using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Refit;

namespace Example.HttpClient.Inventory;

public sealed record InventoryLookupResult(
    bool Found,
    InventoryItemDto? Item,
    string? ErrorCode)
{
    public static InventoryLookupResult Hit(InventoryItemDto item) => new(true, item, null);
    public static InventoryLookupResult Missing() => new(false, null, "Inventory.NotFound");
}

internal sealed class DownstreamInventoryException(int statusCode, string message)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

internal sealed class InventoryService(
    IInventoryApi api,
    ILogger<InventoryService> logger)
{
    public async Task<InventoryLookupResult> GetItemAsync(Guid id, CancellationToken ct)
    {
        using var response = await api.GetByIdAsync(id, ct).ConfigureAwait(false);
        if (response.IsSuccessful && response.Content is { } item)
        {
            return InventoryLookupResult.Hit(item);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return InventoryLookupResult.Missing();
        }

        logger.LogWarning(
            "Inventory lookup failed: Received={Received} Status={StatusCode}",
            response.IsReceived,
            (int)response.StatusCode);

        throw new DownstreamInventoryException(
            (int)response.StatusCode,
            "Upstream inventory request failed.");
    }

    public async IAsyncEnumerable<InventoryItemDto> EnumerateBoundedAsync(
        int maxPages,
        IReadOnlyList<string>? tags,
        [EnumeratorCancellation] CancellationToken ct)
    {
        string? token = null;
        for (var page = 0; page < maxPages; page++)
        {
            using var response = await api.ListPageAsync(token, tags, ct).ConfigureAwait(false);
            if (!response.IsSuccessful || response.Content is null)
            {
                throw new DownstreamInventoryException(
                    (int)response.StatusCode,
                    "Upstream inventory paging request failed.");
            }

            foreach (var item in response.Content.Items)
            {
                yield return item;
            }

            var next = response.Content.ContinuationToken;
            if (string.IsNullOrEmpty(next) || string.Equals(next, token, StringComparison.Ordinal))
            {
                yield break;
            }

            token = next;
        }
    }

    public async Task<UploadReceiptDto> UploadDocumentAsync(
        Stream content,
        string untrustedFileName,
        string category,
        CancellationToken ct)
    {
        var safeFileName = Path.GetFileName(untrustedFileName);
        var part = new StreamPart(content, safeFileName, "application/pdf");

        using var response = await api.UploadDocumentAsync(part, category, ct).ConfigureAwait(false);
        if (!response.IsSuccessful || response.Content is null)
        {
            throw new DownstreamInventoryException(
                (int)response.StatusCode,
                "Upstream document upload failed.");
        }

        return response.Content;
    }
}
