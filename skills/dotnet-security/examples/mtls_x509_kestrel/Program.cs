// Design skeleton (.NET 8-10): Kestrel mTLS, trusted proxy certificate forwarding
// (KnownIPNetworks on .NET 10), rolling issuer/thumbprint allowlist, and azpacr == "2" policy.

using System.Collections.Frozen;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authentication.Certificate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.Options;
using SecurityExamples.MtlsX509;

var builder = WebApplication.CreateBuilder(args);

var rawMtls = builder.Configuration.GetSection(MtlsOptions.SectionName);
builder.Services.AddSingleton<IOptions<MtlsOptions>>(_ => Options.Create(new MtlsOptions
{
    AllowedIssuers = (rawMtls.GetSection("AllowedIssuers").Get<string[]>() ?? [])
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase),
    AllowedThumbprints = (rawMtls.GetSection("AllowedThumbprints").Get<string[]>() ?? [])
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase),
    ProxyHeaderName = rawMtls["ProxyHeaderName"] ?? "X-ARR-ClientCert"
}));

var proxyCidr = builder.Configuration["Proxy:TrustedCidr"];
if (!string.IsNullOrWhiteSpace(proxyCidr))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
#if NET10_0_OR_GREATER
        options.KnownIPNetworks.Clear();
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxyCidr));
#else
        var parsedIp = IPAddress.Parse(proxyCidr.Split('/')[0]);
        options.KnownProxies.Clear();
        options.KnownProxies.Add(parsedIp);
#endif
    });

    builder.Services.AddCertificateForwarding(options =>
    {
        options.CertificateHeader = rawMtls["ProxyHeaderName"] ?? "X-ARR-ClientCert";
        options.HeaderConverter = CertificateLoaderHelper.TryParseForwardedCertHeader;
    });
}

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ConfigureHttpsDefaults(https =>
    {
        https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
    });
});

builder.Services.AddAuthentication(CertificateAuthenticationDefaults.AuthenticationScheme)
    .AddCertificate(options =>
    {
        options.AllowedCertificateTypes = CertificateTypes.Chained;
        options.RevocationMode = X509RevocationMode.Online;
        options.RevocationFlag = X509RevocationFlag.ExcludeRoot;
        options.ValidateCertificateUse = true;
        options.ValidateValidityPeriod = true;

        options.Events = new CertificateAuthenticationEvents
        {
            OnCertificateValidated = static ctx =>
            {
                var mtls = ctx.HttpContext.RequestServices
                    .GetRequiredService<IOptions<MtlsOptions>>().Value;
                var cert = ctx.ClientCertificate;

                if (!mtls.AllowedIssuers.Contains(cert.IssuerName.Name) ||
                    !mtls.AllowedThumbprints.Contains(cert.Thumbprint))
                {
                    ctx.Fail("Client certificate issuer or thumbprint is not authorized.");
                    return Task.CompletedTask;
                }

                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, cert.Thumbprint, ClaimValueTypes.String, ctx.Options.ClaimsIssuer),
                    new Claim(ClaimTypes.Name, cert.Subject, ClaimValueTypes.String, ctx.Options.ClaimsIssuer)
                };
                ctx.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, ctx.Scheme.Name));
                ctx.Success();
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("CertBackedService", policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(static ctx =>
            string.Equals(ctx.User.FindFirst("azpacr")?.Value, "2", StringComparison.Ordinal)));

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(proxyCidr))
{
    app.UseForwardedHeaders();
    app.UseCertificateForwarding();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/mtls/whoami", static (ClaimsPrincipal user) =>
    TypedResults.Ok(new { subject = user.FindFirst(ClaimTypes.NameIdentifier)?.Value }))
    .RequireAuthorization();

app.Run();
