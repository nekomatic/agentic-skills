// Design skeleton (.NET 8-10): Persistent encrypted Data Protection ring, AddKeyPerFile,
// narrowed ManagedIdentityCredential, ErasingRedactor, and extended HTTP client logging.

using System.Security.Cryptography.X509Certificates;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Compliance.Redaction;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Http.Diagnostics;
using SecurityExamples.AeadDataProtection;

var builder = WebApplication.CreateBuilder(args);

var secretsDir = builder.Configuration["Secrets:Dir"] ?? "/run/secrets";
if (Directory.Exists(secretsDir))
{
    builder.Configuration.AddKeyPerFile(options =>
    {
        options.FileProvider = new PhysicalFileProvider(secretsDir);
        options.Optional = true;
        options.ReloadOnChange = true;
        options.SectionDelimiter = "--";
        options.IgnoreCondition = fileName => fileName.StartsWith('.');
    });
}

builder.Services.AddOptions<ExternalApiOptions>()
    .BindConfiguration(ExternalApiOptions.SectionName)
    .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey), "ExternalApi:ApiKey is required.")
    .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _), "ExternalApi:BaseUrl must be absolute.")
    .ValidateOnStart();

TokenCredential cloudCredential = builder.Environment.IsDevelopment()
    ? new DefaultAzureCredential(new DefaultAzureCredentialOptions
    {
        ExcludeInteractiveBrowserCredential = true
    })
    : new ManagedIdentityCredential(builder.Configuration["ManagedIdentity:ClientId"]);

builder.Services.AddSingleton(cloudCredential);

var dpBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("OrdersPlatform")
    .SetDefaultKeyLifetime(TimeSpan.FromDays(90));

if (builder.Environment.IsProduction())
{
    var keyDir = builder.Configuration["DataProtection:KeyDirectory"]
        ?? throw new InvalidOperationException("Missing DataProtection:KeyDirectory.");
    var thumbprint = builder.Configuration["DataProtection:KeyEncryptionThumbprint"]
        ?? throw new InvalidOperationException("Missing DataProtection:KeyEncryptionThumbprint.");

    dpBuilder.PersistKeysToFileSystem(new DirectoryInfo(keyDir));
    dpBuilder.ProtectKeysWithCertificate(LoadEncryptionCertificate(thumbprint));
}

builder.Logging.EnableRedaction();
builder.Services.AddRedaction(r => r.SetFallbackRedactor<ErasingRedactor>());

builder.Services.AddHttpClient("Partner")
    .AddExtendedHttpClientLogging(options =>
    {
        options.LogBody = false;
        options.RouteParameterRedactionMode = HttpRouteParameterRedactionMode.Strict;
        options.RequestHeadersDataClasses.Clear();
    });

builder.Services.AddSingleton<TenantTokenProtector>();
builder.Services.AddSingleton<AccountPasswordService>();

var app = builder.Build();
app.Run();

static X509Certificate2 LoadEncryptionCertificate(string thumbprint)
{
    using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
    store.Open(OpenFlags.ReadOnly);
    var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: true);
    return found.Count > 0
        ? found[0]
        : throw new InvalidOperationException("Key encryption certificate not found or expired.");
}

internal sealed record ExternalApiOptions
{
    public const string SectionName = "ExternalApi";
    public required string BaseUrl { get; init; }
    public required string ApiKey { get; init; }
}
