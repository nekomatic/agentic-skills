# 01. Zero-Copy Memory Pooling, `Span<T>`, `MemoryOwner<T>` & `RecyclableMemoryStream`

## Contents

1. [Selection Matrix](#1-selection-matrix)
2. [`ArrayPool<T>.Shared` & Secret-Clearing Returns](#2-arraypooltshared--secret-clearing-returns)
3. [`ArrayPoolBufferWriter<T>` & `MemoryBufferWriter<T>`](#3-arraypoolbufferwritert--memorybufferwritert)
4. [`MemoryOwner<T>` vs. `SpanOwner<T>` & `AllocationMode`](#4-memoryownert-vs-spanownert--allocationmode)
5. [`RecyclableMemoryStreamManager` Options & Diagnostics](#5-recyclablememorystreammanager-options--diagnostics)
6. [Zero-Copy gRPC `Marshaller<T>`](#6-zero-copy-grpc-marshallert)
7. [`MemoryMarshal.Cast` & Init-Only DOD Fixed Rings](#7-memorymarshalcast--init-only-dod-fixed-rings)
8. [Verification Checklist](#8-verification-checklist)

---

## 1. Selection Matrix

| Type | Backing Storage | Async-Safe | Exact Logical Length | Best Use |
| --- | --- | --- | --- | --- |
| `Span<T>` / `ReadOnlySpan<T>` | Stack, array, or native slice | No (stack-only) | Yes | Synchronous parsing, slicing, math |
| `Memory<T>` / `ReadOnlyMemory<T>` | Managed array or `IMemoryOwner<T>` | Yes | Yes | Passing slices across `await` |
| `ArrayPool<byte>.Shared` | Pooled `byte[]` (power-of-2 buckets) | Yes | **No** (often larger than requested) | Fixed-cap scratch I/O buffers |
| `ArrayPoolBufferWriter<T>` | Pooled `T[]` (`IBufferWriter<T>`) | Yes | Yes (`WrittenMemory` / `WrittenSpan`) | Variable-size binary/UTF-8 encoding |
| `MemoryBufferWriter<T>` | Caller `Memory<T>` (`IBufferWriter<T>`) | Yes | Yes (`WrittenMemory`) | Writing into a fixed pre-allocated slice |
| `SpanOwner<T>` | Pooled `T[]` (`readonly ref struct`) | No (sync only) | Yes | Zero-wrapper sync scratch buffers |
| `MemoryOwner<T>` | Pooled `T[]` (`IMemoryOwner<T>`) | Yes | Yes | Returning or awaiting pooled slices |
| `RecyclableMemoryStreamManager` | Pooled 64 KB block chains (`Stream`) | Yes | Yes (`Length`) | Legacy/SDK APIs requiring a `Stream` |

## 2. `ArrayPool<T>.Shared` & Secret-Clearing Returns

Rented arrays from `ArrayPool<T>.Shared.Rent(minSize)` may be **larger** than
`minSize` (bucket rounding) and contain arbitrary stale bytes from previous
callers. Always:

1. Slice strictly to `[0, written)` or `[0, minSize)`.
2. Return inside a `finally` block.
3. Pass `clearArray: true` (and call `CryptographicOperations.ZeroMemory` for
   cryptographic keys) whenever the buffer held secrets, tokens, or PII.
4. Encode text with `Encoding.UTF8.GetBytes` after checking `GetByteCount` --
   never cast `(byte)ch`.

```csharp
using System.Buffers;
using System.Security.Cryptography;
using System.Text;

internal static class SensitiveFrameEncoder
{
    private const int MaxPayloadBytes = 4096;

    internal static async Task SendUtf8FrameAsync(
        Stream destination,
        ReadOnlySpan<char> secretText,
        CancellationToken ct)
    {
        int byteCount = Encoding.UTF8.GetByteCount(secretText);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(byteCount, MaxPayloadBytes);

        byte[] rented = ArrayPool<byte>.Shared.Rent(byteCount);
        try
        {
            int written = Encoding.UTF8.GetBytes(secretText, rented.AsSpan(0, byteCount));
            await destination.WriteAsync(rented.AsMemory(0, written), ct).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(rented.AsSpan(0, byteCount));
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
        }
    }
}
```

> **Large Object Heap threshold**: Standard managed arrays >= `85,000` bytes
> enter the LOH, increasing Gen2 fragmentation and pause times. Pooling keeps
> steady-state buffers recycled without repeated LOH allocation.

## 3. `ArrayPoolBufferWriter<T>` & `MemoryBufferWriter<T>`

From `CommunityToolkit.HighPerformance.Buffers` (MIT):

- `ArrayPoolBufferWriter<T>` implements `IBufferWriter<T>` and `IDisposable`,
  growing via `ArrayPool<T>.Shared` without manual `Rent`/`Return` bookkeeping.
- `MemoryBufferWriter<T>` wraps caller-owned `Memory<T>` with zero pool
  contention and throws immediately when output exceeds capacity.

```csharp
using System.Buffers.Binary;
using CommunityToolkit.HighPerformance.Buffers;

internal static class LengthPrefixedWriter
{
    internal static async Task WritePacketAsync(
        Stream destination,
        ReadOnlyMemory<byte> payload,
        CancellationToken ct)
    {
        using var writer = new ArrayPoolBufferWriter<byte>(initialCapacity: 4096);
        Span<byte> header = writer.GetSpan(sizeof(int));
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);
        writer.Advance(sizeof(int));

        writer.Write(payload.Span);
        await destination.WriteAsync(writer.WrittenMemory, ct).ConfigureAwait(false);
    }

    internal static int WriteFixedHeader(Memory<byte> target, ReadOnlySpan<byte> tag, int sequence)
    {
        var writer = new MemoryBufferWriter<byte>(target);
        writer.Write(tag);
        Span<byte> seqSpan = writer.GetSpan(sizeof(int));
        BinaryPrimitives.WriteInt32BigEndian(seqSpan, sequence);
        writer.Advance(sizeof(int));
        return writer.WrittenCount;
    }
}
```

**Lifetime rule**: Never return `writer.WrittenMemory` or pass it to
`Task.Run` after the `using` block exits -- the backing array is already back in
the shared pool.

## 4. `MemoryOwner<T>` vs. `SpanOwner<T>` & `AllocationMode`

`MemoryOwner<T>` (`sealed class : IMemoryOwner<T>`) and `SpanOwner<T>`
(`readonly ref struct`) track exact logical `.Length` so callers cannot read
uninitialized tail bytes from oversized pool buckets.

- Pass `AllocationMode.Clear` when zero-initialized memory is required.
- When a factory method transfers ownership of a `MemoryOwner<T>` to its
  caller, wrap initialization in `try / catch` and call `owner.Dispose()` on
  exception or cancellation.

```csharp
using CommunityToolkit.HighPerformance.Buffers;

internal static class ExactBufferHelpers
{
    internal static int SumChecksum(ReadOnlySpan<byte> input)
    {
        using var scratch = SpanOwner<byte>.Allocate(input.Length, AllocationMode.Clear);
        input.CopyTo(scratch.Span);
        int sum = 0;
        foreach (byte b in scratch.Span)
        {
            sum = checked(sum + b);
        }
        return sum;
    }

    internal static async Task<MemoryOwner<byte>> ReadExactAsync(
        Stream stream,
        int length,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var owner = MemoryOwner<byte>.Allocate(length, AllocationMode.Clear);
        try
        {
            await stream.ReadExactlyAsync(owner.Memory, ct).ConfigureAwait(false);
            return owner;
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }
}
```

## 5. `RecyclableMemoryStreamManager` Options & Diagnostics

Standard `MemoryStream` doubles contiguous byte arrays into the LOH and copies
on `.ToArray()`. Use a single shared `RecyclableMemoryStreamManager` (MIT) when
a third-party SDK strictly requires a `Stream`, and always cap free pools.

| Option | Recommended Baseline | Purpose |
| --- | --- | --- |
| `BlockSize` | `64 * 1024` (64 KB) | Small-pool chunk size (`< 85 KB` LOH threshold) |
| `LargeBufferMultiple` | `1024 * 1024` (1 MB) | Increment for large contiguous buffers |
| `MaximumBufferSize` | `16 * 1024 * 1024` (16 MB) | Largest single pooled buffer retained |
| `MaximumSmallPoolFreeBytes` | `32 * 1024 * 1024` (32 MB) | Caps idle small-pool RAM retention |
| `MaximumLargePoolFreeBytes` | `16 * 1024 * 1024` (16 MB) | Caps idle large-pool RAM retention |
| `ThrowExceptionOnToArray` | `true` | Catches accidental contiguous LOH copies |
| `AggressiveBufferReturn` | `true` | Returns buffers promptly on dispose |

```csharp
using System.Buffers;
using System.Diagnostics.Metrics;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.IO;

internal sealed class PooledStreamEncoder
{
    private static readonly RecyclableMemoryStreamManager Pool = new(
        new RecyclableMemoryStreamManager.Options
        {
            BlockSize = 64 * 1024,
            LargeBufferMultiple = 1024 * 1024,
            MaximumBufferSize = 16 * 1024 * 1024,
            MaximumSmallPoolFreeBytes = 32 * 1024 * 1024,
            MaximumLargePoolFreeBytes = 16 * 1024 * 1024,
            ThrowExceptionOnToArray = true,
            AggressiveBufferReturn = true
        });

    internal static void RegisterMetrics(Counter<long> leaks, Counter<long> largeDiscards)
    {
        Pool.StreamFinalized += (_, _) => leaks.Add(1);
        Pool.LargeBufferDiscarded += (_, args) =>
            largeDiscards.Add(1, new KeyValuePair<string, object?>("reason", args.Reason));
    }

    internal static async Task WriteJsonAsync<T>(
        T value,
        PipeWriter destination,
        JsonTypeInfo<T> typeInfo,
        CancellationToken ct)
    {
        using var ms = Pool.GetStream("payload-encode");
        await JsonSerializer.SerializeAsync(ms, value, typeInfo, ct).ConfigureAwait(false);
        foreach (ReadOnlyMemory<byte> segment in ms.GetReadOnlySequence())
        {
            destination.Write(segment.Span);
        }
        await destination.FlushAsync(ct).ConfigureAwait(false);
    }
}
```

Subscribe to `StreamFinalized`, `BlockCreated`, and `LargeBufferDiscarded` to
detect undisposed streams and right-size pool ceilings under real traffic.
Consume `ms.GetReadOnlySequence()` strictly before `ms.Dispose()`.

## 6. Zero-Copy gRPC `Marshaller<T>`

For high-throughput custom gRPC payloads (for example, `MemoryPack`), write
directly into `SerializationContext.GetBufferWriter()` and read directly from
`DeserializationContext.PayloadAsReadOnlySequence()` instead of
`PayloadAsNewBuffer()`. Always enforce `MaxReceiveMessageSize` server-side and
reject empty/null deserialization results explicitly rather than using `!`.

## 7. `MemoryMarshal.Cast` & Init-Only DOD Fixed Rings

Only introduce Struct-of-Arrays (SoA) ring buffers when profiling proves GC
pauses or CPU cache misses dominate an isolated, fixed-capacity core (telemetry
ingestion, codecs, simulation ticks). Avoid DOD on ordinary CRUD endpoints.

- Allocate backing arrays strictly during construction (zero hot-loop allocs).
- Use **unsigned** modulo arithmetic (`(int)(_writeIndex++ % (uint)_length)`) so
  wrapping past `int.MaxValue` never produces a negative index.
- Validate byte divisibility and endianness before `MemoryMarshal.Cast<byte, T>`.

```csharp
using System.Runtime.InteropServices;

internal sealed class FixedTelemetryRing
{
    private readonly long[] _timestamps;
    private readonly double[] _values;
    private uint _writeIndex;

    internal FixedTelemetryRing(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, 1_048_576);
        _timestamps = new long[capacity];
        _values = new double[capacity];
    }

    internal int Capacity => _timestamps.Length;

    internal void Record(long timestampTicks, double value)
    {
        int slot = (int)(_writeIndex++ % (uint)_timestamps.Length);
        _timestamps[slot] = timestampTicks;
        _values[slot] = value;
    }

    internal (long TimestampTicks, double Value) ReadSlot(int logicalSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(logicalSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(logicalSlot, _timestamps.Length);
        return (_timestamps[logicalSlot], _values[logicalSlot]);
    }

    internal static int SumAlignedInt32(ReadOnlySpan<byte> bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(bytes.Length % sizeof(int), 0);
        ReadOnlySpan<int> ints = MemoryMarshal.Cast<byte, int>(bytes);
        int total = 0;
        foreach (int value in ints)
        {
            total = checked(total + value);
        }
        return total;
    }
}
```

## 8. Verification Checklist

- [ ] Allocation hotspot is profiled before introducing manual pooling or SoA rings.
- [ ] Every `ArrayPool<T>.Shared.Rent` pairs with `Return` inside `finally` (`clearArray: true` for secrets/PII).
- [ ] Consumers slice strictly by logical written count / `MemoryOwner<T>.Memory` -- never `rentedArray.Length`.
- [ ] Zero pooled `Span<T>`, `Memory<T>`, or `ReadOnlySequence<byte>` escape past `Dispose` or `Return`.
- [ ] `RecyclableMemoryStreamManager` sets explicit `MaximumBufferSize`, `MaximumSmallPoolFreeBytes`, `MaximumLargePoolFreeBytes`, and `ThrowExceptionOnToArray = true`.
- [ ] Fixed rings use unsigned modulo indices and validate capacity ceilings at construction.
