# Native Interop, Unsafe Mechanics & Resource Lifetimes (.NET 8--10)

- **Domain**: `systems-interop-and-bcl` (Stage 3 domain)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (`C# 12 / 13 / 14`) -- excludes post-.NET 10 previews and `C# 15`
- **Side**: Shared / Libraries / Desktop / Native Hosts / Workers
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-015/01` (`P01`--`P15`), `INV-015`: INV-015/README.md
- **License Hygiene**: All cited repositories (`microsoft/CsWin32`, `AaronRobinsonMSFT/DNNE`, `dotMorten/WinUIEx`, `microsoft/vs-threading`) are MIT-licensed. All snippets below are minimal, original, `.NET 8--10` illustrations.

---

## 1. Context & When to Apply

Apply this document whenever calling native C/Win32/COM libraries from C#,
exporting managed entry points to native callers, using `unsafe` pointers or
`[UnsafeAccessor]`, or implementing `IDisposable` / `IAsyncDisposable` and DI
resource ownership. It does not cover lock-free concurrency, CPU SIMD, or
`HybridCache`/`NodaTime` (companion doc 2 in `systems-interop-and-bcl/`).

### Interop Mechanism Matrix (`.NET <= 10`)

| Mechanism | Native AOT / Trim | Runtime Marshalling | Perf Overhead | Best Fit |
| --- | --- | --- | --- | --- |
| `[LibraryImport]` (`.NET 7+`) | `[+]` Full | Zero (source-gen) | Lowest | Handwritten cross-platform native C calls |
| `CsWin32` (`SourceGen`) | `[+]` Full (`allowMarshaling: false`) | Configurable | Lowest | Windows Win32 / COM with `SafeHandle` + `PInvoke015`-`018` |
| `ComWrappers` / `[GeneratedComClass]` | `[+]` Full | Zero (source-gen vtable) | Lowest | Modern COM interop replacing `[ComImport]` |
| `[UnmanagedCallersOnly]` + `delegate*` | `[+]` Full | None (blittable only) | Zero thunk | Reverse P/Invoke callbacks, Win32 subclassing, `DNNE` DLL exports |
| `[UnsafeAccessor]` (`.NET 8+`) | `[+]` Zero reflection | N/A (managed) | Direct JIT call | Hot-path non-public member access replacing reflection |
| `[DllImport]` (legacy) | `[-]` Stub emit / limited | Enabled by default | Medium | Legacy `.NET Framework` multi-target fallback only |

### `IDisposable` / `IAsyncDisposable` Decision Matrix

| Scenario | Recommended Pattern | Primary Trap |
| --- | --- | --- |
| `sealed` class owning managed `IDisposable` | `public void Dispose()` (no finalizer, no `Dispose(bool)`) | Adding needless `~Finalizer()` delays GC 1--2 generations |
| Unsealed base owning managed/unmanaged | `Dispose()` + `protected virtual Dispose(bool)` + `GC.SuppressFinalize(this)` | Missing `_disposed` guard -> double-free / double-`DestroyIcon` |
| OS handle (`HANDLE`, `HICON`, `SOCKET`) | Subclass `SafeHandle` (`IsInvalid` + `ReleaseHandle()`) | Raw `IntPtr` or unbalanced `DangerousAddRef` |
| Async I/O flush/close (streams, pipes, DB) | `IAsyncDisposable` (`ValueTask DisposeAsync()`) + `await using` | Sync `.GetAwaiter().GetResult()` inside `Dispose()` |
| DI-managed services | Container owns disposal; `CreateAsyncScope()` for `IAsyncDisposable` | Disposing resolved services manually; captive Scoped in Singleton |
| Async lazy factory (`AsyncLazy<T>`) | Expose `DisposeValueAsync()` without claiming caller ownership | Blocking on `Value.Result` |

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Use `[LibraryImport]` + `DefaultDllImportSearchPaths(System32)` + `Utf16` in `internal static partial class` | `[P2/P3/P4]` Eliminates JIT stubs & DLL-hijacking; AOT-safe (`CsWin32` `P01`) |
| `BP-02` | `[+]` | Enable `[assembly: DisableRuntimeMarshalling]` on `.NET 8--10` interop assemblies | `[P1/P3/P4]` Compile-time blittable guarantee; zero hidden marshalling allocs (`CsWin32` `P02`) |
| `BP-03` | `[+]` | Wrap OS handles in `SafeHandle` + `PInvoke015`--`PInvoke018` scoped leases | `[P1/P2]` Prevents use-after-free & double-free statically (`CsWin32` `P03`) |
| `BP-04` | `[+]` | Zero-copy `readonly partial struct` native views (`AsSpan()`) + `ArrayPool<byte>.Shared` | `[P3/P4]` Avoids heap copies and LOH churn across FFI boundaries (`CsWin32` `P04`) |
| `BP-05` | `[+]` | Canonical `IDisposable` / `IAsyncDisposable` + `await using` + `VSTHRD112`/`VSTHRD113` | `[P1/P3/P4]` Ensures deterministic async teardown with zero deadlocks (`vs-threading` `P13`) |
| `BP-06` | `[+]` | `[UnsafeAccessor]` (`.NET 8+`) over reflection & `internal sealed` defaults | `[P3/P4]` Direct JIT dispatch, trim/AOT-safe, minimal exported API surface (`P14`) |
| `CP-01` | `[ ]` | `ComWrappers` / `[GeneratedComClass]` + `[ComOutPtr]` release-on-error | `[P1/P4]` Trim-safe modern COM replacing `[ComImport]`; requires strict `try/finally` release (`CsWin32` `P05`/`P06`) |
| `CP-02` | `[ ]` | Source-generated `[CustomMarshaller]` (`MarshalMode`) for custom blittable types | `[P3/P4]` Zero-boxing enum/struct marshalling; keep `Free` no-op (`CsWin32` `P07`) |
| `CP-03` | `[ ]` | `[UnmanagedCallersOnly]` + `delegate* unmanaged` (`DNNE` / Win32 subclassing) | `[P1/P3/P4]` Zero-thunk reverse P/Invoke; demands `try/catch` + `Interlocked` + weak `GCHandle` (`DNNE` `P08`, `WinUIEx` `P10`) |
| `CP-04` | `[ ]` | `AsyncLazy<T>.DisposeValueAsync()` & legacy `[DllImport]` multi-target fallback | `[P1/P4]` Clean async ownership; limit `[DllImport]` strictly to `net472`/older TFMs (`vs-threading` `P12`) |
| `AP-01` | `[-]` | Unchecked raw pointer exports & unbounded `new string(sbyte*)` | `[P2/P3]` Access violations, DoS reads, heap allocations on malformed C input (`DNNE` `P09`) |
| `AP-02` | `[-]` | Uncaught exceptions in `[UnmanagedCallersOnly]` & non-atomic `classidcounter++` | `[P1]` Immediate process crash + multi-thread subclass ID race (`WinUIEx` `P10`) |
| `AP-03` | `[-]` | Unbalanced `DangerousAddRef`, missing `_disposed`, double-`DestroyIcon`, unbounded `FromByteArray` | `[P1/P2/P3]` Handle leaks, double-free, OOB indexing, heap copies (`WinUIEx` `P11`) |
| `AP-04` | `[-]` | Sync-over-async in `Dispose()`, needless finalizers, or DI captive disposables | `[P1/P3]` Thread-pool deadlocks, GC promotion lag, premature disposal |
| `AP-05` | `[-]` | Returning `null` from `ToString()`, `null!` suppressions, or `[LibraryImport]` in C# 14 `extension` blocks | `[P1/P4]` Format/log `NullReferenceException`s & unsupported codegen (`CsWin32` `P14`/`P15`) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: `[LibraryImport]` + `DefaultDllImportSearchPaths(System32)` + `Utf16`
- **Why Best Practice**: Replaces runtime IL stub emission with compile-time source generation (`microsoft/CsWin32 @ 8475a46`, `Generator.Extern.cs` L243-L269, `SimpleSyntaxFactory.cs` L238-L272). Setting `DefaultDllImportSearchPaths(DllImportSearchPath.System32)` blocks working-directory DLL search-order hijacking, and `StringMarshalling.Utf16` preserves Unicode fidelity.
- **Why Not Alternatives**: Legacy `[DllImport]` defeats Native AOT cleanliness and carries JIT stub overhead. Keep `[LibraryImport]` inside `internal static partial class` containers (C# 14 `extension(...)` blocks are not supported by `[LibraryImport]`).

```csharp
internal static partial class NativeKernel
{
    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentProcessId")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint GetCurrentProcessId();
}
```

### `[+] BP-02`: `[assembly: DisableRuntimeMarshalling]`
- **Why Best Practice**: Enforces strictly blittable or source-generated custom marshallers across the assembly (`CsWin32 @ 8475a46`, `CsWin32GeneratorTestsBase.cs` L198-L209), turning accidental runtime marshalling into a compile error.
- **Why Not Alternatives**: Leaving runtime marshalling enabled hides expensive heap conversions and late AOT failures.

### `[+] BP-03`: `SafeHandle` Ownership & Scoped Lease Safety (`PInvoke015`--`PInvoke018`)
- **Why Best Practice**: Every OS handle subclasses `SafeHandle` (`IsInvalid` + `ReleaseHandle()`), never raw `IntPtr`. `CsWin32` enforces Error-level analyzer rules (`SafeHandleAnalyzer.cs` L12-L58, L109-L128): `PInvoke015` (lease must be `using`), `PInvoke016` (active owner/lease scope), `PInvoke017` (raw handle cannot escape), and `PInvoke018` (never free a `SafeHandle`-owned value manually).
- **Why Not Alternatives**: Raw `IntPtr` leaks on exceptions and risks double-free or handle-recycling attacks.

### `[+] BP-04`: Zero-Copy Native Views (`AsSpan()`) & `ArrayPool<byte>.Shared`
- **Why Best Practice**: Wrap constant native pointers in `internal unsafe readonly partial struct` (`PCSTR`/`PCWSTR`, `CsWin32 @ 8475a46`, `templates/PCSTR.cs` L5-L49) exposing `ReadOnlySpan<byte>` / `ReadOnlySpan<char>` via `AsSpan()` with `checked` lengths. Rent temporary FFI buffers from `ArrayPool<byte>.Shared` and return them in `finally` (`clearArray: true` for sensitive data).
- **Why Not Alternatives**: Allocating `new string(sbyte*)` or `new byte[size]` per call causes LOH churn and GC pauses.

### `[+] BP-05`: Canonical `IDisposable` / `IAsyncDisposable` & `VSTHRD112`/`VSTHRD113`
- **Why Best Practice**: Implement `public void Dispose()` without finalizers on `sealed` classes owning managed resources; implement `IAsyncDisposable` (`ValueTask DisposeAsync()`) for async flush/close streams and pipes, consumed via `await using` and DI `CreateAsyncScope()`. Enforce `VSTHRD112` / `VSTHRD113` (`microsoft/vs-threading @ 91c55df`) so custom async-disposal types always implement BCL `System.IAsyncDisposable`.
- **Why Not Alternatives**: Calling `.GetAwaiter().GetResult()` inside `Dispose()` risks deadlocks on `SynchronizationContext` threads.

```csharp
internal sealed class BufferedPipeWriter(Stream stream, int scratchSize) : IAsyncDisposable
{
    private readonly byte[] _scratch = ArrayPool<byte>.Shared.Rent(scratchSize);
    private int _disposed;

    internal Memory<byte> Buffer => _scratch.AsMemory(0, scratchSize);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            await stream.FlushAsync();
            await stream.DisposeAsync();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(_scratch, clearArray: true);
        }
    }
}
```

### `[+] BP-06`: `[UnsafeAccessor]` (`.NET 8+`) & `internal sealed` Visibility Boundaries
- **Why Best Practice**: `[UnsafeAccessor]` reaches non-public constructors, methods, and fields with direct JIT dispatch and zero reflection (`IsAotCompatible`). Default `[LibraryImport]` classes, `SafeHandle` subclasses, custom marshallers, and disposal wrappers to `internal sealed` / `internal static partial`; reserve `public` strictly for exported DLL entry points (`[UnmanagedCallersOnly]` / `[DNNE.Export]`), Roslyn analyzers, and published SDK APIs.
- **Why Not Alternatives**: `FieldInfo`/`MethodInfo` reflection breaks trimming and adds severe hot-path overhead.

### `[ ] CP-01`: Modern `ComWrappers` / `[GeneratedComClass]` & `[ComOutPtr]`
- **Apply Only When**: Interacting with Windows/cross-platform COM interfaces on `.NET 8--10` with trimming or Native AOT (`CsWin32 @ 8475a46`, `templates/ComOrWinRTObjectMarshaller.cs` L1-L120, `templates/ComOutPtr.cs` L16-L43).
- **Do NOT Apply When**: Legacy `.NET Framework`-only hosts requiring built-in `[ComImport]`.
- **Why Conditional**: Requires careful ABI ref-count discipline -- release stray non-zero `requestedInterface` pointers if `hr < 0`, and always release temporary identity pointers in `finally`.

### `[ ] CP-02`: Source-Generated `[CustomMarshaller]` (`MarshalMode`)
- **Apply Only When**: Marshalling custom enums, flags, or blittable spans with `[assembly: DisableRuntimeMarshalling]` (`CsWin32 @ 8475a46`, `Generator.CustomMarshaller.cs` L8-L99).
- **Do NOT Apply When**: Simple built-in blittable primitives require zero custom code.
- **Why Conditional**: Keeps `Free` empty and zero-allocation, but mistakes in `ManagedToUnmanagedIn` lifetime produce dangling pointers.

### `[ ] CP-03`: `[UnmanagedCallersOnly]` + `delegate* unmanaged` (`DNNE` / Subclassing)
- **Apply Only When**: Exporting managed C-ABI functions (`AaronRobinsonMSFT/DNNE @ 96ad049`, `FunctionPointerExports.cs` L24-L53) or registering AOT-safe Win32 subclass callbacks with `GCHandleType.Weak` (`dotMorten/WinUIEx @ 57fa4bc`, `WindowMessageMonitor.cs` L9-L119).
- **Do NOT Apply When**: Calling managed callbacks from managed code (use normal delegates/interfaces).
- **Why Conditional**: **Every** `[UnmanagedCallersOnly]` body MUST wrap logic in `try/catch` returning an explicit error code (uncaught exceptions terminate the process!) and use `Interlocked.Increment` + `.NET 9/10` `System.Threading.Lock`.

### `[ ] CP-04`: `AsyncLazy<T>.DisposeValueAsync()` & Legacy `[DllImport]` Fallback
- **Apply Only When**: Sharing lazily initialized async resources without pretending the lazy wrapper owns caller state (`microsoft/vs-threading @ 91c55df`, `AsyncLazy.cs` L11-L60), or conditionally compiling `[DllImport]` strictly for `#if NETFRAMEWORK`.
- **Do NOT Apply When**: Targeting `.NET 8--10` exclusively (use `[LibraryImport]`).
- **Why Conditional**: `DisposeValueAsync()` prevents blocking on `Value.Result`, using a cached `ObjectDisposedException` sentinel task.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Unchecked Raw Pointer Exports & Unbounded `new string(sbyte*)`
- **What It Looks Like**: `DNNE` test helpers accepting raw `sbyte*` with no null/length checks and allocating `new string(sbyte*)`, or returning raw `null` `void*`/`int*` pointers without error status (`AaronRobinsonMSFT/DNNE @ 96ad049`, `UnsafeExports.cs` L24-L95, `StringExports.cs` L29-L58).
- **Why Bad**: Causes access violations, unbounded memory reads on malformed C strings, and unnecessary heap allocations.
- **Replace With**: Accept explicit `(byte* ptr, int length)`, guard `if (ptr is null || length < 0) return -1;`, and inspect zero-copy via `new ReadOnlySpan<byte>(ptr, length)`.

### `[-] AP-02`: Uncaught Exceptions in `[UnmanagedCallersOnly]` & Non-Atomic Counters
- **What It Looks Like**: Invoking `handler.Invoke(...)` without `try/catch` inside `NewWindowProc` and incrementing `classid = classidcounter++;` across threads (`dotMorten/WinUIEx @ 57fa4bc`, `WindowMessageMonitor.cs` L14, L30, L84-L95).
- **Why Bad**: Any subscriber exception escaping `[UnmanagedCallersOnly]` aborts the process immediately; non-atomic `++` causes duplicate subclass ID collisions.
- **Replace With**: `try/catch` returning an explicit Win32 fallback result, `Interlocked.Increment(ref _classIdCounter)`, and `System.Threading.Lock`.

### `[-] AP-03`: Unbalanced `DangerousAddRef`, Double-`DestroyIcon` & Unbounded Buffers
- **What It Looks Like**: Calling `fileHandle.DangerousAddRef(ref addRef)` without ever calling `DangerousRelease()`, ignoring `disposing` / omitting `_disposed` before `PInvoke.DestroyIcon(Handle)`, and indexing `rgba[i * 4 + 3]` with no length check (`dotMorten/WinUIEx @ 57fa4bc`, `Icon.cs` L29-L30, L59-L80, L215-L218).
- **Why Bad**: Permanently leaks handle ref-counts, triggers double-free crashes on GC finalization, and risks buffer over-read/write.
- **Replace With**: Subclass `SafeHandle` (`ReleaseHandle()`), pair `DangerousAddRef`/`DangerousRelease` in `try/finally`, validate buffer lengths with `ArgumentOutOfRangeException`, and rent scratch arrays from `ArrayPool<byte>.Shared`.

### `[-] AP-04`: Sync-Over-Async `Dispose()`, Needless Finalizers & Captive Disposables
- **What It Looks Like**: Blocking on `.GetAwaiter().GetResult()` inside `Dispose()`, adding `~MyClass()` to managed-only `sealed` classes, or injecting Scoped `IDisposable` services into Singletons.
- **Why Bad**: Causes thread-pool deadlocks, delays GC reclamation by 1--2 generations, and disposes shared state prematurely.
- **Replace With**: `IAsyncDisposable` + `await using` + `CreateAsyncScope()`, no finalizer on managed `sealed` types, and strict DI lifetime validation (`ValidateScopes = true`).

### `[-] AP-05`: `ToString()` Returning `null`, `null!` Suppressions & `extension` P/Invokes
- **What It Looks Like**: Returning `null` from `ToString()`, passing `null!` suppressions (`CsWin32 @ 8475a46`, `Generator.Extern.cs` L275, `templates/PCSTR.cs` L39, `templates/PCWSTR.cs` L39), or placing `[LibraryImport]` inside a C# 14 `extension(...)` block.
- **Why Bad**: Breaks non-null `ToString()` logging contracts, hides null dereferences, and fails source-gen emission.
- **Replace With**: Return `string.Empty` (or `ReadOnlySpan<char>.Empty` via `AsSpan()`), replace `null!` with explicit guards/`Result<T, E>`, and declare `[LibraryImport]` inside `internal static partial class`.

---

## 5. Production Hardening & Review Checklist

- `[ ]` Interop assemblies targeting `.NET 8--10` declare `[assembly: DisableRuntimeMarshalling]`.
- `[ ]` Every `[LibraryImport]` carries `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` and explicit `StringMarshalling`.
- `[ ]` Every OS handle subclasses `SafeHandle`; `DangerousAddRef` is strictly paired with `DangerousRelease` in `try/finally`.
- `[ ]` Every `[UnmanagedCallersOnly]` body wraps managed execution in `try/catch` and uses `Interlocked` / `System.Threading.Lock`.
- `[ ]` FFI entry points validate non-null pointers + explicit lengths via `ReadOnlySpan<byte>` (zero unchecked `new string(sbyte*)`).
- `[ ]` `IAsyncDisposable` types use `await using` / `CreateAsyncScope()` and pass `VSTHRD112` / `VSTHRD113`.
- `[ ]` Zero unflagged `null!`, `default!`, `!.`, or `ToString()` returning `null`.
- `[ ]` P/Invoke wrappers, marshallers, and `SafeHandle` subclasses default to `internal sealed` / `internal static partial`.

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md)
- `INV-015` (`README.md`)
- `INV-015/01` (`01-native-interop-unsafe-and-disposable-lifetimes.md`)
