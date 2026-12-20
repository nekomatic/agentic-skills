using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using StreamingUploads;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Limits.MaxRequestBodySize = 1 * 1024 * 1024;
    kestrel.Limits.MinRequestBodyDataRate =
        new MinDataRate(bytesPerSecond: 240, gracePeriod: TimeSpan.FromSeconds(5));
});

builder.Services.Configure<FormOptions>(options =>
{
    options.ValueCountLimit = 128;
    options.KeyLengthLimit = 128;
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "__Host-Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(_ => Channel.CreateBounded<IngestLine>(
    new BoundedChannelOptions(1024)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true
    }));
builder.Services.AddSingleton(sp => sp.GetRequiredService<Channel<IngestLine>>().Reader);
builder.Services.AddSingleton(sp => sp.GetRequiredService<Channel<IngestLine>>().Writer);
builder.Services.AddHostedService<LineIngestWorker>();

builder.Services.AddAuthentication();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("UploadsWrite", p => p.RequireAuthenticatedUser());

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

var uploadRoot = Path.Combine(app.Environment.ContentRootPath, "App_Data", "Uploads");
app.MapUploadEndpoints(uploadRoot);
app.Run();
