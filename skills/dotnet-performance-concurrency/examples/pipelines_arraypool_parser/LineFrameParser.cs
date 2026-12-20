// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Buffers;
using System.Diagnostics;
using System.IO.Pipelines;
using System.Text;

namespace Example.Perf.PipelinesParser;

internal sealed class LineFrameParser
{
    private const int MaxFrameBytes = 16 * 1024;
    private const int MaxCommandBytes = 128;
    private static readonly SearchValues<byte> LineDelimiters = SearchValues.Create("\r\n"u8);

    private long _nextSequence;

    internal async Task ReadFramesAsync(
        PipeReader reader,
        Func<FrameRecord, CancellationToken, ValueTask> onFrame,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(onFrame);

        Exception? failure = null;
        try
        {
            while (true)
            {
                ReadResult result = await reader.ReadAsync(ct).ConfigureAwait(false);
                if (result.IsCanceled)
                {
                    break;
                }

                ReadOnlySequence<byte> buffer = result.Buffer;
                if (buffer.Length > MaxFrameBytes)
                {
                    throw new InvalidDataException($"Frame buffer exceeded {MaxFrameBytes} bytes.");
                }

                while (TryExtractLine(ref buffer, out ReadOnlySequence<byte> line))
                {
                    if (!line.IsEmpty)
                    {
                        FrameRecord record = ParseLine(line);
                        await onFrame(record, ct).ConfigureAwait(false);
                    }
                }

                // Always keep unconsumed partial bytes and mark buffer.End as examined
                // so ReadAsync sleeps until new bytes arrive (avoids spin loops).
                reader.AdvanceTo(buffer.Start, buffer.End);
                if (result.IsCompleted)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            failure = ex;
            throw;
        }
        finally
        {
            await reader.CompleteAsync(failure).ConfigureAwait(false);
        }
    }

    private FrameRecord ParseLine(ReadOnlySequence<byte> line)
    {
        int total = checked((int)line.Length);
        int cmdLen = Math.Min(total, MaxCommandBytes);
        byte[] buf = ArrayPool<byte>.Shared.Rent(cmdLen);
        try
        {
            var (cmd, bodyLen) = DecodeHeader(line, buf.AsSpan(0, cmdLen), total);
            return new FrameRecord { Sequence = Interlocked.Increment(ref _nextSequence), Command = cmd, PayloadBytes = bodyLen };
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf, clearArray: true);
        }
    }

    private static (string Command, int PayloadBytes) DecodeHeader(
        ReadOnlySequence<byte> line,
        Span<byte> head,
        int total)
    {
        line.Slice(0, head.Length).CopyTo(head);
        int sep = head.IndexOf((byte)':');
        int nameEnd = sep >= 0 ? sep : head.Length;
        string cmd = Encoding.UTF8.GetString(head[..nameEnd]);
        int bodyLen = sep >= 0 ? checked(total - sep - 1) : 0;
        Debug.Assert(bodyLen >= 0 && bodyLen <= total);
        return (cmd, bodyLen);
    }

    private static bool TryExtractLine(
        ref ReadOnlySequence<byte> buffer,
        out ReadOnlySequence<byte> line)
    {
        var seqReader = new SequenceReader<byte>(buffer);
        if (seqReader.TryReadToAny(out ReadOnlySequence<byte> found, LineDelimiters, advancePastDelimiter: true))
        {
            line = found;
            buffer = buffer.Slice(seqReader.Position);
            return true;
        }

        line = default;
        return false;
    }
}
