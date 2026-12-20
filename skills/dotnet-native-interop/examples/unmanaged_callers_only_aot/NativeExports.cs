using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DisableRuntimeMarshalling]

namespace Example.NativeExports;

// Public strictly because exported native DLL entry points form the C ABI surface.
public static unsafe class NativeExports
{
    private const int StatusOk = 0;
    private const int StatusInvalidArgument = -1;
    private const int StatusInternalError = -2;
    private const int MaxPayloadBytes = 1024 * 1024;

    private static int _nextSessionId;

    [UnmanagedCallersOnly(
        EntryPoint = "example_create_session_v1",
        CallConvs = [typeof(CallConvCdecl)])]
    public static int CreateSession(nint* outSessionHandle)
    {
        if (outSessionHandle is null)
        {
            return StatusInvalidArgument;
        }

        try
        {
            int id = Interlocked.Increment(ref _nextSessionId);
            var state = new SessionState(id);
            GCHandle handle = GCHandle.Alloc(state, GCHandleType.Normal);
            *outSessionHandle = GCHandle.ToIntPtr(handle);
            return StatusOk;
        }
        catch
        {
            *outSessionHandle = nint.Zero;
            return StatusInternalError;
        }
    }

    [UnmanagedCallersOnly(
        EntryPoint = "example_hash_utf8_v1",
        CallConvs = [typeof(CallConvCdecl)])]
    public static int HashUtf8(nint sessionHandle, byte* data, int length, uint* outHash)
    {
        if (sessionHandle == nint.Zero || data is null || outHash is null || length < 0 || length > MaxPayloadBytes)
        {
            return StatusInvalidArgument;
        }

        try
        {
            GCHandle handle = GCHandle.FromIntPtr(sessionHandle);
            if (!handle.IsAllocated || handle.Target is not SessionState state)
            {
                return StatusInvalidArgument;
            }

            ReadOnlySpan<byte> payload = new(data, length);
            uint hash = (uint)state.SessionId;
            foreach (byte b in payload)
            {
                hash = unchecked((hash * 16777619u) ^ b);
            }

            *outHash = hash;
            return StatusOk;
        }
        catch
        {
            return StatusInternalError;
        }
    }

    [UnmanagedCallersOnly(
        EntryPoint = "example_destroy_session_v1",
        CallConvs = [typeof(CallConvCdecl)])]
    public static int DestroySession(nint sessionHandle)
    {
        if (sessionHandle == nint.Zero)
        {
            return StatusInvalidArgument;
        }

        try
        {
            GCHandle handle = GCHandle.FromIntPtr(sessionHandle);
            if (handle.IsAllocated)
            {
                handle.Free();
            }

            return StatusOk;
        }
        catch
        {
            return StatusInternalError;
        }
    }

    private sealed record SessionState(int SessionId);
}
