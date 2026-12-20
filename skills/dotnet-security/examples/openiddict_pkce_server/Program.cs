// Design skeleton (.NET 8-10): Apache-2.0 OpenIddict OAuth 2.0/OIDC server with PKCE,
// Client Credentials, RFC 8693 Token Exchange, and env-gated X.509 certificates.

using System.Security.Cryptography.X509Certificates;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using SecurityExamples.OpenIddictPkceServer;

var builder = WebApplication.CreateBuilder(args);

var authDbConn = builder.Configuration.GetConnectionString("AuthDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:AuthDb.");

builder.Services.AddDbContext<AuthDbContext>(options =>
{
    options.UseNpgsql(authDbConn);
    options.UseOpenIddict();
});

builder.Services.AddOpenIddict()
    .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AuthDbContext>())
    .AddServer(options =>
    {
        options.SetAuthorizationEndpointUris("/connect/authorize")
               .SetTokenEndpointUris("/connect/token")
               .SetEndSessionEndpointUris("/connect/logout")
               .SetUserInfoEndpointUris("/connect/userinfo");

        options.AllowAuthorizationCodeFlow()
               .AllowRefreshTokenFlow()
               .AllowClientCredentialsFlow()
               .AllowTokenExchangeFlow()
               .RequireProofKeyForCodeExchange();

        options.SetAccessTokenLifetime(TimeSpan.FromMinutes(10));
        options.RegisterScopes(
            OpenIddictConstants.Scopes.OpenId,
            OpenIddictConstants.Scopes.Profile,
            OpenIddictConstants.Scopes.Email,
            OpenIddictConstants.Scopes.OfflineAccess,
            "orders.read",
            "orders.write",
            "downstream.read");

        if (builder.Environment.IsDevelopment())
        {
            options.AddDevelopmentEncryptionCertificate()
                   .AddDevelopmentSigningCertificate();
        }
        else
        {
            var encryptionThumbprint = builder.Configuration["Certs:EncryptionThumbprint"]
                ?? throw new InvalidOperationException("Missing Certs:EncryptionThumbprint.");
            var signingThumbprint = builder.Configuration["Certs:SigningThumbprint"]
                ?? throw new InvalidOperationException("Missing Certs:SigningThumbprint.");

            options.AddEncryptionCertificate(LoadStoreCertificate(encryptionThumbprint))
                   .AddSigningCertificate(LoadStoreCertificate(signingThumbprint));
        }

        options.UseAspNetCore()
               .EnableAuthorizationEndpointPassthrough()
               .EnableTokenEndpointPassthrough()
               .EnableEndSessionEndpointPassthrough()
               .EnableUserInfoEndpointPassthrough()
               .EnableStatusCodePagesIntegration();
    })
    .AddValidation(options =>
    {
        options.UseLocalServer();
        options.UseAspNetCore();
    });

var app = builder.Build();

app.UseHsts();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/connect/token", AuthorizationEndpointHandlers.ExchangeAsync);

app.Run();

static X509Certificate2 LoadStoreCertificate(string thumbprint)
{
    using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
    store.Open(OpenFlags.ReadOnly);
    var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: true);
    return matches.Count > 0
        ? matches[0]
        : throw new InvalidOperationException($"Valid certificate not found for thumbprint {thumbprint}.");
}

internal sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options);
