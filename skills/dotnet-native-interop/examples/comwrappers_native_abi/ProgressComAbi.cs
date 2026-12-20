using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

[assembly: DisableRuntimeMarshalling]

namespace Example.ComAbi;

[GeneratedComInterface]
[Guid("7F34C201-92A1-4B8E-B0F5-000000000101")]
internal partial interface IProgressObserver
{
    int OnProgress(int percentComplete);
}

[GeneratedComClass]
internal sealed partial class BoundedProgressObserver(Action<int> sink) : IProgressObserver
{
    private const int SOk = 0;
    private const int EInvalidArg = unchecked((int)0x80070057);
    private const int EFail = unchecked((int)0x80004005);

    public int OnProgress(int percentComplete)
    {
        if (percentComplete is < 0 or > 100)
        {
            return EInvalidArg;
        }

        try
        {
            sink(percentComplete);
            return SOk;
        }
        catch
        {
            return EFail;
        }
    }
}

internal static class ComQueryGuard
{
    private const int EPointer = unchecked((int)0x80004003);

    internal static int TryQueryInterface(
        nint unknownPtr,
        ref readonly Guid interfaceId,
        out nint resultPtr)
    {
        resultPtr = nint.Zero;
        if (unknownPtr == nint.Zero)
        {
            return EPointer;
        }

        nint temp = nint.Zero;
        try
        {
            int hr = Marshal.QueryInterface(unknownPtr, in interfaceId, out temp);
            if (hr < 0)
            {
                if (temp != nint.Zero)
                {
                    Marshal.Release(temp);
                    temp = nint.Zero;
                }

                return hr;
            }

            resultPtr = temp;
            temp = nint.Zero;
            return 0;
        }
        finally
        {
            if (temp != nint.Zero)
            {
                Marshal.Release(temp);
            }
        }
    }
}
