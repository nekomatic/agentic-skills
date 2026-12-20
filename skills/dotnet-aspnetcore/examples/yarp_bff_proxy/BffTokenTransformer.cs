using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Transforms;

namespace YarpBffProxy;

internal sealed class BffTokenTransformer(string allowedOrigin) : HttpTransformer
{
    public override async ValueTask TransformRequestAsync(
        HttpContext httpContext,
        HttpRequestMessage proxyRequest,
        string destinationPrefix,
        CancellationToken cancellationToken)
    {
        await base.TransformRequestAsync(httpContext, proxyRequest, destinationPrefix, cancellationToken);

        proxyRequest.Headers.Remove("X-User-Id");
        proxyRequest.Headers.Remove("X-Roles");
        proxyRequest.Headers.Remove("X-Tenant-Id");

        var ticket = await httpContext.AuthenticateAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);
        var accessToken = ticket.Properties?.GetTokenValue("access_token");
        if (!string.IsNullOrEmpty(accessToken))
        {
            proxyRequest.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", accessToken);
        }

        proxyRequest.RequestUri = RequestUtilities.MakeDestinationAddress(
            allowedOrigin,
            httpContext.Request.Path,
            httpContext.Request.QueryString);
        proxyRequest.Headers.Host = null;
    }
}
