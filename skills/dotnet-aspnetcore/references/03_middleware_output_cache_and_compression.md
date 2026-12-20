# 03. Output Caching, Compression & Trailing Headers (.NET 8--10)

## Contents

- [1. Output Cache Policies, Bounds & Tag Eviction](#1-output-cache-policies-bounds--tag-eviction)
- [2. Request Decompression & Zip-Bomb Defense](#2-request-decompression--zip-bomb-defense)
- [3. Response Compression (`BREACH` Default) & Trailing Headers](#3-response-compression-breach-default--trailing-headers)
- [4. Bad -> Good Diff](#4-bad---good-diff)
- [Checklist](#checklist)

Balance performance with strict cache-isolation, zip-bomb defense, and BREACH
side-channel hygiene.

## 1. Output Cache Policies, Bounds & Tag Eviction

Always bound `SizeLimit` and `MaximumBodySize`, configure opt-in named policies
(avoid default-on `AddBasePolicy(b => b.Cache())` which risks caching private
responses), and evict tags immediately after committed writes:

```csharp
builder.Services.AddOutputCache(options =>
{
    options.SizeLimit = 100 * 1024 * 1024;
    options.MaximumBodySize = 1 * 1024 * 1024;
    options.AddPolicy("CatalogPublic", b => b
        .Expire(TimeSpan.FromSeconds(60))
        .SetVaryByQuery("page", "pageSize")
        .Tag("catalog"));
});

var app = builder.Build();
app.UseRouting();
app.UseCors("SpaPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapGet("/api/catalog", ListCatalogAsync).CacheOutput("CatalogPublic");

private static async Task<NoContent> DeleteItemAsync(
    int id,
    IItemStore store,
    IOutputCacheStore cache,
    CancellationToken ct)
{
    await store.DeleteAsync(id, ct);
    await cache.EvictByTagAsync("catalog", ct);
    return TypedResults.NoContent();
}
```

Never cache personalized or authenticated payloads globally without varying by
a verified user/tenant claim.

## 2. Request Decompression & Zip-Bomb Defense

`AddRequestDecompression` lazily wraps `HttpRequest.Body` for `br`, `deflate`,
and `gzip` without double buffering. Keeping Kestrel's `MaxRequestBodySize` (or
per-endpoint `[RequestSizeLimit]`) active stops zip-bomb expansion by throwing
`InvalidOperationException` when decompressed bytes exceed the limit. Map
malformed/oversized compressed payloads to HTTP `400`:

```csharp
builder.Services.AddRequestDecompression(options =>
{
    options.DecompressionProviders.Clear();
    options.DecompressionProviders.Add("gzip", new GzipDecompressionProvider());
    options.DecompressionProviders.Add("br", new BrotliDecompressionProvider());
});
builder.WebHost.ConfigureKestrel(k =>
{
    k.Limits.MaxRequestBodySize = 2 * 1024 * 1024; // Ceiling on expanded body
});

app.Use(async (ctx, next) =>
{
    try
    {
        await next(ctx);
    }
    catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException
        && ctx.Request.Headers.ContainsKey("Content-Encoding")
        && !ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Malformed or oversized compressed request body."
        });
    }
});
app.UseRequestDecompression();
```

## 3. Response Compression (`BREACH` Default) & Trailing Headers

Keep `EnableForHttps = false` on dynamic responses combining secrets or CSRF
tokens with attacker-controlled reflected input (BREACH side-channel). Use
`CompressionLevel.Fastest` to prevent CPU saturation, and skip already
compressed MIME types (`image/png`, `application/zip`, `video/mp4`):

```csharp
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = false; // Enable only after BREACH review
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes
        .Concat(["application/problem+json"]);
});

builder.Services.Configure<BrotliCompressionProviderOptions>(
    o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(
    o => o.Level = CompressionLevel.Fastest);
```

For HTTP/2 and HTTP/3 streaming checksums or post-stream diagnostics, always
check `response.SupportsTrailers()` before declaring and appending trailers:

```csharp
app.MapGet("/api/stream-digest", async (HttpResponse response, CancellationToken ct) =>
{
    if (response.SupportsTrailers())
    {
        response.DeclareTrailer("X-Content-Sha256");
    }

    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var chunk = "chunk-payload\n"u8;
    hash.AppendData(chunk);
    var dst = response.BodyWriter.GetSpan(chunk.Length);
    chunk.CopyTo(dst);
    response.BodyWriter.Advance(chunk.Length);
    await response.BodyWriter.FlushAsync(ct);

    if (response.SupportsTrailers())
    {
        response.AppendTrailer(
            "X-Content-Sha256",
            Convert.ToHexString(hash.GetHashAndReset()));
    }
});
```

## 4. Bad -> Good Diff

```diff
- app.UseOutputCache();
- app.UseCors("Spa"); // Cached entries drop CORS headers!
- app.MapPost("/ingest", IngestAsync).WithMetadata(new DisableRequestSizeLimitAttribute());
- builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
+ app.UseCors("Spa"); app.UseAuthentication(); app.UseAuthorization(); app.UseOutputCache();
+ app.MapPost("/ingest", IngestAsync).WithMetadata(new RequestSizeLimitAttribute(2 * 1024 * 1024));
+ builder.Services.AddResponseCompression(o => o.EnableForHttps = false);
```

## Checklist

- `[ ]` `UseOutputCache` runs strictly after `UseRouting`, `UseCors`, `UseAuthentication`, and `UseAuthorization`.
- `[ ]` `SizeLimit` and `MaximumBodySize` are explicitly bounded; opt-in named policies only.
- `[ ]` `AddRequestDecompression` retains `MaxRequestBodySize` and maps malformed/oversized streams to `400`.
- `[ ]` `EnableForHttps` stays `false` when responses combine secrets/CSRF tokens with reflected text.
- `[ ]` `SupportsTrailers()` guards every `DeclareTrailer` / `AppendTrailer` call.
