using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.Processing;

namespace Example.ImagePipeline;

internal sealed record ImageLimits(
    int MaxInputWidth = 8192,
    int MaxInputHeight = 8192,
    long MaxInputPixels = 25_000_000,
    int MaxPoolMegabytes = 64);

internal sealed class BoundedThumbnailService(ImageLimits limits)
{
    private readonly Configuration _config = new()
    {
        MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            MaximumPoolSizeMegabytes = limits.MaxPoolMegabytes
        })
    };

    internal async Task<byte[]> CreateWebpThumbnailAsync(
        Stream input,
        int maxDimension,
        CancellationToken ct)
    {
        if (!input.CanSeek)
        {
            throw new InvalidOperationException("Input stream must be seekable for header inspection.");
        }

        ImageInfo info = await Image.IdentifyAsync(input, ct).ConfigureAwait(false);
        input.Position = 0;

        long totalPixels = (long)info.Width * info.Height;
        if (info.Width <= 0 || info.Height <= 0 ||
            info.Width > limits.MaxInputWidth ||
            info.Height > limits.MaxInputHeight ||
            totalPixels > limits.MaxInputPixels)
        {
            throw new InvalidOperationException("Image dimensions exceed safety bounds.");
        }

        var decoderOptions = new SixLabors.ImageSharp.Formats.DecoderOptions
        {
            Configuration = _config
        };

        using Image image = await Image.LoadAsync(decoderOptions, input, ct).ConfigureAwait(false);
        image.Metadata.ExifProfile = null;
        image.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(maxDimension, maxDimension),
            Mode = ResizeMode.Max
        }));

        using var output = new MemoryStream();
        await image.SaveAsync(output, new WebpEncoder { Quality = 80 }, ct).ConfigureAwait(false);
        return output.ToArray();
    }
}
