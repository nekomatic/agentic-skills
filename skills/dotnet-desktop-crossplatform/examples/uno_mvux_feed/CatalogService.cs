using System.Collections.Immutable;
using System.Net.Http.Json;

namespace CrossPlatformDesktop.UnoMvux;

internal interface ICatalogService
{
    Task<CatalogOutcome<ImmutableArray<CatalogEntry>>> SearchAsync(string query, CancellationToken ct);
}

internal sealed class CatalogService(HttpClient http) : ICatalogService
{
    public async Task<CatalogOutcome<ImmutableArray<CatalogEntry>>> SearchAsync(
        string query,
        CancellationToken ct)
    {
        if (!string.Equals(http.BaseAddress?.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return new CatalogOutcome<ImmutableArray<CatalogEntry>>.Failed(0, "HTTPS endpoint is required.");
        }

        string path = string.IsNullOrWhiteSpace(query)
            ? "/v1/catalog"
            : $"/v1/catalog?q={Uri.EscapeDataString(query.Trim())}";

        try
        {
            using var response = await http.GetAsync(path, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new CatalogOutcome<ImmutableArray<CatalogEntry>>.Failed(
                    (int)response.StatusCode,
                    "Catalog request failed.");
            }

            var items = await response.Content
                .ReadFromJsonAsync(
                    CatalogJsonContext.Default.ImmutableArrayCatalogEntry,
                    ct)
                .ConfigureAwait(false);

            return new CatalogOutcome<ImmutableArray<CatalogEntry>>.Ok(items);
        }
        catch (HttpRequestException)
        {
            return new CatalogOutcome<ImmutableArray<CatalogEntry>>.Failed(0, "Network unavailable.");
        }
    }
}
