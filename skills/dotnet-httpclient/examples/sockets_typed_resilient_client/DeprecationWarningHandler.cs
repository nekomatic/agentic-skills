// Licensed under the MIT License.
// Original .NET 8-10 skeleton: path-only deprecation header telemetry handler.

using Microsoft.Extensions.Logging;

namespace Example.HttpClient.Catalog;

internal sealed class DeprecationWarningHandler(
    ILogger<DeprecationWarningHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        var response = await base.SendAsync(request, ct).ConfigureAwait(false);
        if (response.Headers.TryGetValues("Sunset", out var sunsetValues))
        {
            var pathOnly = request.RequestUri?.GetLeftPart(UriPartial.Path) ?? "unknown";
            logger.LogWarning(
                "Deprecated outbound endpoint {Path}; Sunset={Sunset}",
                pathOnly,
                string.Join(",", sunsetValues));
        }

        return response;
    }
}
