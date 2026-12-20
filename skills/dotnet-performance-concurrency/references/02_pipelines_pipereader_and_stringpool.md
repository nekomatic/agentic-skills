# 02. `System.IO.Pipelines`, `PipeReader`, `Nerdbank.Streams` & `StringPool`

## Contents

1. [When to Use `PipeReader` vs. `Stream`](#1-when-to-use-pipereader-vs-stream)
2. [`AdvanceTo(consumed, examined)` Rules](#2-advancetoconsumed-examined-rules)
3. [Bounded `PipeReader` Framing Loop & Backpressure](#3-bounded-pipereader-framing-loop--backpressure)
4. [`Nerdbank.Streams`: `Sequence<T>`, `UsePipe` & `MultiplexingStream`](#4-nerdbankstreams-sequencet-usepipe--multiplexingstream)
5. [Bounded `StringPool`, `SearchValues<T>` & `[LoggerMessage]`](#5-bounded-stringpool-searchvaluest--loggermessage)
6. [Verification Checklist](#6-verification-checklist)

---

## 1. When to Use `PipeReader` vs. `Stream`

| Option | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `Stream.CopyToAsync` / `DeserializeAsync` | Standard JSON/file/HTTP streaming meeting SLA | Custom incremental binary or delimiter framing | Simplest code; slightly higher buffering |
| `PipeReader` / `PipeWriter` | Custom line/length-prefixed network protocol parsers | Simple request/response DTO endpoints | Zero-copy multi-segment parsing; strict `AdvanceTo` rules |
| `Nerdbank.Streams` `Sequence<T>` | Building pooled multi-segment `ReadOnlySequence<T>` payloads | Single small contiguous arrays | Eliminates doubling copies; dispose only after reads end |

## 2. `AdvanceTo(consumed, examined)` Rules

`PipeReader` tracks two cursors across segmented `ReadOnlySequence<byte>`
buffers:

- **`consumed`**: everything strictly before this position can be recycled back
  to the pipe's memory pool.
- **`examined`**: everything up to this position was already inspected; `ReadAsync`
  will not return again until **new** bytes arrive past `examined`.

| Call | Effect | Risk |
| --- | --- | --- |
| `AdvanceTo(buffer.Start, buffer.End)` | Keeps unconsumed partial frame; wakes only on **new** bytes | Safe default when frame is incomplete |
| `AdvanceTo(frameEnd, frameEnd)` | Recycles completed frame; inspects remainder immediately | Safe after extracting a complete frame |
| `AdvanceTo(buffer.End, buffer.End)` | Discards **all** buffered bytes, including partial trailing frame | Silent data loss! |
| `AdvanceTo(buffer.Start, buffer.Start)` | Immediately re-delivers the exact same unread bytes | **100% CPU infinite spin loop!** |

## 3. Bounded `PipeReader` Framing Loop & Backpressure

Configure `PipeOptions` explicitly when creating in-process `new Pipe(options)`:

- `pauseWriterThreshold` (for example, `64 * 1024`): `FlushAsync` pauses the
  producer once unconsumed bytes reach this ceiling.
- `resumeWriterThreshold` (for example, `32 * 1024`): producer resumes once the
  consumer drains below this mark (hysteresis avoids wake thrashing).
- Set `minimumSegmentSize` (for example, `4096`) to balance pooling overhead
  versus memory waste.

Every `PipeReader` loop **must** enforce four guards:
1. Pass `CancellationToken` and exit cleanly on `result.IsCanceled`.
2. Enforce `buffer.Length > maxFrameBytes` before parsing (prevents unbounded
   buffering DoS from missing delimiters).
3. Advance with `reader.AdvanceTo(buffer.Start, buffer.End)` after draining all
   complete frames from the current snapshot.
4. Always call `await reader.CompleteAsync(error)` inside `finally` so the
   writer unblocks cleanly on completion or fault.

```csharp
using System.Buffers;
using System.IO.Pipelines;

internal static class BoundedPipeFrameReader
{
    private static readonly SearchValues<byte> Newline = SearchValues.Create("\n"u8);

    internal static async Task ReadLinesAsync(
        PipeReader reader,
        int maxFrameBytes,
        Func<ReadOnlySequence<byte>, CancellationToken, ValueTask> onFrame,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxFrameBytes);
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
                if (buffer.Length > maxFrameBytes)
                {
                    throw new InvalidDataException($"Frame buffer exceeded {maxFrameBytes} bytes.");
                }

                while (TryReadLine(ref buffer, out ReadOnlySequence<byte> line))
                {
                    await onFrame(line, ct).ConfigureAwait(false);
                }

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

    private static bool TryReadLine(
        ref ReadOnlySequence<byte> buffer,
        out ReadOnlySequence<byte> line)
    {
        var seqReader = new SequenceReader<byte>(buffer);
        if (seqReader.TryReadToAny(out ReadOnlySequence<byte> found, Newline, advancePastDelimiter: true))
        {
            line = found;
            buffer = buffer.Slice(seqReader.Position);
            return true;
        }

        line = default;
        return false;
    }
}
```

> **Note**: When slicing multi-segment `ReadOnlySequence<byte>`, check
> `line.IsSingleSegment` for the fast `line.FirstSpan` path and handle
> multi-segment lines via `SequenceReader<byte>` or a bounded pooled copy.

## 4. `Nerdbank.Streams`: `Sequence<T>`, `UsePipe` & `MultiplexingStream`

- **`Sequence<byte>`**: pooled multi-segment `IBufferWriter<byte>` producing a
  `ReadOnlySequence<byte>` with zero array-doubling copies. Always consume
  `seq.AsReadOnlySequence` strictly **inside** the `using var seq` scope (or copy
  owned bytes before exiting).
- **`SequenceTextReader` / `BufferTextWriter`**: decode/encode UTF-8 text
  directly over `ReadOnlySequence<byte>` and `IBufferWriter<byte>` without
  intermediate `MemoryStream` allocations.
- **`webSocket.UsePipe()`**: adapts a `WebSocket` into an `IDuplexPipe` for
  protocol framing engines.
- **`MultiplexingStream` caveat**: Provides **zero** built-in authentication,
  encryption, or per-channel memory quotas. Prefer HTTP/2 + gRPC when possible;
  if adopting `MultiplexingStream`, layer TLS, authentication, and strict
  per-channel byte caps underneath.

```csharp
using System.Buffers;
using Nerdbank.Streams;

internal static class PooledSequenceBuilder
{
    internal static async Task BuildAndConsumeAsync(
        Action<IBufferWriter<byte>> writeBody,
        Func<ReadOnlySequence<byte>, CancellationToken, ValueTask> consumeAsync,
        CancellationToken ct)
    {
        using var sequence = new Sequence<byte> { MinimumSpanLength = 4096 };
        writeBody(sequence);
        await consumeAsync(sequence.AsReadOnlySequence, ct).ConfigureAwait(false);
    }
}
```

## 5. Bounded `StringPool`, `SearchValues<T>` & `[LoggerMessage]`

### String Deduplication Matrix

| Mechanism | GC-Evictable | Safe for Untrusted Input | Allocates Lookup Key |
| --- | --- | --- | --- |
| `string.Intern(s)` | **No (permanent!)** | **No (OOM DoS)** | Yes |
| `StringPool` (bounded) | Yes (fixed bucket cache) | Yes (fixed capacity) | No (`ReadOnlySpan<char>`) |
| `FrozenDictionary` / `switch` | Static known keys | Yes (strict allowlist) | No |

### Combined Pattern

```csharp
using System.Buffers;
using CommunityToolkit.HighPerformance.Buffers;
using Microsoft.Extensions.Logging;

internal sealed partial class ProtocolHeaderCache
{
    private const int MaxKeyLength = 64;
    private static readonly SearchValues<char> UnsafeHeaderChars = SearchValues.Create("\r\n\0");
    private static readonly SearchValues<string> RedactedKeys =
        SearchValues.Create(["authorization", "cookie", "x-api-key"], StringComparison.OrdinalIgnoreCase);

    private readonly StringPool _pool = new(minimumSize: 256);

    internal string InternBoundedKey(ReadOnlySpan<char> rawKey)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rawKey.Length, MaxKeyLength);
        if (rawKey.ContainsAny(UnsafeHeaderChars))
        {
            throw new InvalidDataException("Control characters are forbidden in header names.");
        }
        return _pool.GetOrAdd(rawKey);
    }

    internal static bool IsRedacted(ReadOnlySpan<char> key) => key.ContainsAny(RedactedKeys);

    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Warning,
        Message = "Rejected header of length {Length}")]
    internal static partial void LogRejectedHeader(ILogger logger, int length);
}
```

Cache `SearchValues<T>` instances as `static readonly` fields so vectorized
search tables are computed once. `[LoggerMessage]` eliminates boxing and skips
formatting when the target log level is disabled.

## 6. Verification Checklist

- [ ] Every `PipeReader` loop checks `result.IsCanceled`, `buffer.Length > maxFrameBytes`, and `result.IsCompleted`.
- [ ] Incomplete frames call `reader.AdvanceTo(buffer.Start, buffer.End)` (never `(Start, Start)` or `(End, End)`).
- [ ] `await reader.CompleteAsync(failure)` executes inside `finally`.
- [ ] `PipeOptions` defines explicit `pauseWriterThreshold` and `resumeWriterThreshold` for in-process pipes.
- [ ] `Sequence<T>` segments are consumed strictly before `Dispose`.
- [ ] Dynamic key deduplication uses bounded `StringPool` with max-length guard -- never `string.Intern`.
- [ ] Hot logs use `[LoggerMessage]`; delimiter scans use `static readonly SearchValues<T>`.
