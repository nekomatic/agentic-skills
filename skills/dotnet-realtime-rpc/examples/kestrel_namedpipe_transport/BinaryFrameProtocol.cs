// Original .NET 8--10 MIT illustration.
// Zero-copy bounded length-prefixed framing with overflow checks and PrefixingBufferWriter.

using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using Bedrock.Framework.Protocols;
using Nerdbank.Streams;

namespace Example.Realtime.Ipc;

internal readonly record struct FrameMessage(ReadOnlySequence<byte> Payload);

internal sealed class BoundedLengthPrefixedProtocol(int maxFrameBytes = 64 * 1024)
    : IMessageReader<FrameMessage>, IMessageWriter<FrameMessage>
{
    public const int HeaderSize = 4;

    public bool TryParseMessage(
        in ReadOnlySequence<byte> input,
        ref SequencePosition consumed,
        ref SequencePosition examined,
        out FrameMessage message)
    {
        var reader = new SequenceReader<byte>(input);
        if (!reader.TryReadBigEndian(out int length))
        {
            message = default;
            return false;
        }

        if (length < 0 || length > maxFrameBytes)
        {
            throw new InvalidDataException($"Frame length {length} outside 0..{maxFrameBytes}.");
        }

        _ = checked(HeaderSize + length);

        if (reader.Remaining < length)
        {
            examined = input.End;
            message = default;
            return false;
        }

        var payload = input.Slice(reader.Position, length);
        message = new FrameMessage(payload);
        consumed = payload.End;
        examined = consumed;
        return true;
    }

    public void WriteMessage(FrameMessage message, IBufferWriter<byte> output)
    {
        if (message.Payload.Length > maxFrameBytes)
        {
            throw new InvalidOperationException("Outbound frame exceeds configured cap.");
        }

        var prefixing = new PrefixingBufferWriter<byte>(output, expectedPrefixSize: HeaderSize);
        foreach (var segment in message.Payload)
        {
            prefixing.Write(segment.Span);
        }

        Span<byte> header = stackalloc byte[HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header, checked((int)prefixing.Length));
        prefixing.Commit(header);
    }
}
