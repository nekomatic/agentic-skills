using System.Buffers;
using System.Buffers.Binary;

namespace Example.BinaryFraming;

// Zero-copy length-prefixed framing over ReadOnlySequence<byte> using SequenceReader<byte>
// and BinaryPrimitives with explicit endianness and checked long arithmetic.
internal static class FramedPacketCodec
{
    public const ushort ExpectedMagic = 0x504B; // "PK"
    public const int HeaderSize = 10;           // 2 magic + 2 version + 2 kind + 4 BE length
    public const int DefaultMaxFrameSize = 64 * 1024;

    public static bool TryReadFrame(
        ref ReadOnlySequence<byte> buffer,
        out PacketHeader header,
        out ReadOnlySequence<byte> payload,
        int maxFrameSize = DefaultMaxFrameSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxFrameSize);

        header = default;
        payload = default;
        if (buffer.Length < HeaderSize)
            return false;

        var reader = new SequenceReader<byte>(buffer);
        if (!reader.TryReadBigEndian(out short rawMagic) ||
            !reader.TryReadBigEndian(out short rawVersion) ||
            !reader.TryReadBigEndian(out short rawKind) ||
            !reader.TryReadBigEndian(out int bodyLength))
        {
            return false;
        }

        ushort magic = unchecked((ushort)rawMagic);
        if (magic != ExpectedMagic)
            throw new InvalidDataException($"Unexpected packet magic: 0x{magic:X4}.");

        if (bodyLength < 0 || bodyLength > maxFrameSize)
            throw new InvalidDataException($"Frame body length {bodyLength} outside 0..{maxFrameSize}.");

        long totalLength = checked(HeaderSize + (long)bodyLength);
        if (buffer.Length < totalLength)
            return false;

        header = new PacketHeader(magic, unchecked((ushort)rawVersion), unchecked((ushort)rawKind), bodyLength);
        payload = buffer.Slice(HeaderSize, bodyLength);
        buffer = buffer.Slice(totalLength);
        return true;
    }

    public static void WriteHeader(Span<byte> destination, ushort version, ushort kind, int bodyLength)
    {
        if (destination.Length < HeaderSize)
            throw new ArgumentException($"Destination must hold at least {HeaderSize} bytes.", nameof(destination));
        if (bodyLength < 0 || bodyLength > DefaultMaxFrameSize)
            throw new ArgumentOutOfRangeException(nameof(bodyLength));

        BinaryPrimitives.WriteUInt16BigEndian(destination[0..2], ExpectedMagic);
        BinaryPrimitives.WriteUInt16BigEndian(destination[2..4], version);
        BinaryPrimitives.WriteUInt16BigEndian(destination[4..6], kind);
        BinaryPrimitives.WriteInt32BigEndian(destination[6..10], bodyLength);
    }
}
