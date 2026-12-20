# 06. Resource Lifetimes: `IDisposable`, `IAsyncDisposable`, `SafeHandle` & `AsyncLazy`

## Contents

1. [Disposal Pattern Selection Matrix](#1-disposal-pattern-selection-matrix)
2. [Minimal `sealed` `IDisposable` (No Finalizer)](#2-minimal-sealed-idisposable-no-finalizer)
3. [Canonical Unsealed `Dispose(bool)` Template](#3-canonical-unsealed-disposebool-template)
4. [Dual `IAsyncDisposable` + `IDisposable` & `await using`](#4-dual-iasyncdisposable--idisposable--await-using)
5. [`SafeHandle` Subclasses & Paired `DangerousAddRef`/`DangerousRelease`](#5-safehandle-subclasses--paired-dangerousaddrefdangerousrelease)
6. [`AsyncLazy<T>.DisposeValueAsync` & `VSTHRD112`/`VSTHRD113`](#6-asynclazytdisposevalueasync--vsthrd112vsthrd113)
7. [DI Container Ownership & Captive-Dependency Boundaries](#7-di-container-ownership--captive-dependency-boundaries)
8. [Verification Checklist](#8-verification-checklist)

---

## 1. Disposal Pattern Selection Matrix

| Type Shape | Implement | Finalizer? | Key Rule |
| --- | --- | --- | --- |
| `sealed` owning managed `IDisposable` only | `IDisposable` (flat `Dispose()`) | **No** | Use `Interlocked.Exchange` guard; skip `Dispose(bool)` |
| Unsealed base class intended for inheritance | `IDisposable` + `protected virtual Dispose(bool)` | Only if raw handle (prefer `SafeHandle`) | Derived calls `base.Dispose(disposing)` in `finally` |
| Async I/O cleanup (streams, DB, channels) | `IAsyncDisposable` (+ `IDisposable` if needed) | **No** | Callers use `await using`; zero sync-over-async in `Dispose()` |
| Raw OS handle (`HANDLE`, `HICON`, `SOCKET`, native mem) | `SafeHandleZeroOrMinusOneIsInvalid` subclass | Inherited from `SafeHandle` | Override `ReleaseHandle()`; pair `DangerousAddRef`/`Release` |
| Lazy async resource holder | `DisposeValueAsync()` (no `IDisposable`) | **No** | Cached `DisposedSentinel` task; never start factory just to dispose |
| DI-resolved service | Do **not** dispose manually | N/A | Container/scope (`CreateAsyncScope`) owns teardown |

## 2. Minimal `sealed` `IDisposable` (No Finalizer)

Adding a `~Finalizer` to a class that owns only managed objects promotes every
instance into the Gen1/Gen2 finalization queue and risks touching already-finalized
fields. Keep `sealed` owners concise and idempotent with `Interlocked.Exchange`.

```csharp
internal sealed class PollingClient : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _disposed;

    internal CancellationToken Token
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return _cts.Token;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _cts.Cancel();
        _cts.Dispose();
        _gate.Dispose();
    }
}
```

## 3. Canonical Unsealed `Dispose(bool)` Template

Reserve `Dispose(bool disposing)` strictly for unsealed base classes. Guard
both base and derived classes with independent `_disposed` flags, touch managed
fields **only** when `disposing` is `true`, and always call
`base.Dispose(disposing)` inside `finally`.

```csharp
internal class ManagedComponentBase : IDisposable
{
    private readonly SemaphoreSlim _baseGate = new(1, 1);
    private bool _disposed;

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            _baseGate.Dispose();
        }

        _disposed = true;
    }

    protected void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

internal sealed class DerivedWorker : ManagedComponentBase
{
    private readonly CancellationTokenSource _cts = new();
    private bool _derivedDisposed;

    protected override void Dispose(bool disposing)
    {
        if (_derivedDisposed)
        {
            return;
        }

        try
        {
            if (disposing)
            {
                _cts.Cancel();
                _cts.Dispose();
            }
            _derivedDisposed = true;
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}
```

## 4. Dual `IAsyncDisposable` + `IDisposable` & `await using`

Whenever teardown performs async I/O (flushing buffered streams, closing DB or
WebSocket sessions, draining bounded `Channel<T>` workers), implement
`IAsyncDisposable` so callers use `await using`. Use `ConfigureAwait(false)`
inside library `DisposeAsync` methods, and **never** implement `Dispose()` via
`DisposeAsync().AsTask().GetAwaiter().GetResult()` (sync-over-async deadlock).

```csharp
internal sealed class BufferedLogSession(Stream target) : IAsyncDisposable, IDisposable
{
    private readonly MemoryStream _buffer = new();
    private int _disposed;

    internal ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _buffer.WriteAsync(bytes, ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            if (_buffer.Length > 0)
            {
                _buffer.Position = 0;
                await _buffer.CopyToAsync(target).ConfigureAwait(false);
                await target.FlushAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            await _buffer.DisposeAsync().ConfigureAwait(false);
            await target.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _buffer.Dispose();
        target.Dispose();
    }
}
```

## 5. `SafeHandle` Subclasses & Paired `DangerousAddRef`/`DangerousRelease`

Never store raw `nint`/`IntPtr` OS handles inside managed classes with custom
finalizers. Subclass `SafeHandleZeroOrMinusOneIsInvalid` (or
`SafeHandleMinusOneIsInvalid` when `0` is valid), provide a private
parameterless constructor for interop marshaling, and pair every
`DangerousAddRef` with `DangerousRelease` inside `finally` to prevent handle
ref-count leaks and double-frees.

```csharp
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed class SafeNativeMemoryHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private SafeNativeMemoryHandle() : base(ownsHandle: true) { }

    internal SafeNativeMemoryHandle(int byteLength) : base(ownsHandle: true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        SetHandle(Marshal.AllocHGlobal(byteLength));
    }

    protected override bool ReleaseHandle()
    {
        Marshal.FreeHGlobal(handle);
        return true;
    }
}

internal static class SafeHandleLease
{
    internal static void WithLease(SafeNativeMemoryHandle ownedHandle, Action<nint> action)
    {
        bool refAdded = false;
        try
        {
            ownedHandle.DangerousAddRef(ref refAdded);
            action(ownedHandle.DangerousGetHandle());
        }
        finally
        {
            if (refAdded)
            {
                ownedHandle.DangerousRelease();
            }
        }
    }
}
```

## 6. `AsyncLazy<T>.DisposeValueAsync` & `VSTHRD112`/`VSTHRD113`

From `Microsoft.VisualStudio.Threading` (MIT):

- `AsyncLazy<T>` holds no unmanaged resources itself, so it omits `IDisposable`
  and exposes `DisposeValueAsync()` using a cached `DisposedSentinel` faulted
  task -- tearing down only already-created values without starting the factory.
- Enable both Roslyn analyzers in `.editorconfig` when mixing custom async
  disposal interfaces with `.NET 8--10`:
  - **`VSTHRD112`**: Implement `System.IAsyncDisposable` alongside any custom
    async-disposal interface so `await using` works.
  - **`VSTHRD113`**: Check for `System.IAsyncDisposable` wherever code probes
    for custom async-disposal interfaces so containers never skip cleanup.

```csharp
internal sealed class AsyncResourceHolder<T>(Func<CancellationToken, Task<T>> factory)
    where T : class, IAsyncDisposable
{
    private static readonly Task<T> DisposedSentinel =
        Task.FromException<T>(new ObjectDisposedException(nameof(AsyncResourceHolder<T>)));

    private readonly Lock _gate = new();
    private Task<T>? _valueTask;

    internal Task<T> GetValueAsync(CancellationToken ct)
    {
        using (_gate.EnterScope())
        {
            return _valueTask ??= factory(ct);
        }
    }

    internal async ValueTask DisposeValueAsync()
    {
        Task<T>? existing;
        using (_gate.EnterScope())
        {
            existing = _valueTask;
            _valueTask = DisposedSentinel;
        }

        if (existing is { IsCompletedSuccessfully: true })
        {
            T value = await existing.ConfigureAwait(false);
            await value.DisposeAsync().ConfigureAwait(false);
        }
    }
}
```

## 7. DI Container Ownership & Captive-Dependency Boundaries

In `Microsoft.Extensions.DependencyInjection`:

- **Never** wrap a DI-injected service in `using` inside endpoints or handlers
  -- the container or request scope owns its disposal.
- **Never** inject a `Scoped` disposable (such as `DbContext`) into a
  `Singleton` constructor (captive dependency). Inject `IServiceScopeFactory`
  instead.
- **Always** use `await using var scope = scopeFactory.CreateAsyncScope();`
  (never synchronous `CreateScope()`) inside background loops or singletons;
  calling `Dispose()` on a scope holding an `IAsyncDisposable`-only service
  throws `InvalidOperationException`.

## 8. Verification Checklist

- [ ] `sealed` managed-only owners use flat idempotent `Dispose()` with zero `~Finalizer`.
- [ ] Unsealed base classes guard both layers and invoke `base.Dispose(disposing)` in `finally`.
- [ ] Async owners implement `IAsyncDisposable` with `ConfigureAwait(false)` and zero sync-over-async `Dispose()`.
- [ ] Raw OS/native handles are wrapped in `SafeHandle` subclasses; every `DangerousAddRef` releases in `finally`.
- [ ] `VSTHRD112` and `VSTHRD113` enabled where custom async-disposal interfaces exist.
- [ ] Background workers create scopes with `CreateAsyncScope()`; zero manual `using` on DI-resolved services.
