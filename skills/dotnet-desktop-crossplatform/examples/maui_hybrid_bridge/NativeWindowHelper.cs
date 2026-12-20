#if WINDOWS
using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;
using Microsoft.Win32.SafeHandles;
using WinRT.Interop;
#endif

namespace CrossPlatformDesktop.MauiHybrid;

#if WINDOWS
internal static class NativeWindowHelper
{
    internal static bool TryGetHwnd(Window window, out nint hwnd)
    {
        if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
        {
            hwnd = WindowNative.GetWindowHandle(nativeWindow);
            return hwnd != 0;
        }

        hwnd = 0;
        return false;
    }
}

internal sealed partial class SafeIconHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    internal SafeIconHandle() : base(ownsHandle: true) { }

    protected override bool ReleaseHandle() => DestroyIcon(handle);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint hIcon);
}
#else
internal static class NativeWindowHelper
{
    internal static bool TryGetHwnd(object window, out nint hwnd)
    {
        _ = window;
        hwnd = 0;
        return false;
    }
}
#endif
