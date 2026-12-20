using System.Collections.Immutable;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace SecurityExamples.OpenIddictPkceServer;

internal static class AuthorizationEndpointHandlers
{
    public static async Task<IResult> ExchangeAsync(
        HttpContext httpContext,
        IOpenIddictApplicationManager apps,
        CancellationToken ct)
    {
        var request = httpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("OpenIddict server request missing.");

        if (request.IsClientCredentialsGrantType())
        {
            return await HandleClientCredentialsAsync(request, apps, ct);
        }

        if (request.IsTokenExchangeGrantType())
        {
            return await HandleTokenExchangeAsync(httpContext, request, ct);
        }

        return TypedResults.Forbid(
            authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
    }

    private static async Task<IResult> HandleClientCredentialsAsync(
        OpenIddictRequest request,
        IOpenIddictApplicationManager apps,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.ClientId))
        {
            return TypedResults.Forbid(
                authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var application = await apps.FindByClientIdAsync(request.ClientId, ct);
        if (application is null)
        {
            return TypedResults.Forbid(
                authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var identity = new ClaimsIdentity(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            Claims.Name,
            Claims.Role);

        identity.SetClaim(Claims.Subject, await apps.GetClientIdAsync(application, ct));
        identity.SetClaim(Claims.Name, await apps.GetDisplayNameAsync(application, ct));
        identity.SetScopes(request.GetScopes());
        identity.SetResources("orders_api");
        identity.SetDestinations(claim => GetDestinations(claim, identity));

        return TypedResults.SignIn(
            new ClaimsPrincipal(identity),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<IResult> HandleTokenExchangeAsync(
        HttpContext httpContext,
        OpenIddictRequest request,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var subjectResult = await httpContext.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (!subjectResult.Succeeded || subjectResult.Principal is null)
        {
            return TypedResults.Forbid(
                authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        // Critical: intersect requested scopes with subject scopes to prevent privilege escalation.
        var subjectScopes = subjectResult.Principal.GetScopes();
        var grantedScopes = request.GetScopes()
            .Intersect(subjectScopes, StringComparer.Ordinal)
            .ToImmutableArray();

        if (grantedScopes.IsEmpty || string.IsNullOrEmpty(request.ClientId))
        {
            return TypedResults.Forbid(
                authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var identity = new ClaimsIdentity(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            Claims.Name,
            Claims.Role);

        identity.SetClaim(Claims.Subject, subjectResult.Principal.GetClaim(Claims.Subject));
        identity.SetClaim(Claims.Name, subjectResult.Principal.GetClaim(Claims.Name));
        identity.SetClaim("act", new JsonObject { ["sub"] = request.ClientId });
        identity.SetScopes(grantedScopes);
        identity.SetResources("downstream_api");
        identity.SetDestinations(claim => GetDestinations(claim, identity));

        return TypedResults.SignIn(
            new ClaimsPrincipal(identity),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    public static IEnumerable<string> GetDestinations(Claim claim, ClaimsIdentity identity)
    {
        switch (claim.Type)
        {
            case Claims.Name or Claims.PreferredUsername:
                yield return Destinations.AccessToken;
                if (identity.HasScope(Scopes.Profile))
                {
                    yield return Destinations.IdentityToken;
                }
                yield break;

            case Claims.Email:
                yield return Destinations.AccessToken;
                if (identity.HasScope(Scopes.Email))
                {
                    yield return Destinations.IdentityToken;
                }
                yield break;

            case "AspNet.Identity.SecurityStamp":
                yield break;

            default:
                yield return Destinations.AccessToken;
                yield break;
        }
    }
}
