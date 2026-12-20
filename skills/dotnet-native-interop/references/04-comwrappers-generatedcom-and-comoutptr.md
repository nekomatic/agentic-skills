# Modern COM: `ComWrappers`, `[GeneratedComClass]` & `[ComOutPtr]`

## Context

Legacy `[ComImport]` and `Marshal.GetIUnknownForObject` rely on runtime COM stubs incompatible with Native AOT and aggressive trimming. `microsoft/CsWin32` (`main @ 8475a46`, MIT, `templates/ComOrWinRTObjectMarshaller.cs`, `ComHelpers.cs`, `ComOutPtr.cs`, & ) models the modern `.NET 8--10` source-generated COM stack.

## 1. `[GeneratedComInterface]` & `[GeneratedComClass]`

Define COM interfaces with `[GeneratedComInterface]` + `[Guid]`, and mark managed implementations `internal sealed partial` with `[GeneratedComClass]`.

```csharp
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComInterface]
[Guid("2B88C71D-4F2A-4D1F-9B0A-000000000001")]
internal partial interface IProgressSink
{
    int Report(int percentComplete);
}

[GeneratedComClass]
internal sealed partial class ConsoleProgressSink : IProgressSink
{
    public int Report(int percentComplete) =>
        percentComplete is >= 0 and <= 100 ? 0 : unchecked((int)0x80070057); // E_INVALIDARG
}
```

## 2. Error-Safe `[ComOutPtr]` Release-on-Error

When querying an out-pointer interface manually over `ComWrappers`, **always** release both any stray non-zero `requested` pointer on failure (`hr < 0`) and the temporary identity pointer inside `finally`.

```csharp
using System.Runtime.InteropServices;

internal static unsafe class ComOutPtrHelper
{
    internal static int QueryInterfaceSafe(
        nint unknownPtr,
        ref readonly Guid iid,
        out nint resultPtr)
    {
        resultPtr = 0;
        if (unknownPtr == 0)
            return unchecked((int)0x80004003); // E_POINTER

        nint temp = 0;
        try
        {
            int hr = Marshal.QueryInterface(unknownPtr, in iid, out temp);
            if (hr < 0)
            {
                if (temp != 0)
                {
                    Marshal.Release(temp);
                    temp = 0;
                }
                return hr;
            }

            resultPtr = temp;
            temp = 0; // Ownership transferred cleanly to caller
            return 0;
        }
        finally
        {
            if (temp != 0)
                Marshal.Release(temp);
        }
    }
}
```

## Checklist

- `[+]` Use `[GeneratedComInterface]` + `[GeneratedComClass]` (`.NET 8+`) instead of `[ComImport]` for AOT/trim compatibility.
- `[+]` Return `HRESULT` codes (`COR_E_OBJECTDISPOSED`, `E_INVALIDARG`) across COM ABI boundaries instead of letting managed exceptions escape.
- `[+]` Transfer ownership out of `finally` (`temp = 0;`) only after `hr >= 0` succeeds.
- `[-]` Do not call `Marshal.GetIUnknownForObject` inside trimmed or Native AOT apps.
