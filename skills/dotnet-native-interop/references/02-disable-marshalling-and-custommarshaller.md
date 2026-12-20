# `DisableRuntimeMarshalling` & Source-Generated `[CustomMarshaller]`

## Context

`[assembly: DisableRuntimeMarshalling]` (`microsoft/CsWin32`, `main @ 8475a46`, MIT, `CsWin32GeneratorTestsBase.cs` L198--L209, & `Generator.CustomMarshaller.cs` L8--L99) disables the CLR's built-in runtime marshaller at the assembly level, guaranteeing zero hidden marshalling stubs and strict blittable/source-gen enforcement.

## 1. Assembly-Level Enforcement

Add once in `AssemblyInfo.cs` (or guarded by `#if NET8_0_OR_GREATER` when multi-targeting legacy `.NET Framework`).

```csharp
using System.Runtime.CompilerServices;

#if NET8_0_OR_GREATER
[assembly: DisableRuntimeMarshalling]
#endif
```

## 2. Stateless `[CustomMarshaller]` for Value Types & Enums

Write stateless `internal static` custom marshallers tagged with `[CustomMarshaller]` so zero boxing or heap allocation occurs across managed-to-unmanaged transitions.

```csharp
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

internal enum StatusCode : uint { Ok = 0, InvalidArg = 1, NotFound = 2 }

[CustomMarshaller(typeof(StatusCode), MarshalMode.Default, typeof(StatusCodeMarshaller))]
internal static class StatusCodeMarshaller
{
    internal static uint ConvertToUnmanaged(StatusCode managed) => (uint)managed;
    internal static StatusCode ConvertToManaged(uint unmanaged) => (StatusCode)unmanaged;
}
```

## 3. Zero-Copy Input Span Marshaller (`MarshalMode.ManagedToUnmanagedIn`)

Use a `ref struct` stack marshaller implementing `FromManaged` / `GetPinnableReference` / `ToUnmanaged` / `Free` to pass caller-owned `ReadOnlySpan<byte>` buffers to native APIs with zero heap copy.

```csharp
using System.Runtime.InteropServices.Marshalling;

[CustomMarshaller(typeof(ReadOnlySpan<byte>), MarshalMode.ManagedToUnmanagedIn, typeof(ReadOnlyByteSpanMarshaller))]
internal static unsafe class ReadOnlyByteSpanMarshaller
{
    internal ref struct ManagedToUnmanagedIn
    {
        private ReadOnlySpan<byte> _span;

        public void FromManaged(ReadOnlySpan<byte> managed) => _span = managed;
        public readonly ReadOnlySpan<byte> GetPinnableReference() => _span;
        public readonly byte* ToUnmanaged() => (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(
            ref System.Runtime.InteropServices.MemoryMarshal.GetReference(_span));
        public readonly void Free() { }
    }
}
```

## Checklist

- `[+]` Enable `[assembly: DisableRuntimeMarshalling]` in dedicated `.NET 8--10` interop assemblies so non-blittable accidents fail at compile time.
- `[+]` Keep custom marshallers `internal static` with empty `Free` when no unmanaged memory is allocated.
- `[+]` Return `StatusCode` / typed error enums instead of raw magic integers.
- `[-]` Do not pass managed `class` references or `bool` (non-blittable!) directly across `DisableRuntimeMarshalling` boundaries without explicit marshallers or `byte`/`int`.
