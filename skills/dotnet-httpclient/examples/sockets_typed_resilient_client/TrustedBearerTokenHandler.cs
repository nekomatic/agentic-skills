// Licensed under the MIT License.
// Original .NET 8-10 skeleton: transient DelegatingHandler attaching bearer
// tokens strictly to allowlisted HTTPS hosts on per-request headers.

using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Example.HttpClient.Catalog;

internal sealed class TrustedBearerTokenHandler(
    IHttpContextAccessor httpContextAccessor,
    IOptions<CatalogClientOptions> options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        var allowedHosts = options.Value.AllowedHosts;
        if (request.RequestUri is { Scheme: "https" } uri
            && allowedHosts.Contains(uri.Host)
            && httpContextAccessor.HttpContext is { } httpContext)
        {
            var token = await httpContext.GetTokenAsync("access_token");
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        return await base.SendAsync(request, ct).ConfigureAwait(false);
    }
}
