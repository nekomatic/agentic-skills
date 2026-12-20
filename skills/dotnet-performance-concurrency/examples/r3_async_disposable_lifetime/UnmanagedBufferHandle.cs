// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Example.Perf.R3Lifetimes;

internal sealed class UnmanagedBufferHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private const int MaxAllocationBytes = 1024 * 1024;
    private readonly int _byteLength;

    private UnmanagedBufferHandle() : base(ownsHandle: true) { }

    internal UnmanagedBufferHandle(int byteLength) : base(ownsHandle: true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(byteLength, MaxAllocationBytes);

        _byteLength = byteLength;
        SetHandle(Marshal.AllocHGlobal(byteLength));
    }

    internal int ByteLength => _byteLength;

    internal void WithNativeLease(Action<nint, int> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        bool refAdded = false;
        try
        {
            DangerousAddRef(ref refAdded);
            callback(DangerousGetHandle(), _byteLength);
        }
        finally
        {
            if (refAdded)
            {
                DangerousRelease();
            }
        }
    }

    protected override bool ReleaseHandle()
    {
        Marshal.FreeHGlobal(handle);
        return true;
    }
}
