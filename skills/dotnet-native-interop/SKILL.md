---
name: dotnet-native-interop
description: >-
  Design, implement, harden, and diagnose .NET 8 to .NET 10 native interop,
  source-generated P/Invoke, Win32 bindings, trim-safe COM wrappers, reverse
  P/Invoke C-ABI exports, resource ownership, and isolated storage. USE FOR:
  LibraryImport with DefaultDllImportSearchPaths, DisableRuntimeMarshalling,
  CustomMarshaller, CsWin32 PCSTR/PCWSTR and PInvoke015-018 checks, ComWrappers,
  GeneratedComClass, UnmanagedCallersOnly and DNNE exports, MemoryMarshal,
  GCHandle pinning, SafeHandle, IAsyncDisposable, UnsafeAccessor, and
  IsolatedStorageFile migration. DO NOT USE FOR: CLI apps or NuGet packaging,
  ASP.NET Core middleware, document or image processing, game engines, or
  standalone read-only PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12/13/14). Passive engineering skill; no build or native binary execution required."
metadata:
  style: tech
---

# Native Interop, Resource Lifetimes & Isolated Storage (.NET 8--10)

This collective skill consolidates source-generated P/Invoke, Windows/COM
interop, Native AOT reverse exports, low-level pinning and `MemoryMarshal`,
`SafeHandle` and `IAsyncDisposable` lifetime discipline, `UnsafeAccessor`, and
`IsolatedStorageFile` guidance for `.NET 8`, `.NET 9`, and `.NET 10`.

## Version & API Boundary

- **Target frameworks**: Target `net8.0`, `net9.0`, and `net10.0` exclusively
  (`C# 12`, `13`, `14`). Exclude post-`.NET 10` previews and TFMs.
- **Native AOT & trimming readiness**: Pair `[LibraryImport]` (`.NET 7+`),
  `[assembly: DisableRuntimeMarshalling]`, `[GeneratedComInterface]` /
  `[GeneratedComClass]` (`.NET 8+`), `[UnmanagedCallersOnly]`, and
  `[UnsafeAccessor]` (`.NET 8+`) to eliminate runtime IL marshalling stubs and
  reflection thunks.
- **Deprecated / legacy boundaries**:
  - Replace `[DllImport]` with `[LibraryImport]` on `.NET 8--10`-only projects;
    keep `[DllImport]` only behind `#if NETFRAMEWORK` multi-target guards.
  - Replace `[ComImport]` and `Marshal.GetIUnknownForObject` with `ComWrappers`
    source-generated COM in trimmed or AOT applications.
  - Treat `System.IO.IsolatedStorage` as a Windows-focused legacy API; prefer
    `Environment.SpecialFolder.ApplicationData` for new cross-platform apps.
- **Static-only verification**: Never compile, execute, or load untrusted native
  DLLs during code inspection or design reviews.

## How to Use This Skill

1. Confirm target TFMs (`net8.0` / `net9.0` / `net10.0`), target OS/CPU
   architecture (`x64`/`Arm64`), and whether Native AOT is enabled.
2. Read the **Mental Model** invariants below before writing unsafe code,
   `SafeHandle` wrappers, or native export shims.
3. Open only the single most specific file from the **Capability Index**; add a
   companion reference only when crossing concerns (for example COM +
   `SafeHandle`, or reverse P/Invoke + `GCHandle`).
4. For end-to-end wiring shapes (attributes, bounds checks, disposal), open the
   matching folder under [examples/README.md](examples/README.md).
5. Walk the **Pre-Flight Checklist** before declaring interop work complete.

Do not invent Win32 entry points, marshaller signatures, COM GUIDs, or native
calling conventions. Verify against Windows metadata (`CsWin32`), official
vendor headers, or platform SDK documentation before emitting bindings.

## Mental Model -- Six Invariants

These six invariants explain the vast majority of native interop crashes,
memory leaks, and Native AOT failures.

1. **Compile-time marshalling replaces runtime stubs.** `[LibraryImport]` with
   `[assembly: DisableRuntimeMarshalling]` shifts ABI verification to build time
   and guarantees zero hidden runtime marshalling allocations or AOT surprises.
2. **Search paths and explicit encodings are security contracts.** Always pair
   Windows system imports with `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]`
   and explicit `StringMarshalling.Utf16` or `Utf8` to block working-directory
   DLL hijacking and lossy ANSI truncation.
3. **Every native pointer carries explicit bounds.** Pass `(byte* ptr, int length)`
   across FFI boundaries, validate `null` and negative/excess lengths before
   constructing `ReadOnlySpan<byte>`, and never call unbounded
   `new string(sbyte*)` or `Marshal.PtrToStringAnsi(ptr)`.
4. **No managed exception may cross an unmanaged boundary.** Wrap every
   `[UnmanagedCallersOnly]` and `[GeneratedComClass]` method body in `try/catch`,
   returning explicit integer error codes or `HRESULT` values. An uncaught
   exception terminates the host process immediately.
5. **Ownership lives in `SafeHandle` and scoped leases.** Never store raw
   `IntPtr` handles in fields or statics. Wrap OS handles in
   `SafeHandleZeroOrMinusOneIsInvalid`, pair `DangerousAddRef` with
   `DangerousRelease` inside `try/finally`, and seal managed disposables
   without needless finalizers.
6. **Pinning is minimal and deterministic.** Prefer `MemoryMarshal`,
   `ReadOnlySpan<T>`, and rented `ArrayPool<byte>.Shared` buffers over long-lived
   `GCHandle` allocations. When passing managed state through C user-data
   pointers, document allocation/free ownership and prefer weak handles when
   lifetime is host-owned.

## Capability Index

Start with the single reference matching your task:

- **Source-Gen P/Invoke & Win32 Bindings (`01`--`03`)**
  - [01-libraryimport-and-dll-search-paths.md](references/01-libraryimport-and-dll-search-paths.md):
    `[LibraryImport]`, `[DefaultDllImportSearchPaths(System32)]`,
    `StringMarshalling.Utf16`, `Marshal.GetLastPInvokeError`.
  - [02-disable-marshalling-and-custommarshaller.md](references/02-disable-marshalling-and-custommarshaller.md):
    `[assembly: DisableRuntimeMarshalling]`, `[CustomMarshaller]`, `MarshalMode`,
    blittable enforcement.
  - [03-cswin32-pcstr-and-safehandle-analyzers.md](references/03-cswin32-pcstr-and-safehandle-analyzers.md):
    `CsWin32` zero-copy `PCSTR`/`PCWSTR`, `AsSpan`, `PInvoke015`--`PInvoke018`
    lease rules, `NativeMethods.json`.
- **COM, Reverse P/Invoke & Internals (`04`--`07`)**
  - [04-comwrappers-generatedcom-and-comoutptr.md](references/04-comwrappers-generatedcom-and-comoutptr.md):
    `ComWrappers`, `[GeneratedComInterface]`, `[GeneratedComClass]`,
    release-on-error `[ComOutPtr]` handling.
  - [05-dnne-unmanagedcallersonly-and-fnptrs.md](references/05-dnne-unmanagedcallersonly-and-fnptrs.md):
    `DNNE`, `[UnmanagedCallersOnly]`, explicit `CallConvs`,
    `delegate* unmanaged[...]`, error-code boundaries.
  - [06-unsafeaccessor-and-csharp14-limits.md](references/06-unsafeaccessor-and-csharp14-limits.md):
    `[UnsafeAccessor]` zero-reflection member access and C# 14 `extension`
    block limits with `[LibraryImport]`.
  - [07-antipatterns-raw-pointers-and-diffs.md](references/07-antipatterns-raw-pointers-and-diffs.md):
    Bad-to-Good diffs for `new string(sbyte*)`, non-atomic counters,
    `PCSTR.ToString` null returns, and `null!` abuse.
- **Pinning, Ownership & Legacy Sandboxed I/O (`08`--`10`)**
  - [08-memorymarshal-gchandle-and-pinning.md](references/08-memorymarshal-gchandle-and-pinning.md):
    `MemoryMarshal.Cast` / `GetReference` / null-terminated spans, `fixed`
    discipline, `GCHandle` lifecycle, and `ArrayPool<byte>` scratch buffers.
  - [09-idisposable-iasyncdisposable-and-safehandle.md](references/09-idisposable-iasyncdisposable-and-safehandle.md):
    `IDisposable`, `IAsyncDisposable`, `SafeHandle` ownership matrix,
    `AsyncLazy<T>`, `VSTHRD112`/`VSTHRD113`, and DI async scopes.
  - [10-isolated-storage-and-sandbox-io.md](references/10-isolated-storage-and-sandbox-io.md):
    `IsolatedStorageFile` scopes, quota checks, JSON settings store, path
    sanitization, and migration to `SpecialFolder.ApplicationData`.
- **Architecture, Pipeline & Style (`11`--`12`)**
  - [11-architecture-tradeoffs-and-pipeline.md](references/11-architecture-tradeoffs-and-pipeline.md):
    Interop selection matrix, ADR decision record template, six-phase delivery
    pipeline with approval gates, and red-flag rejections.
  - [12-style-rules-and-diagnostics.md](references/12-style-rules-and-diagnostics.md):
    RFC 2119 style rules, concurrency/SIMD/BCL hygiene defaults, and compiler
    diagnostic quick reference (`PInvoke015`--`018`, `IL2026`, `IL3050`).

## Common Task Playbooks

| Task | References to Open | Matching Example |
| --- | --- | --- |
| Call a Win32 or C library safely | `01`, `02`, `09` | `examples/libraryimport_safehandle/` |
| Generate Win32 bindings with `CsWin32` | `03`, `09`, `12` | `examples/libraryimport_safehandle/` |
| Expose managed C-ABI exports via `DNNE` | `05`, `08`, `07` | `examples/unmanaged_callers_only_aot/` |
| Replace `[ComImport]` with AOT-safe COM | `04`, `09`, `11` | `examples/comwrappers_native_abi/` |
| Pass managed structs/callbacks across FFI | `08`, `02`, `05` | `examples/unmanaged_callers_only_aot/` |
| Access non-public members without reflection | `06`, `11` | -- |
| Migrate or harden `IsolatedStorageFile` | `10`, `09` | -- |
| Run an interop architecture ADR gate | `11`, `12` | -- |

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (no post-`.NET 10` previews).
- [ ] `[assembly: DisableRuntimeMarshalling]` is enabled on pure `.NET 8--10` interop assemblies.
- [ ] Every `[LibraryImport]` sits in an `internal static partial class` (never inside C# 14 `extension(...)` blocks), sets explicit `StringMarshalling`, and specifies `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` on Windows system DLLs.
- [ ] Zero unbounded `new string(sbyte*)` or `Marshal.PtrToStringAnsi(ptr)` reads; all native string views accept explicit byte/char length bounds.
- [ ] Every `[UnmanagedCallersOnly]` and `[GeneratedComClass]` entry point wraps its body in `try/catch` returning explicit status/`HRESULT` codes and uses `Interlocked` for shared counters.
- [ ] Every OS handle is owned by a `SafeHandle` subclass (`IsInvalid` + `ReleaseHandle`); `DangerousAddRef` is paired with `DangerousRelease` inside `try/finally`.
- [ ] `GCHandle.Alloc` calls are paired with deterministic `Free()` inside `Dispose`/`finally`, avoiding long-lived pinned handles on the LOH/GC heap.
- [ ] Sealed managed resource owners implement `Dispose()` directly without finalizers; async owners implement `IAsyncDisposable` with zero `.GetAwaiter().GetResult()`.
- [ ] `CsWin32` analyzers `PInvoke015`--`PInvoke018` pass with zero warnings or suppressions.
- [ ] Custom `ToString()` overrides on pointer wrappers return `string.Empty` (never `null`).
- [ ] Zero unflagged `null!`, `default!`, or `!.` operators across wrappers, marshallers, and examples.
- [ ] `IsolatedStorageFile` paths are sanitized against traversal and never store plaintext secrets or tokens.

## Examples Index

See [examples/README.md](examples/README.md) for three standalone, original
MIT-licensed `.NET 8--10` skeletons:

- `examples/libraryimport_safehandle/` -- `[LibraryImport]` with
  `DisableRuntimeMarshalling`, `DefaultDllImportSearchPaths`, bounded UTF-16
  output buffer, `SafeHandle` wrapper, and `Marshal.GetLastPInvokeError`.
- `examples/unmanaged_callers_only_aot/` -- `[UnmanagedCallersOnly]` C-ABI
  exports with `try/catch`, `Interlocked` ID counter, bounded
  `(byte* ptr, int length)` span inspection, and `GCHandle` user-data guard.
- `examples/comwrappers_native_abi/` -- `[GeneratedComInterface]`,
  `[GeneratedComClass]`, `HRESULT` error-code boundary, and safe `QueryInterface`
  out-pointer release-on-error pattern.
