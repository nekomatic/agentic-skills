# Interop Architecture Trade-Offs & Delivery Pipeline (.NET 8--10)

## Contents

- [1. Interop Mechanism Selection Matrix](#1-interop-mechanism-selection-matrix)
- [2. Six-Phase Delivery Pipeline](#2-six-phase-delivery-pipeline)
- [3. Architecture Decision Record (ADR) Template](#3-architecture-decision-record-adr-template)
- [4. Mandatory Red-Flag Rejections](#4-mandatory-red-flag-rejections)

## 1. Interop Mechanism Selection Matrix

| Mechanism | Apply When | Avoid When | Native AOT | Key Watch-Out |
| --- | --- | --- | --- | --- |
| `[LibraryImport]` + `DefaultDllImportSearchPaths` | Calling C/C++/Rust shared libraries on `.NET 8--10` | Pure `.NET Framework` target (use `#if NETFRAMEWORK` fallback) | `[+]` Full | Pair with `DisableRuntimeMarshalling` and explicit `StringMarshalling` |
| `CsWin32` (`allowMarshaling: false`) | Official Win32 API calls generated from `NativeMethods.txt` | Cross-platform Linux/macOS libraries | `[+]` Full | Resolve all `PInvoke015`--`PInvoke018` analyzer errors |
| `ComWrappers` / `[GeneratedComClass]` | Replacing `[ComImport]` for Windows COM / plugin ABIs | Simple managed-only interfaces | `[+]` Full | Release `[ComOutPtr]` pointers on `hr < 0` error paths |
| `DNNE` / `[UnmanagedCallersOnly]` | Exporting `.NET` C-ABI entry points to C/C++/Rust hosts | Managed-to-managed calls | `[+]` Full | Catch all exceptions; return explicit status codes |
| `[UnsafeAccessor]` | Accessing specific private members on hot paths | Fragile external internals without contract tests | `[+]` Full | Do not place `[LibraryImport]` in C# 14 `extension(...)` blocks |

## 2. Six-Phase Delivery Pipeline

### Phase 1 -- Frame
- Confirm target TFMs strictly within `net8.0`, `net9.0`, `net10.0`.
- Record OS and CPU matrix (`x64`, `Arm64`, Windows/Linux/macOS).
- Select interop mechanism and Native AOT requirement.

### Phase 2 -- Safety & Ownership Design (**GATE-1**)
- Approve introduction of `unsafe`, `[UnmanagedCallersOnly]`, `ComWrappers`, or
  `[SkipLocalsInit]`.
- Enable `[assembly: DisableRuntimeMarshalling]` where all signatures are
  blittable or custom-marshalled.
- Assign a `SafeHandle` subclass to every OS handle; map disposal semantics
  (`IDisposable` vs `IAsyncDisposable`).

### Phase 3 -- Build Bindings & Wrappers
- Place `[LibraryImport]` inside `internal static partial class` with
  `DefaultDllImportSearchPaths(DllImportSearchPath.System32)` and explicit
  `StringMarshalling.Utf16` or `Utf8`.
- Expose managed APIs using `ReadOnlySpan<T>`, `Span<T>`, and rented
  `ArrayPool<byte>.Shared` buffers.
- Keep `GCHandle` allocations single-owner with deterministic `Free()`.

### Phase 4 -- Bounds & Lifetime Audit (**GATE-2**)
- Verify zero unbounded `new string(sbyte*)` or `Marshal.PtrToStringAnsi(ptr)`.
- Verify every `[UnmanagedCallersOnly]` and `[GeneratedComClass]` method catches
  all exceptions and uses `Interlocked` for shared counters.
- Verify `DangerousAddRef` / `DangerousRelease` pairing in `try/finally`.
- Confirm `CsWin32` analyzers `PInvoke015`--`PInvoke018` pass cleanly.

### Phase 5 -- Hygiene, Tests & Benchmarks
- Zero unflagged `null!`, `default!`, or `!.` operators.
- Immutable DTOs (`sealed record`, `readonly record struct`) across wrapper
  boundaries.
- `internal sealed` defaults; `public` reserved strictly for exported ABI/SDK
  contracts.
- Back custom SIMD or `[SkipLocalsInit]` claims with `BenchmarkDotNet` deltas
  and portable scalar fallbacks.

### Phase 6 -- Ship (**GATE-3**)
- Confirm ABI header parity (struct packing, field offsets, `CallConvs`).
- Confirm rollback path and symbol package availability.
- Complete independent read-only Pass 2 audit.

## 3. Architecture Decision Record (ADR) Template

```markdown
# ADR: <Interop Boundary Name>

- **Status**: Proposed | Accepted | Superseded
- **Target TFMs**: net8.0 | net9.0 | net10.0
- **OS / Arch Matrix**: Windows x64/Arm64 | Linux x64/Arm64 | macOS Arm64
- **Native AOT Required**: Yes | No
- **Chosen Mechanism**: LibraryImport | CsWin32 | ComWrappers | UnmanagedCallersOnly | UnsafeAccessor

## Context & ABI Contract
- Native library / header version and license:
- Calling convention (`Cdecl` / `Stdcall`) and struct packing:
- Buffer ownership (caller-allocated vs callee-allocated + free function):

## Safety & Lifetime Plan
- `SafeHandle` wrapper(s):
- Error boundary (`GetLastPInvokeError` / `HRESULT` / status code):
- `DisableRuntimeMarshalling` enabled: Yes | No (justify)
- Exception containment verified: Yes | No

## Alternatives Considered & Trade-Offs
- Option A:
- Option B:

## Consequences & Verification
- Analyzer/gate checks (`PInvoke015-018`, `IL2026`, `IL3050`, `SYS001-008`):
- Test plan (bounds, invalid args, error-path handle release, shutdown):
```

## 4. Mandatory Red-Flag Rejections

- `[-]` Unbounded `new string(sbyte*)` or missing `DefaultDllImportSearchPaths`.
- `[-]` Uncaught managed exception inside `[UnmanagedCallersOnly]`.
- `[-]` Non-atomic `counter++` inside native callbacks.
- `[-]` Unbalanced `DangerousAddRef` or raw `IntPtr` stored in static fields.
- `[-]` `Random.Shared` used for nonces, keys, or session tokens.
- `[-]` Culture-blind `.ToLower()`/`.ToUpper()` on protocol identifiers.
