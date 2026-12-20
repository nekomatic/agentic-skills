using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Example.NativeInterop;

internal sealed class SafeKernelHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    private SafeKernelHandle() : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle()
    {
        bool released = NativeKernelInterop.CloseHandle(handle);
        handle = nint.Zero;
        return released;
    }

    internal static bool TryOpenCurrentProcessQuery(
        out SafeKernelHandle? openedHandle,
        out int win32Error)
    {
        uint pid = NativeKernelInterop.GetCurrentProcessId();
        SafeKernelHandle candidate = NativeKernelInterop.OpenProcess(
            ProcessQueryLimitedInformation,
            inheritHandle: false,
            pid);

        if (candidate.IsInvalid)
        {
            win32Error = Marshal.GetLastPInvokeError();
            candidate.Dispose();
            openedHandle = null;
            return false;
        }

        openedHandle = candidate;
        win32Error = 0;
        return true;
    }
}
