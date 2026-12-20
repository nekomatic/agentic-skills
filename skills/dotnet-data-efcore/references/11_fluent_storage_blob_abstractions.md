# 11. FluentStorage Blob Storage Abstractions (.NET 8--10)

`FluentStorage` (MIT, formerly Storage.Net) provides a unified `IBlobStorage`
interface over Azure Blob Storage, AWS S3, Google Cloud Storage, local disk,
FTP, and in-memory storage so application services stay decoupled from vendor
SDKs and switch providers purely at the composition root.

## Provider Comparison

| Provider | Package | Typical Use / Auth |
| --- | --- | --- |
| Local filesystem | `FluentStorage` (built-in) | Local dev & fast credential-free integration tests (`DirectoryFiles`) |
| In-memory | `FluentStorage` (built-in) | Isolated unit tests only |
| Azure Blob Storage | `FluentStorage.Azure.Blobs` | Production Azure (prefer managed identity / Key Vault over shared keys) |
| AWS S3 | `FluentStorage.AWS.S3` | Production AWS (prefer IAM role / IRSA over static access keys) |
| Google Cloud Storage | `FluentStorage.GCP` | Production GCP (workload identity / service account) |
| FTP | `FluentStorage.FTP` | Legacy partner interchange (prefer SFTP/FTPS with TLS) |

## Composition-Root Registration (No `null!` or Hardcoded Secrets)

Register `IBlobStorage` once as a **singleton** (providers manage internal
connection pooling) and fail fast on missing configuration values instead of
using `!` null-forgiving operators or committing credentials to `appsettings.json`.

```csharp
using FluentStorage;
using FluentStorage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

internal static class BlobStorageRegistration
{
    public static IServiceCollection AddAppBlobStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = configuration["Storage:Provider"] ?? "local";

        services.AddSingleton<IBlobStorage>(_ => provider switch
        {
            "azure" => StorageFactory.Blobs.AzureBlobStorageWithSharedKey(
                RequireSetting(configuration, "Storage:Azure:AccountName"),
                RequireSetting(configuration, "Storage:Azure:AccountKey")),

            "aws" => StorageFactory.Blobs.AwsS3(
                RequireSetting(configuration, "Storage:Aws:AccessKeyId"),
                RequireSetting(configuration, "Storage:Aws:SecretAccessKey"),
                RequireSetting(configuration, "Storage:Aws:BucketName"),
                RequireSetting(configuration, "Storage:Aws:Region")),

            _ => StorageFactory.Blobs.DirectoryFiles(
                configuration["Storage:Local:Path"] ?? "/data/blobs")
        });

        services.AddScoped<DocumentBlobService>();
        return services;
    }

    private static string RequireSetting(IConfiguration config, string key)
    {
        var value = config[key];
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Missing required configuration key '{key}'.");
        return value;
    }
}
```

Prefer cloud-native managed identity / workload identity constructors wherever
supported, and store any required secrets in Key Vault, Secrets Manager, user
secrets, or environment variables.

## Streaming Uploads, Downloads & Key Hygiene

Always stream blobs larger than a few megabytes via `OpenReadAsync` /
`WriteAsync` with `Stream` instead of buffering into `MemoryStream.ToArray()`.
Sanitize every user-supplied segment and build deterministic tenant-scoped keys
(`tenants/{tenantId}/{year}/{randomId}`).

```csharp
using FluentStorage.Blobs;

internal sealed class DocumentBlobService(IBlobStorage storage)
{
    public async Task UploadStreamAsync(
        Guid tenantId,
        int year,
        Stream content,
        CancellationToken ct)
    {
        var blobKey = BuildTenantKey(tenantId, year);
        await storage.WriteAsync(blobKey, content, append: false, ct);
    }

    public async Task<bool> CopyToAsync(
        string blobKey,
        Stream destination,
        CancellationToken ct)
    {
        var exists = await storage.ExistsAsync([blobKey], ct);
        if (!exists.FirstOrDefault())
            return false;

        await using var source = await storage.OpenReadAsync(blobKey, ct);
        await source.CopyToAsync(destination, ct);
        return true;
    }

    public Task DeleteBatchAsync(IReadOnlyCollection<string> blobKeys, CancellationToken ct) =>
        storage.DeleteAsync(blobKeys, ct);

    private static string BuildTenantKey(Guid tenantId, int year) =>
        $"tenants/{tenantId:N}/{year:D4}/{Guid.NewGuid():N}";
}
```

## Listing & Batch Operations

- Use hierarchical prefixes (`tenants/{tenantId}/documents/{year}/`) and pass
  `recurse: false` where possible to avoid enumerating millions of blobs.
- Call `DeleteAsync(paths, ct)` in bounded batches rather than deleting one blob
  per HTTP request inside a loop.
- Wrap cloud storage calls in `Microsoft.Extensions.Resilience` / Polly retry
  policies with jittered backoff for transient `429` / `5xx` network faults.

## Checklist

- [ ] Application code depends strictly on `IBlobStorage` (concrete provider only at composition root).
- [ ] `IBlobStorage` registered as a singleton with fail-fast config validation (zero `!` suppressions).
- [ ] Credentials come from managed identity, Key Vault, user secrets, or env vars (never committed JSON).
- [ ] Large transfers stream via `OpenReadAsync`/`WriteAsync` (zero `MemoryStream.ToArray()` spikes).
- [ ] Blob keys use tenant-scoped prefixes and server-generated IDs (zero unsanitized client filenames).
- [ ] Batch deletes and transient retry policies are wired for production cloud providers.
