// Design skeleton (.NET 8-10): Fail-closed Multi-IdP JWT + Cookie/YARP BFF + DPoP replay store.
// Note: Duende.BFF runtime requires commercial licensing; YARP + Cookie + OpenIddict is MIT/Apache-2.0.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SecurityExamples.JwtDpopBff;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

var entraIssuer = builder.Configuration["Auth:Entra:Issuer"]
    ?? throw new InvalidOperationException("Missing Auth:Entra:Issuer.");
var entraAudience = builder.Configuration["Auth:Entra:Audience"]
    ?? throw new InvalidOperationException("Missing Auth:Entra:Audience.");
var partnerIssuer = builder.Configuration["Auth:Partner:Issuer"]
    ?? throw new InvalidOperationException("Missing Auth:Partner:Issuer.");
var partnerAudience = builder.Configuration["Auth:Partner:Audience"]
    ?? throw new InvalidOperationException("Missing Auth:Partner:Audience.");
var redisConn = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Redis.");
var ordersApiBase = builder.Configuration["Apis:Orders"]
    ?? throw new InvalidOperationException("Missing Apis:Orders.");
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redisConn);
builder.Services.AddSingleton<IServerSideTokenStore, ServerSideTokenStore>();
builder.Services.AddSingleton<IDpopReplayCache, RedisDpopReplayCache>();

var selectorHandler = new JsonWebTokenHandler();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "MultiAuth";
        options.DefaultChallengeScheme = "RejectUnknown";
    })
    .AddPolicyScheme("MultiAuth", "Cookie or Isolated Multi-IdP JWT", options =>
    {
        options.ForwardDefaultSelector = ctx =>
        {
            var auth = ctx.Request.Headers.Authorization.ToString();
            if (string.IsNullOrEmpty(auth))
            {
                return CookieAuthenticationDefaults.AuthenticationScheme;
            }

            if (!auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return "RejectUnknown";
            }

            var token = auth["Bearer ".Length..].Trim();
            if (!selectorHandler.CanReadToken(token))
            {
                return "RejectUnknown";
            }

            return selectorHandler.ReadJsonWebToken(token).Issuer switch
            {
                var iss when string.Equals(iss, entraIssuer, StringComparison.Ordinal) => "EntraJwt",
                var iss when string.Equals(iss, partnerIssuer, StringComparison.Ordinal) => "PartnerJwt",
                _ => "RejectUnknown"
            };
        };
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "__Host-AppSession";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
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
    })
    .AddJwtBearer("EntraJwt", options => ConfigureStrictJwt(options, entraIssuer, entraAudience))
    .AddJwtBearer("PartnerJwt", options => ConfigureStrictJwt(options, partnerIssuer, partnerAudience))
    .AddScheme<AuthenticationSchemeOptions, RejectUnknownAuthHandler>("RejectUnknown", _ => { });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

builder.Services.AddCors(o => o.AddPolicy("Spa", p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .WithHeaders("Content-Type", "X-CSRF")
    .AllowCredentials()));

builder.Services.AddHttpClient("WebhookEgress")
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectCallback = static async (ctx, ct) =>
        {
            var ips = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            var safe = ips.FirstOrDefault(ip => !IsBlockedIp(ip))
                ?? throw new InvalidOperationException("Destination IP blocked by egress policy.");

            var socket = new Socket(safe.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(safe, ctx.DnsEndPoint.Port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    });

var app = builder.Build();

app.Use(static (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
    return next(ctx);
});

app.UseHsts();
app.UseRouting();
app.UseCors("Spa");
app.UseAuthentication();
app.UseAuthorization();

var apiGroup = app.MapGroup("/api/orders").RequireAuthorization();
apiGroup.AddEndpointFilter(static async (context, next) =>
{
    var method = context.HttpContext.Request.Method;
    if (!HttpMethods.IsGet(method) &&
        !HttpMethods.IsHead(method) &&
        !string.Equals(context.HttpContext.Request.Headers["X-CSRF"], "1", StringComparison.Ordinal))
    {
        return TypedResults.BadRequest("Missing required X-CSRF header.");
    }

    return await next(context);
});

apiGroup.MapForwarder("{*path}", ordersApiBase, new ForwarderRequestConfig
{
    ActivityTimeout = TimeSpan.FromSeconds(60)
}, transformBuilder =>
{
    transformBuilder.AddRequestTransform(static async ctx =>
    {
        ctx.ProxyRequest.Headers.Remove("Cookie");
        var store = ctx.HttpContext.RequestServices.GetRequiredService<IServerSideTokenStore>();
        var token = await store.GetValidAccessTokenAsync(ctx.HttpContext.User, ctx.CancellationToken);
        if (string.IsNullOrEmpty(token))
        {
            ctx.HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        ctx.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    });
});

app.Run();

static void ConfigureStrictJwt(JwtBearerOptions options, string authority, string audience)
{
    options.Authority = authority;
    options.Audience = audience;
    options.RequireHttpsMetadata = true;
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = authority,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        ValidTypes = ["at+jwt"]
    };
}

static bool IsBlockedIp(IPAddress ip)
{
    if (ip.IsIPv4MappedToIPv6) { ip = ip.MapToIPv4(); }
    if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
    {
        return true;
    }

    if (ip.AddressFamily == AddressFamily.InterNetwork)
    {
        var b = ip.GetAddressBytes();
        return b[0] == 0
            || b[0] == 10
            || (b[0] == 100 && b[1] is >= 64 and <= 127)
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254);
    }

    var b6 = ip.GetAddressBytes();
    return (b6[0] & 0xFE) == 0xFC || (b6[0] == 0xFE && (b6[1] & 0xC0) == 0x80);
}
