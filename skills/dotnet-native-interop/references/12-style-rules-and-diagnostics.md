# Style Rules, Hygiene Defaults & Interop Diagnostics (.NET 8--10)

## Contents

- [1. Normative RFC 2119 Style Rules](#1-normative-rfc-2119-style-rules)
- [2. Companion Concurrency, SIMD & BCL Hygiene](#2-companion-concurrency-simd--bcl-hygiene)
- [3. Compiler & Analyzer Diagnostics Quick Reference](#3-compiler--analyzer-diagnostics-quick-reference)
- [4. Final Review Checklist](#4-final-review-checklist)

## 1. Normative RFC 2119 Style Rules

- **MUST** declare `[LibraryImport]` inside `internal static partial class`
  containers, never inside C# 14 `extension(...)` blocks.
- **MUST** apply `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]`
  on Windows system library imports (or `SafeDirectories`/`AssemblyDirectory`
  for app-local native dependencies).
- **MUST** specify `StringMarshalling.Utf16` or `StringMarshalling.Utf8`
  explicitly; never rely on implicit ANSI marshalling.
- **MUST** wrap every `[UnmanagedCallersOnly]` and `[GeneratedComClass]` body
  in `try/catch` returning integer status codes or `HRESULT`s.
- **MUST** accept explicit `(byte* ptr, int length)` bounds across FFI and
  validate `ptr is not null && length >= 0` before constructing spans.
- **MUST** return `string.Empty` (never `null`) from custom pointer wrapper
  `ToString()` overrides.
- **SHOULD** apply `[assembly: DisableRuntimeMarshalling]` in `.NET 8--10`
  interop assemblies.
- **SHOULD** default helper, wrapper, and marshaller types to `internal sealed`;
  reserve `public` strictly for exported C-ABI or SDK contract surfaces.
- **SHOULD** ban unflagged `null!`, `default!`, and `!.` operators across all
  interop code and tests.
- **MAY** keep `[DllImport]` strictly behind `#if NETFRAMEWORK` when
  multi-targeting downlevel .NET Framework assemblies.

## 2. Companion Concurrency, SIMD & BCL Hygiene

Interop boundaries frequently sit next to concurrent buffers, vectorized codecs,
and caching/scheduling layers. Hold these companion invariants:

- **Signals & timers**: Pass `TaskCreationOptions.RunContinuationsAsynchronously`
  to every `TaskCompletionSource<T>`. Use `PeriodicTimer(period, timeProvider)`
  for single-consumer loops and `System.Threading.Lock` (`.NET 9+`) for short
  synchronous critical sections.
- **Ambient state**: Store strictly immutable records (`sealed record` +
  `ImmutableArray<T>`) inside `AsyncLocal<T>`.
- **Vectorization**: Prefer portable `TensorPrimitives` and `SearchValues<T>`
  before hand-written `Vector128`/`Vector256`/`Avx2`/`AdvSimd` intrinsics.
- **Strings, RNG & time**: Use `StringComparison.Ordinal` /
  `OrdinalIgnoreCase` for keys, headers, and paths (prevents Turkish-I bugs).
  Use `RandomNumberGenerator.GetBytes` / `GetItems` for tokens and nonces. Use
  `DateTimeOffset` + `TimeProvider` for UTC instants or `NodaTime` for zoned
  DST schedules.

## 3. Compiler & Analyzer Diagnostics Quick Reference

| Diagnostic | Origin | Root Cause | Remediation |
| --- | --- | --- | --- |
| `SYSLIB1054` | .NET SDK | `[DllImport]` used where `[LibraryImport]` is supported | Migrate to `[LibraryImport]` in `partial` class |
| `SYSLIB1051` | .NET SDK | Non-blittable type with `DisableRuntimeMarshalling` | Use blittable structs or `[CustomMarshaller]` |
| `PInvoke015` | `CsWin32` | Handle lease not bound in `using` scope | Capture lease with `using var lease = ...` |
| `PInvoke016` | `CsWin32` | Raw handle accessed without owner/lease | Hold handle via `SafeHandle` or lease |
| `PInvoke017` | `CsWin32` | Raw leased handle escapes `using` scope | Keep handle usage strictly inside `using` block |
| `PInvoke018` | `CsWin32` | `SafeHandle`-owned raw handle passed to native free | Let `SafeHandle.ReleaseHandle()` close it |
| `IL2026` | Trimmer | Call uses reflection/unannotated members | Replace with source-gen or annotate properly |
| `IL3050` | Native AOT | Dynamic code generation (`MakeGenericType`, emit) | Use compile-time source generation |
| `VSTHRD112` | `vs-threading` | Async disposal method missing `IAsyncDisposable` | Implement `System.IAsyncDisposable` |
| `VSTHRD113` | `vs-threading` | Check for `DisposeAsync` return handling | Await `DisposeAsync()` via `await using` |

## 4. Final Review Checklist

- `[ ]` `[LibraryImport]` + `DefaultDllImportSearchPaths` + explicit `StringMarshalling`.
- `[ ]` `[assembly: DisableRuntimeMarshalling]` active on pure `.NET 8--10` interop assemblies.
- `[ ]` `SafeHandle` wraps every OS handle; balanced `DangerousAddRef` / `DangerousRelease`.
- `[ ]` `[UnmanagedCallersOnly]` catches all exceptions and uses `Interlocked`.
- `[ ]` `MemoryMarshal` / bounded spans used over raw unbounded pointer reads.
- `[ ]` Zero unflagged `null!`, `default!`, or `!.` operators.
- `[ ]` `internal sealed` defaults; immutable DTOs; explicit `CancellationToken`.
- `[ ]` `StringComparison.Ordinal*` for identifiers; `RandomNumberGenerator` for secrets.
