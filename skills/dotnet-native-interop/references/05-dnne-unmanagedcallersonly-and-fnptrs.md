# `DNNE`, `[UnmanagedCallersOnly]` & Function Pointers

## Context

`AaronRobinsonMSFT/DNNE` (`master @ 96ad049`, MIT) generates native C/Rust export shims over managed `[UnmanagedCallersOnly]` methods, eliminating managed-to-unmanaged delegate marshalling thunks (`test/ExportingAssembly/FunctionPointerExports.cs` L24--L53).

## 1. Zero-Thunk Exported Entry Point (`try/catch` Boundary Mandatory)

An uncaught managed exception crossing `[UnmanagedCallersOnly]` **immediately terminates the host process**. Always catch all exceptions, return explicit integer error codes, and accept explicit `(byte* ptr, int length)` bounds rather than null-terminated `sbyte*` pointers.

```csharp
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Public class strictly because exported native DLL entry points form the public C ABI:
public static unsafe class NativeExports
{
    private const int Ok = 0;
    private const int ErrInvalidArg = -1;
    private const int ErrInternal = -2;

    [UnmanagedCallersOnly(
        EntryPoint = "compute_checksum_v1",
        CallConvs = [typeof(CallConvCdecl)])]
    public static int ComputeChecksum(byte* data, int length, uint* outChecksum)
    {
        if (data is null || outChecksum is null || length < 0)
            return ErrInvalidArg;

        try
        {
            ReadOnlySpan<byte> span = new(data, length);
            uint sum = 0;
            foreach (byte b in span)
                sum = unchecked(sum * 31u + b);

            *outChecksum = sum;
            return Ok;
        }
        catch
        {
            return ErrInternal;
        }
    }
}
```

## 2. Accepting Native Function Pointers (`delegate* unmanaged[Stdcall]`)

Replace `Marshal.GetDelegateForFunctionPointer` with C# `delegate* unmanaged[...]` to eliminate thunk allocations and keep calls trim/AOT safe.

```csharp
internal static unsafe class CallbackDispatcher
{
    internal static int InvokeTwice(
        delegate* unmanaged[Stdcall]<int, int, void> callback,
        int first,
        int second)
    {
        if (callback is null)
            return -1;

        callback(first, second);
        callback(second, first);
        return 0;
    }
}
```

## Checklist

- `[+]` Always specify explicit `CallConvs` (`CallConvCdecl` or `CallConvStdcall`) matching the native C/Rust header.
- `[+]` Always wrap `[UnmanagedCallersOnly]` bodies in `try/catch` returning numeric status codes.
- `[+]` Always pass explicit `(byte* ptr, int length)` bounds and guard against `null` / negative lengths.
- `[-]` Never pass non-blittable types (`string`, `bool`, managed classes) in `[UnmanagedCallersOnly]` signatures.
