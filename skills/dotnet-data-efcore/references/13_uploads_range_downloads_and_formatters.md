# 13. Streaming Uploads, Range Downloads, Vogen IDs & Text Formatters (.NET 8--10)

## Decision Table

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `MultipartReader` streaming | Uploads `> 1 MB`, multi-tenant high concurrency, untrusted files | Tiny form fields (`< 128 KB`) | `O(chunk)` RAM; manual boundary & byte count |
| `IFormFile` (strictly capped) | Small bounded uploads (`< 1--5 MB`) with `[RequestSizeLimit]` | Multi-GB media or untrusted public upload endpoints | Buffers to RAM/temp disk |
| `TypedResults.PhysicalFile` / `SendFileAsync` | Disk downloads needing resume, `ETag`, `If-Range` | On-the-fly dynamic compressed streams | OS zero-copy DMA; HTTP `206` built in |
| `Vogen` `[ValueObject<Guid>]` | Domain IDs crossing APIs, EF Core, and services | Trivial internal loop counters | Zero heap alloc; catches swapped IDs at compile time |
| Custom `TextOutputFormatter` (CSV/vCard) | Legacy MVC content negotiation (`Accept: text/csv`) | Minimal APIs (use `IResult`) or unescaped user text | Must neutralize CRLF & formula injection |

## Bounded `MultipartReader` Streaming Uploads

Disable automatic form buffering for large uploads. Stream through a `64 KB`
(up to `128 KB`) `ArrayPool<byte>.Shared` buffer (always returned in `finally`),
count bytes manually (never read `section.Body.Length` on a non-seekable
`MultipartReaderStream`), validate leading magic bytes, and store under
`Path.GetRandomFileName()` inside a canonicalized quarantine directory.

```csharp
using System.Buffers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

internal static class BoundedUploadHandler
{
    private const long MaxFileBytes = 50L * 1024 * 1024;
    private const int ChunkBytes = 64 * 1024;

    public static async Task<IResult> HandleAsync(
        HttpRequest request,
        string boundary,
        string quarantineRoot,
        CancellationToken ct)
    {
        var root = Path.GetFullPath(quarantineRoot) + Path.DirectorySeparatorChar;
        var reader = new MultipartReader(boundary, request.Body);
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkBytes);
        try
        {
            while (await reader.ReadNextSectionAsync(ct) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var cd)
                    || !cd.IsFileDisposition())
                {
                    continue;
                }

                var destPath = Path.GetFullPath(Path.Combine(root, Path.GetRandomFileName()));
                if (!destPath.StartsWith(root, StringComparison.Ordinal))
                    return TypedResults.BadRequest("Invalid storage target.");

                long total = 0;
                await using var file = new FileStream(
                    destPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, ChunkBytes, useAsync: true);

                int read;
                while ((read = await section.Body.ReadAsync(buffer.AsMemory(0, ChunkBytes), ct)) > 0)
                {
                    total += read;
                    if (total > MaxFileBytes)
                        return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }

            return TypedResults.Accepted();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
```

**Sibling-prefix trap**: appending `Path.DirectorySeparatorChar` to `root`
blocks `/srv/uploads_evil/a` from matching `StartsWith("/srv/uploads")`. Keep
uploaded files in quarantine until async malware scanning clears them, and
store the original sanitized filename strictly as database metadata (never on
disk).

## Zero-Copy Downloads with HTTP `206` Range Support

Serve stored files via `TypedResults.PhysicalFile` (or
`HttpResponse.SendFileAsync`) with `enableRangeProcessing: true` so Kestrel
leverages OS `sendfile` / `TransmitFile` without loading whole files onto the
LOH via `File.ReadAllBytesAsync`.

```csharp
return TypedResults.PhysicalFile(
    meta.CanonicalPath,
    meta.ContentType,
    meta.DownloadName,
    lastModified: meta.UpdatedAt,
    entityTag: new EntityTagHeaderValue($"\"{meta.ETag}\""),
    enableRangeProcessing: true);
```

Always canonicalize and verify `meta.CanonicalPath` stays inside the permitted
storage root before serving.

## Custom Text Formatters (CSV / vCard Escaping)

Interpolating raw user strings directly into CSV or vCard output allows CRLF
property injection (`\r\n`) and spreadsheet formula injection (`=`, `+`, `-`,
`@`, `\t`). Escape every field before writing:

```csharp
internal static class TextExportSanitizer
{
    public static string EscapeCsvCell(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "\"\"";

        var clean = raw.Replace("\r", " ", StringComparison.Ordinal)
                       .Replace("\n", " ", StringComparison.Ordinal);
        if (clean[0] is '=' or '+' or '-' or '@' or '\t')
            clean = "'" + clean;

        return $"\"{clean.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    public static string EscapeVcardValue(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        return raw.Replace("\\", "\\\\", StringComparison.Ordinal)
                  .Replace("\r", string.Empty, StringComparison.Ordinal)
                  .Replace("\n", "\\n", StringComparison.Ordinal)
                  .Replace(";", "\\;", StringComparison.Ordinal)
                  .Replace(",", "\\,", StringComparison.Ordinal);
    }
}
```

## Checklist

- [ ] Client `file.FileName` is never passed to `Path.Combine` (stored as escaped metadata only).
- [ ] Canonical root check appends `Path.DirectorySeparatorChar` and uses `StringComparison.Ordinal`.
- [ ] Large uploads use `MultipartReader`, `64--128 KB` pooled buffers, manual byte counter, magic-byte checks, quarantine, and `CancellationToken`.
- [ ] Zero reads of `section.Body.Length` on non-seekable streams; zero `16 MB` per-upload buffers.
- [ ] Downloads use `enableRangeProcessing: true` / `SendFileAsync`, never `File.ReadAllBytesAsync`.
- [ ] CSV/vCard formatters escape `\r`, `\n`, `;`, `\`, and leading formula characters (`=+-@\t`).
