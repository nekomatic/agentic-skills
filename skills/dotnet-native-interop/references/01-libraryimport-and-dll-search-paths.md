# `[LibraryImport]` & DLL Search-Order Hardening

## Context

`[LibraryImport]` (source-generated P/Invoke, `.NET 7+`) replaces runtime `[DllImport]` IL stub generation with compile-time C# code that is fully Native AOT and trimming compatible. Pattern distilled from `microsoft/CsWin32` (`main @ 8475a46`, MIT, `Generator.Extern.cs` L243--L269, `SimpleSyntaxFactory.cs` L238--L272).

## 1. Source-Generated P/Invoke with `DefaultDllImportSearchPaths`

Always declare `[LibraryImport]` methods inside an `internal static partial class`, specify `StringMarshalling.Utf16` (or `Utf8`) explicitly to prevent lossy ANSI truncation, and apply `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` on Windows system DLLs to prevent working-directory DLL hijacking.

```csharp
using System.Runtime.InteropServices;

internal static partial class NativeKernel
{
    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentProcessId")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint GetCurrentProcessId();

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW",
        SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint GetModuleHandle(string moduleName);
}
```

## 2. Explicit `SetLastError` Retrieval

When `SetLastError = true` (or when `DisableRuntimeMarshalling` forbids runtime stubs), capture the error code immediately after the call using `Marshal.GetLastPInvokeError` before any other managed call overwrites thread-local state.

```csharp
using System.Runtime.InteropServices;

internal static class ModuleLookup
{
    internal static bool TryFindModule(string moduleName, out nint handle, out int win32Error)
    {
        handle = NativeKernel.GetModuleHandle(moduleName);
        if (handle != 0)
        {
            win32Error = 0;
            return true;
        }
        win32Error = Marshal.GetLastPInvokeError();
        return false;
    }
}
```

## 3. Bad-to-Good Hardening Diff: Legacy `[DllImport]` Without Search Path

```csharp
// [-] BAD: Runtime IL stub + implicit ANSI marshalling + DLL hijack risk from CWD
// [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
// public static extern nint GetModuleHandle(string name);

// [+] GOOD: Source-gen LibraryImport + explicit Utf16 + System32 search path + internal static partial class SafeNativeKernel
{
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW",
        SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint GetModuleHandle(string name);
}
```

## Checklist

- `[+]` Use `internal static partial class` for all P/Invoke declarations.
- `[+]` Always specify `StringMarshalling.Utf16` or `StringMarshalling.Utf8` (never rely on ANSI defaults).
- `[+]` Apply `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` on Windows system libraries.
- `[-]` Do not leave `[DllImport]` in `.NET 8--10`-only projects unless explicitly multi-targeting `.NET Framework`.
