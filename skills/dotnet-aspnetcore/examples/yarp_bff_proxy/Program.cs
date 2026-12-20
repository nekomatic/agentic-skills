using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Yarp.ReverseProxy.Forwarder;
using YarpBffProxy;

var builder = WebApplication.CreateBuilder(args);

var ordersOrigin = builder.Configuration["ReverseProxy:OrdersOrigin"]
    ?? throw new InvalidOperationException("ReverseProxy:OrdersOrigin is required.");
if (!Uri.TryCreate(ordersOrigin, UriKind.Absolute, out var originUri)
    || originUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("ReverseProxy:OrdersOrigin must be an absolute HTTPS URI.");
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(IPNetwork.Parse("10.0.0.0/24"));
    options.ForwardLimit = 1;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "__Host-BffSession";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("ApiAccess", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("scope", "orders.read"));

builder.Services.AddHttpForwarder();

var app = builder.Build();

using var invoker = new HttpMessageInvoker(new SocketsHttpHandler
{
    UseProxy = false,
    AllowAutoRedirect = false,
    AutomaticDecompression = DecompressionMethods.None,
    UseCookies = false,
    EnableMultipleHttp2Connections = true,
    ActivityHeadersPropagator = new ReverseProxyPropagator(DistributedContextPropagator.Current),
    ConnectTimeout = TimeSpan.FromSeconds(15)
});

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health/ready", () => TypedResults.Ok("ready")).AllowAnonymous().ShortCircuit();

var forwardConfig = new ForwarderRequestConfig { ActivityTimeout = TimeSpan.FromSeconds(60) };
var transformer = new BffTokenTransformer(ordersOrigin);

app.MapForwarder("/api/orders/{**remainder}", ordersOrigin, forwardConfig, transformer, invoker)
    .RequireAuthorization("ApiAccess");

app.Run();
