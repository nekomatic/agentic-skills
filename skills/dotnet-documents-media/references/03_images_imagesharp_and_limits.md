# Image Processing & Pixel Limits with `SixLabors.ImageSharp` (.NET 8--10)

## Contents

- [License Notice](#license-notice)
- [1. Pre-Flight Dimension & Memory Limits](#1-pre-flight-dimension--memory-limits)
- [2. Single-Pass Resizing, Cropping & Effects](#2-single-pass-resizing-cropping--effects)
- [3. Format Selection & Encoding](#3-format-selection--encoding)
- [4. Security & Performance Checklist](#4-security--performance-checklist)

## License Notice

`SixLabors.ImageSharp` uses a **Split License**: Apache-2.0 for open-source
projects and entities below the commercial revenue threshold, and a paid
commercial license above threshold. Verify compliance before adopting.

## 1. Pre-Flight Dimension & Memory Limits

Untrusted image files can be tiny on disk yet declare huge headers (for example
`65000 x 65000` pixels), triggering gigabyte allocations. **Always** call
`Image.IdentifyAsync` first, enforce explicit width/height/total-pixel limits,
and configure `MemoryAllocatorOptions.MaximumPoolSizeMegabytes`.

```csharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Memory;

internal static class ImageSafetyConfig
{
    internal const int MaxWidth = 8192;
    internal const int MaxHeight = 8192;
    internal const long MaxPixels = 25_000_000;

    internal static Configuration CreateBoundedConfig(int maxPoolMegabytes = 64) =>
        new()
        {
            MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
            {
                MaximumPoolSizeMegabytes = maxPoolMegabytes
            })
        };

    internal static async Task<ImageInfo> IdentifyAndValidateAsync(
        Stream stream,
        Configuration config,
        CancellationToken ct)
    {
        if (!stream.CanSeek)
        {
            throw new InvalidOperationException("Seekable stream required for pre-flight identification.");
        }

        ImageInfo info = await Image.IdentifyAsync(stream, ct).ConfigureAwait(false);
        stream.Position = 0;

        long totalPixels = (long)info.Width * info.Height;
        if (info.Width <= 0 || info.Height <= 0 ||
            info.Width > MaxWidth || info.Height > MaxHeight ||
            totalPixels > MaxPixels)
        {
            throw new InvalidOperationException("Image dimensions exceed configured pixel limits.");
        }

        _ = config;
        return info;
    }
}
```

## 2. Single-Pass Resizing, Cropping & Effects

- Chain all transforms inside **one** `image.Mutate(ctx => ...)` call to avoid
  intermediate buffer allocations.
- **Resize before applying effects** (`GaussianBlur`, `GaussianSharpen`,
  `Contrast`) so filters operate on fewer pixels.
- Use `ResizeMode.Max` for aspect-preserving thumbnails and `ResizeMode.Crop`
  with `AnchorPositionMode.Center` for fixed avatars.
- Strip untrusted EXIF/metadata on user-uploaded images unless explicitly needed
  (prevents GPS/PII leakage).

## 3. Format Selection & Encoding

| Format | Lossy / Lossless | Transparency | Best For |
| --- | --- | --- | --- |
| `WebP` | Both | Yes | Default web delivery (smaller payloads) |
| `JPEG` | Lossy | No | Photographic archives |
| `PNG` | Lossless | Yes | Screenshots, sharp UI graphics, logos |

## 4. Security & Performance Checklist

- `[+]` Always wrap `Image` instances in `using` to return pooled pixel buffers.
- `[+]` Call `Image.IdentifyAsync` and check `Width`, `Height`, and `Width * Height` before `LoadAsync`.
- `[+]` Configure bounded `MemoryAllocatorOptions.MaximumPoolSizeMegabytes`.
- `[+]` Pass `CancellationToken` through `IdentifyAsync`, `LoadAsync`, and `SaveAsync`.
- `[-]` Never decode untrusted images directly with unbounded `Image.Load(bytes)`.
