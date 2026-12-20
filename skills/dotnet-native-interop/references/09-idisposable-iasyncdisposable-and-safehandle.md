# `IDisposable`, `IAsyncDisposable` & `SafeHandle` Lifetimes (.NET 8--10)

## Contents

- [Ownership & Disposal Decision Matrix](#ownership--disposal-decision-matrix)
- [1. `SafeHandle` Ownership & Scoped Leases](#1-safehandle-ownership--scoped-leases)
- [2. `IDisposable` for Sealed & Base Types](#2-idisposable-for-sealed--base-types)
- [3. `IAsyncDisposable` & DI Async Scopes](#3-iasyncdisposable--di-async-scopes)
- [4. `AsyncLazy<T>` & Threading Analyzers](#4-asynclazyt--threading-analyzers)
- [5. Anti-Patterns & Verification Checklist](#5-anti-patterns--verification-checklist)

## Ownership & Disposal Decision Matrix

| Scenario | Pattern | Avoid |
| --- | --- | --- |
| `sealed` class, managed disposables only | `public void Dispose()` (no finalizer, no `Dispose(bool)`) | Needless `~Finalizer` delaying GC promotion |
| Unsealed base class with disposables | `Dispose()` + `protected virtual Dispose(bool)` + `GC.SuppressFinalize(this)` | Missing `_disposed` guard causing double-free |
| OS handle (`HANDLE`, `HICON`, `SOCKET`, FD) | Subclass `SafeHandleZeroOrMinusOneIsInvalid` | Raw `IntPtr` fields or unbalanced `DangerousAddRef` |
| Async I/O teardown (streams, DB, sockets) | `IAsyncDisposable` + `await using` | `.GetAwaiter().GetResult()` inside `Dispose()` |
| DI-managed scoped service | Container owns lifetime (`CreateAsyncScope()`) | Manual dispose of resolved services; captive Scoped in Singleton |

## 1. `SafeHandle` Ownership & Scoped Leases

Wrap every OS/native handle in a `SafeHandle` subclass. The runtime keeps the
handle alive across P/Invoke calls and releases it deterministically even on
process teardown or unexpected exceptions.

```csharp
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed class SafeLibraryHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private SafeLibraryHandle() : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle()
    {
        // Replace with native CloseHandle / FreeLibrary / dlclose returning bool.
        bool closed = NativeClose(handle);
        handle = nint.Zero;
        return closed;
    }

    private static bool NativeClose(nint rawHandle) => rawHandle != nint.Zero;
}
```

When a temporary raw pointer is strictly required, balance `DangerousAddRef`
and `DangerousRelease` inside `try/finally`:

```csharp
internal static class HandleLeaseHelper
{
    internal static int WithRawHandle(SafeHandle safeHandle, Func<nint, int> action)
    {
        bool refAdded = false;
        try
        {
            safeHandle.DangerousAddRef(ref refAdded);
            return action(safeHandle.DangerousGetHandle());
        }
        finally
        {
            if (refAdded)
            {
                safeHandle.DangerousRelease();
            }
        }
    }
}
```

## 2. `IDisposable` for Sealed & Base Types

Use an atomic `Interlocked.Exchange(ref _disposed, 1)` guard so concurrent or
repeated `Dispose()` calls are idempotent and lock-free.

```csharp
internal sealed class ManagedLeaseOwner(IDisposable inner) : IDisposable
{
    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            inner.Dispose();
        }
    }
}
```

## 3. `IAsyncDisposable` & DI Async Scopes

Always consume async owners via `await using` and ensure background workers
resolve scoped dependencies inside `await using var scope = scopeFactory.CreateAsyncScope();`.

```csharp
using System.Buffers;

internal sealed class PooledAsyncBufferOwner(Stream inner, int bufferSize) : IAsyncDisposable
{
    private readonly byte[] _rented = ArrayPool<byte>.Shared.Rent(bufferSize);
    private int _disposed;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            await inner.FlushAsync().ConfigureAwait(false);
            await inner.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(_rented, clearArray: true);
        }
    }
}
```

## 4. `AsyncLazy<T>` & Threading Analyzers

- For lazily initialized async disposables, expose a `DisposeValueAsync` helper
  that disposes the inner value only if initialization completed, returning a
  cached faulted/disposed task rather than blocking threads.
- Enable `VSTHRD112` and `VSTHRD113` (`Microsoft.VisualStudio.Threading.Analyzers`)
  so custom async-disposal types implement BCL `System.IAsyncDisposable`.
- Turn on `ValidateScopes = true` and `ValidateOnBuild = true` in DI hosts to
  catch captive disposables at startup.

## 5. Anti-Patterns & Verification Checklist

- `[-]` Calling `DangerousAddRef` without a matching `DangerousRelease` in
  `finally`.
- `[-]` Omitting `_disposed` guards before native `Destroy*`/`Close*` calls
  (double-free / handle recycling vulnerability).
- `[-]` Calling `.Result` or `.GetAwaiter().GetResult()` inside `Dispose()`.
- `[-]` Adding a `~Finalizer` to a `sealed` class that holds only managed
  disposables or `SafeHandle` fields.
- `[+]` Every OS handle subclasses `SafeHandle` (`ownsHandle: true`).
- `[+]` All `Dispose` / `DisposeAsync` implementations are idempotent and
  thread-safe.
- `[+]` Pooled buffers carrying sensitive data pass `clearArray: true` on
  return.
