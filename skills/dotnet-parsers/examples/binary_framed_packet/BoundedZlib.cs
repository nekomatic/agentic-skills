using System.Buffers;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Example.BinaryFraming;

// Zip-bomb-safe replacement for unbounded DeflateStream/KaitaiStream.ProcessZlib CopyTo loops.
internal static class BoundedZlib
{
    public static int DecompressInto(
        ReadOnlyMemory<byte> compressed,
        IBufferWriter<byte> destination,
        int maxCompressedBytes,
        int maxOutputBytes,
        int maxExpansionRatio = 100)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (compressed.Length == 0 || compressed.Length > maxCompressedBytes)
            throw new InvalidDataException($"Compressed length {compressed.Length} outside 1..{maxCompressedBytes}.");

        long ratioCap = checked((long)compressed.Length * Math.Max(1, maxExpansionRatio));
        long effectiveCap = Math.Min(maxOutputBytes, ratioCap);

        byte[]? rentedInput = null;
        MemoryStream inputStream;
        if (MemoryMarshal.TryGetArray(compressed, out var segment) && segment.Array is { } backing)
        {
            inputStream = new MemoryStream(backing, segment.Offset, segment.Count, writable: false);
        }
        else
        {
            rentedInput = ArrayPool<byte>.Shared.Rent(compressed.Length);
            compressed.Span.CopyTo(rentedInput);
            inputStream = new MemoryStream(rentedInput, 0, compressed.Length, writable: false);
        }

        byte[] rentedChunk = ArrayPool<byte>.Shared.Rent(8192);
        try
        {
            using var _ = inputStream;
            using var zlib = new ZLibStream(inputStream, CompressionMode.Decompress);

            long total = 0;
            int read;
            while ((read = zlib.Read(rentedChunk, 0, rentedChunk.Length)) > 0)
            {
                total = checked(total + read);
                if (total > effectiveCap)
                    throw new InvalidDataException($"Decompressed output exceeded {effectiveCap} bytes.");

                Span<byte> target = destination.GetSpan(read);
                rentedChunk.AsSpan(0, read).CopyTo(target);
                destination.Advance(read);
            }

            return checked((int)total);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rentedChunk);
            if (rentedInput is not null)
                ArrayPool<byte>.Shared.Return(rentedInput);
        }
    }
}
