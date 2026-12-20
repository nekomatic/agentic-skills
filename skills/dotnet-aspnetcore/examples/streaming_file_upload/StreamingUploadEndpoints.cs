using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace StreamingUploads;

internal static class StreamingUploadEndpoints
{
    private const long MaxMultipartBytes = 100L * 1024 * 1024;
    private const long MaxIngestBytes = 10L * 1024 * 1024;
    private const int BufferSize = 81920;

    internal static RouteGroupBuilder MapUploadEndpoints(
        this IEndpointRouteBuilder app,
        string storageRoot)
    {
        var group = app.MapGroup("/api/uploads")
            .WithTags("Uploads")
            .RequireAuthorization("UploadsWrite");

        group.MapPost("/multipart", async (
            HttpRequest request,
            IAntiforgery antiforgery,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            await antiforgery.ValidateRequestAsync(httpContext);
            return await HandleMultipartAsync(request, httpContext, storageRoot, ct);
        });

        group.MapPost("/lines", HandlePipeLinesAsync);
        return group;
    }

    private static async Task<IResult> HandleMultipartAsync(
        HttpRequest request,
        HttpContext httpContext,
        string storageRoot,
        CancellationToken ct)
    {
        var sizeFeature = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false })
        {
            sizeFeature.MaxRequestBodySize = MaxMultipartBytes;
        }

        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !mediaType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        var boundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
        if (string.IsNullOrWhiteSpace(boundary) || boundary.Length > 70)
        {
            return TypedResults.BadRequest("Invalid multipart boundary.");
        }

        Directory.CreateDirectory(storageRoot);
        var reader = new MultipartReader(boundary, request.Body);
        var totalBytes = 0L;
        var savedFiles = new List<string>();
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);

        try
        {
            while (await reader.ReadNextSectionAsync(ct) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var cd)
                    || string.IsNullOrEmpty(cd.FileName.Value))
                {
                    continue;
                }

                var storedName = Path.GetRandomFileName();
                var targetPath = Path.Combine(storageRoot, storedName);
                try
                {
                    await using var target = File.Create(targetPath);
                    int read;
                    while ((read = await section.Body.ReadAsync(buffer.AsMemory(0, BufferSize), ct)) > 0)
                    {
                        totalBytes += read;
                        if (totalBytes > MaxMultipartBytes)
                        {
                            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
                        }
                        await target.WriteAsync(buffer.AsMemory(0, read), ct);
                    }
                    savedFiles.Add(storedName);
                }
                catch
                {
                    if (File.Exists(targetPath))
                    {
                        File.Delete(targetPath);
                    }
                    throw;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return TypedResults.Ok(new { files = savedFiles, bytes = totalBytes });
    }

    private static async Task<IResult> HandlePipeLinesAsync(
        HttpRequest request,
        ChannelWriter<IngestLine> writer,
        TimeProvider clock,
        CancellationToken ct)
    {
        var reader = request.BodyReader;
        var totalBytes = 0L;

        while (true)
        {
            ReadResult result = await reader.ReadAsync(ct);
            ReadOnlySequence<byte> buffer = result.Buffer;

            while (TryReadLine(ref buffer, out var line))
            {
                totalBytes += line.Length;
                if (totalBytes > MaxIngestBytes)
                {
                    return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
                }

                var text = Encoding.UTF8.GetString(line);
                await writer.WriteAsync(new IngestLine(text, clock.GetUtcNow()), ct);
            }

            reader.AdvanceTo(buffer.Start, buffer.End);
            if (result.IsCompleted)
            {
                break;
            }
        }

        return TypedResults.Accepted();
    }

    private static bool TryReadLine(
        ref ReadOnlySequence<byte> buffer,
        out ReadOnlySequence<byte> line)
    {
        var position = buffer.PositionOf((byte)'\n');
        if (position is null)
        {
            line = default;
            return false;
        }

        line = buffer.Slice(0, position.Value);
        buffer = buffer.Slice(buffer.GetPosition(1, position.Value));
        return true;
    }
}
