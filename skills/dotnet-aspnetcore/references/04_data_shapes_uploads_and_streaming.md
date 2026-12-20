# 04. Data Shapes, Uploads, Streaming & Web Security (.NET 8--10)

## Contents

- [1. Layered Body Size Limits & Form Caps](#1-layered-body-size-limits--form-caps)
- [2. Buffered `IFormFile` vs Streaming `MultipartReader`](#2-buffered-iformfile-vs-streaming-multipartreader)
- [3. `PipeReader` Body Streaming -> Bounded `Channel`](#3-pipereader-body-streaming---bounded-channel)
- [4. `TypedResults.Stream`, Range Downloads & Path Safety](#4-typedresultsstream-range-downloads--path-safety)
- [5. Antiforgery, Local Redirects, `QueryHelpers` & Cookies](#5-antiforgery-local-redirects-queryhelpers--cookies)
- [6. `MapStaticAssets`, `IFileProvider` & XXE-Safe XML](#6-mapstaticassets-ifileprovider--xxe-safe-xml)

## 1. Layered Body Size Limits & Form Caps

Configure tight global defaults in Kestrel and raise limits only on explicit
upload endpoints. Never trust nullable `Request.ContentLength` alone (chunked
transfer omits it).

```csharp
builder.WebHost.ConfigureKestrel(k =>
{
    k.Limits.MaxRequestBodySize = 1 * 1024 * 1024;
    k.Limits.MinRequestBodyDataRate =
        new MinDataRate(bytesPerSecond: 240, gracePeriod: TimeSpan.FromSeconds(5));
});

builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 10 * 1024 * 1024;
    o.ValueCountLimit = 128;
    o.KeyLengthLimit = 128;
});
```

Override per endpoint via `IHttpMaxRequestBodySizeFeature` before reading the
stream, checking `feature is { IsReadOnly: false }`.

## 2. Buffered `IFormFile` vs Streaming `MultipartReader`

| Upload Shape | API | Safety Rule |
| --- | --- | --- |
| Small (`<= 10 MiB`), multi-file forms | `IFormFile` / `IFormFileCollection` | Cap count, per-file bytes, and combined bytes; allowlist extensions |
| Large (`> 10 MiB`--`100+ MiB`) | `MultipartReader` | Validate RFC 2046 boundary (`<= 70` chars); stream to temp file; track cumulative bytes |

Never trust client-supplied `file.FileName` or `ContentType`. Store uploads
outside `wwwroot` under `Path.GetRandomFileName()`, verify magic bytes for
sensitive formats, and delete partial files on failure:

```csharp
var reader = new MultipartReader(boundary, request.Body);
long totalBytes = 0;
const long MaxTotal = 100L * 1024 * 1024;

while (await reader.ReadNextSectionAsync(ct) is { } section)
{
    if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var cd)
        || string.IsNullOrEmpty(cd.FileName.Value))
    {
        continue;
    }

    var tempPath = Path.Combine(storageRoot, Path.GetRandomFileName());
    try
    {
        await using var target = File.Create(tempPath);
        var buffer = new byte[81920];
        int read;
        while ((read = await section.Body.ReadAsync(buffer, ct)) > 0)
        {
            totalBytes += read;
            if (totalBytes > MaxTotal)
            {
                return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }
    catch
    {
        if (File.Exists(tempPath)) File.Delete(tempPath);
        throw;
    }
}
```

## 3. `PipeReader` Body Streaming -> Bounded `Channel`

Read directly from `HttpRequest.BodyReader` to avoid `ReadToEndAsync` LOH
allocations (`>= 85 KB`), always calling `reader.AdvanceTo(buffer.Start,
buffer.End)` each iteration. Push items into `Channel.CreateBounded` drained by
a `BackgroundService` using `IServiceScopeFactory.CreateAsyncScope`.

```csharp
while (true)
{
    var result = await reader.ReadAsync(ct);
    var buffer = result.Buffer;
    while (TryReadLine(ref buffer, out var lineBytes))
    {
        total += lineBytes.Length;
        if (total > 10 * 1024 * 1024)
        {
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        await writer.WriteAsync(new IngestLine(Encoding.UTF8.GetString(lineBytes)), ct);
    }
    reader.AdvanceTo(buffer.Start, buffer.End);
    if (result.IsCompleted) break;
}
```

## 4. `TypedResults.Stream`, Range Downloads & Path Safety

Stream generated exports directly to the response body or serve seekable blobs
with `enableRangeProcessing: true`. Serve user-uploaded files with
`Content-Disposition: attachment` and `X-Content-Type-Options: nosniff` (never
inline `text/html` or `image/svg+xml`). Sanitize download filenames with
`Path.GetFileName(name).Replace("\"", string.Empty)`.

```csharp
app.MapGet("/api/assets/{id:guid}", async (Guid id, IBlobStore blobs, CancellationToken ct) =>
{
    var file = await blobs.OpenSeekableAsync(id, ct);
    return file is null
        ? (IResult)TypedResults.NotFound()
        : TypedResults.Stream(file.Content, file.MimeType, file.SafeName, enableRangeProcessing: true);
}).RequireAuthorization("AssetsRead");
```

## 5. Antiforgery, Local Redirects, `QueryHelpers` & Cookies

- Place `app.UseAntiforgery()` strictly after `UseAuthentication` and
  `UseAuthorization`. Configure cookie with `__Host-Antiforgery`,
  `HttpOnly = true`, `SecurePolicy = CookieSecurePolicy.Always`,
  `SameSite = SameSiteMode.Strict`, and `HeaderName = "X-CSRF-TOKEN"`.
- Reserve `.DisableAntiforgery()` strictly for stateless Bearer/mTLS APIs that
  never accept auth cookies.
- On `.NET 10`, validate user-supplied `returnUrl` values with
  `RedirectHttpResult.IsLocalUrl(returnUrl)` before calling
  `TypedResults.LocalRedirect(...)` (blocks `//evil.com` and `/\evil.com`).
- Build outbound query strings via `QueryHelpers.AddQueryString` instead of
  string interpolation. Read typed headers with `Request.GetTypedHeaders()`.
- Mark auth/session cookies `__Host-`, `HttpOnly = true`, `Secure = true`, and
  `SameSite = SameSiteMode.Lax` (or `Strict`).

## 6. `MapStaticAssets`, `IFileProvider` & XXE-Safe XML

- Prefer `.NET 9/10` `app.MapStaticAssets()` for fingerprinted, build-time
  compressed static assets.
- For custom `IFileProvider` or `PhysicalFile` paths, normalize both root and
  target via `Path.GetFullPath` and confirm prefix containment ending with
  `Path.DirectorySeparatorChar`.
- Always harden `XmlReaderSettings` against XXE:

```csharp
var settings = new XmlReaderSettings
{
    DtdProcessing = DtdProcessing.Prohibit,
    XmlResolver = null,
    MaxCharactersInDocument = 1_000_000,
    MaxCharactersFromEntities = 1024,
    Async = true
};
```

## Checklist

- `[ ]` Zero `[DisableRequestSizeLimit]` on public endpoints; `MinRequestBodyDataRate` remains enabled.
- `[ ]` Uploads use `Path.GetRandomFileName()` outside `wwwroot` and clean up partial temp files.
- `[ ]` `PipeReader` loops call `AdvanceTo` every iteration and feed bounded `Channel` queues.
- `[ ]` User `returnUrl` values pass `RedirectHttpResult.IsLocalUrl`; cookies use `__Host-` + `Secure` + `HttpOnly`.
- `[ ]` Every `XmlReader` sets `DtdProcessing.Prohibit` and `XmlResolver = null`.
