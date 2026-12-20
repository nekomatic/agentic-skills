// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Example.Perf.PipelinesParser;

internal sealed class PooledFrameWriter
{
    private const int MaxEncodedBytes = 16 * 1024;
    private static readonly SearchValues<char> ForbiddenChars = SearchValues.Create("\r\n\0");

    internal async Task WriteCommandAsync(
        Stream destination,
        ReadOnlyMemory<char> command,
        ReadOnlyMemory<char> payload,
        bool containsSensitiveData,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ValidateToken(command.Span);

        int commandBytes = Encoding.UTF8.GetByteCount(command.Span);
        int payloadBytes = Encoding.UTF8.GetByteCount(payload.Span);
        int totalBytes = checked(commandBytes + 1 + payloadBytes + 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(totalBytes, MaxEncodedBytes);

        byte[] buf = ArrayPool<byte>.Shared.Rent(totalBytes);
        try
        {
            int n = EncodeFrame(command.Span, payload.Span, buf.AsSpan(0, totalBytes));
            Debug.Assert(n == totalBytes);
            await destination.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
        }
        finally
        {
            if (containsSensitiveData)
            {
                CryptographicOperations.ZeroMemory(buf.AsSpan(0, totalBytes));
            }
            ArrayPool<byte>.Shared.Return(buf, clearArray: containsSensitiveData);
        }
    }

    private static int EncodeFrame(ReadOnlySpan<char> cmd, ReadOnlySpan<char> body, Span<byte> dest)
    {
        int offset = Encoding.UTF8.GetBytes(cmd, dest);
        dest[offset++] = (byte)':';
        offset = checked(offset + Encoding.UTF8.GetBytes(body, dest[offset..]));
        dest[offset++] = (byte)'\n';
        return offset;
    }

    private static void ValidateToken(ReadOnlySpan<char> command)
    {
        if (command.IsEmpty)
        {
            throw new ArgumentException("Command must not be empty.", nameof(command));
        }

        if (command.ContainsAny(ForbiddenChars))
        {
            throw new InvalidDataException("Command contains forbidden control characters.");
        }
    }
}
