# `MemoryMarshal`, `GCHandle` & Pinning Discipline (.NET 8--10)

## Contents

- [Overview](#overview)
- [1. `MemoryMarshal` Zero-Copy Views](#1-memorymarshal-zero-copy-views)
- [2. `fixed` Statement & Stack Pinning Discipline](#2-fixed-statement--stack-pinning-discipline)
- [3. `GCHandle` Lifetimes & User-Data Callbacks](#3-gchandle-lifetimes--user-data-callbacks)
- [4. Pooled Scratch Buffers for FFI](#4-pooled-scratch-buffers-for-ffi)
- [5. Anti-Patterns & Hardening Checklist](#5-anti-patterns--hardening-checklist)

## Overview

Low-level interop frequently bridges managed contiguous memory (`Span<T>`,
`Memory<T>`, arrays, structs) with unmanaged C/Rust/Win32 APIs. This reference
covers safe `MemoryMarshal` conversions, minimal-duration pinning, and
deterministic `GCHandle` ownership without GC heap fragmentation or dangling
pointers.

## 1. `MemoryMarshal` Zero-Copy Views

Use `MemoryMarshal` instead of unsafe pointer casts when reinterpreting
unmanaged (blittable) value types:

- `MemoryMarshal.Cast<TFrom, TTo>(Span<TFrom>)` validates alignment/size ratios
  without heap allocation.
- `MemoryMarshal.AsBytes(Span<T>)` / `MemoryMarshal.Read<T>(ReadOnlySpan<byte>)`
  avoid `Marshal.PtrToStructure` boxing overhead.
- `MemoryMarshal.CreateReadOnlySpanFromNullTerminated(byte*)` MUST be paired
  with an upper-bound check when buffer termination is untrusted.

```csharp
using System.Runtime.InteropServices;

internal readonly record struct HeaderPacket(uint Magic, uint PayloadLength);

internal static class PacketReader
{
    internal static bool TryReadHeader(ReadOnlySpan<byte> buffer, out HeaderPacket header)
    {
        if (buffer.Length < Marshal.SizeOf<HeaderPacket>())
        {
            header = default;
            return false;
        }

        header = MemoryMarshal.Read<HeaderPacket>(buffer);
        return true;
    }

    internal static ReadOnlySpan<byte> AsBoundedUtf8(ReadOnlySpan<byte> raw, int maxBytes)
    {
        int limit = Math.Min(raw.Length, Math.Max(0, maxBytes));
        int nul = raw[..limit].IndexOf((byte)0);
        return nul >= 0 ? raw[..nul] : raw[..limit];
    }
}
```

## 2. `fixed` Statement & Stack Pinning Discipline

- Keep `fixed` blocks as short as physically possible; never `await` or invoke
  arbitrary managed callbacks while holding a pinned pointer.
- Guard against empty spans before calling `MemoryMarshal.GetReference` or
  indexing `&span[0]`.
- For small fixed-size scratch buffers (`<= 1024` bytes), prefer `stackalloc`
  into a `Span<byte>` rather than renting heap memory; for dynamic or larger
  sizes, rent from `ArrayPool<byte>.Shared`.

```csharp
internal static unsafe class SpanPinHelper
{
    internal static int ComputeTag(ReadOnlySpan<byte> input, Span<byte> output)
    {
        if (input.IsEmpty || output.IsEmpty)
        {
            return -1;
        }

        fixed (byte* pIn = input)
        fixed (byte* pOut = output)
        {
            // Invoke short synchronous native call strictly inside fixed scope.
            return CopyBounded(pIn, input.Length, pOut, output.Length);
        }
    }

    private static int CopyBounded(byte* src, int srcLen, byte* dst, int dstLen)
    {
        int count = Math.Min(srcLen, dstLen);
        Buffer.MemoryCopy(src, dst, dstLen, count);
        return count;
    }
}
```

## 3. `GCHandle` Lifetimes & User-Data Callbacks

When a native API accepts an opaque `nint userData` cookie for callbacks:

| `GCHandleType` | Use Case | Caution |
| --- | --- | --- |
| `Normal` | Passing a managed state object through opaque native `nint` | Prevents GC until `Free()`; pair with `IDisposable` or `finally` |
| `Weak` | Native host holds callback referencing a managed owner | Check `handle.IsAllocated && handle.Target is T owner` inside callback |
| `Pinned` | Async/overlapping native I/O requiring fixed address | Fragmentation hazard; prefer `GC.AllocateArray<byte>(n, pinned: true)` (`.NET 5+`) |

```csharp
using System.Runtime.InteropServices;

internal sealed class CallbackStateHandle : IDisposable
{
    private GCHandle _handle;
    private int _freed;

    internal CallbackStateHandle(object state, bool weak = false)
    {
        _handle = GCHandle.Alloc(state, weak ? GCHandleType.Weak : GCHandleType.Normal);
    }

    internal nint ToPointer() =>
        Volatile.Read(ref _freed) == 0 && _handle.IsAllocated
            ? GCHandle.ToIntPtr(_handle)
            : nint.Zero;

    internal static bool TryGetTarget<T>(nint ptr, out T? target) where T : class
    {
        target = null;
        if (ptr == nint.Zero)
        {
            return false;
        }

        GCHandle handle = GCHandle.FromIntPtr(ptr);
        if (!handle.IsAllocated || handle.Target is not T typed)
        {
            return false;
        }

        target = typed;
        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _freed, 1) == 0 && _handle.IsAllocated)
        {
            _handle.Free();
        }
    }
}
```

## 4. Pooled Scratch Buffers for FFI

- Rent temporary byte/char arrays via `ArrayPool<byte>.Shared.Rent(length)`.
- Return them in `finally` with `clearArray: true` whenever buffers hold
  tokens, keys, passwords, or PII.
- Never let a `Span<byte>` wrapping a rented buffer escape after returning the
  buffer to the pool.

## 5. Anti-Patterns & Hardening Checklist

- `[-]` Holding `GCHandleType.Pinned` across long-lived requests or async I/O.
  Use the pinned object heap (`GC.AllocateArray<T>(len, pinned: true)`) or
  `NativeMemory.Alloc` when long-lived fixed memory is required.
- `[-]` Calling `GCHandle.FromIntPtr(ptr)` without validating `ptr != 0` and
  `handle.IsAllocated`.
- `[-]` Passing `ref` to a managed struct containing reference fields into
  native code (blocked by `[assembly: DisableRuntimeMarshalling]`).
- `[+]` Prefer `MemoryMarshal.Read<T>` / `TryRead` and explicit length guards.
- `[+]` Track every `GCHandle.Alloc` with a single owner implementing
  idempotent `Dispose()`.
- `[+]` Clear sensitive pooled scratch arrays on return.
