# `[UnsafeAccessor]` (`.NET 8+`) & C# 14 `LibraryImport` Limits

## Context

When high-performance libraries or serializers need access to a non-public constructor, method, or field without reflection overhead, `.NET 8+` provides `[UnsafeAccessor]` (fully trim- and Native AOT-safe). Meanwhile, `microsoft/CsWin32` (`main @ 8475a46`, MIT, `Generator.cs` L1505, L1516) flags an important C# 14 interop boundary: `[LibraryImport]` cannot be declared inside C# 14 `extension(...)` blocks.

## 1. Zero-Reflection `[UnsafeAccessor]` Examples (`.NET 8+`)

Use `UnsafeAccessorKind.Method`, `Field`, or `Constructor` inside an `internal static` helper. The CLR JITs the call directly with zero `FieldInfo`/`MethodInfo` allocation and zero dynamic reflection metadata.

```csharp
using System.Runtime.CompilerServices;

internal sealed class InternalCounter
{
    private int _count = 1;
    private int AddInternal(int delta) => _count += delta;
}

internal static class CounterAccessors
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_count")]
    internal static extern ref int GetCountField(InternalCounter target);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AddInternal")]
    internal static extern int CallAddInternal(InternalCounter target, int delta);
}
```

> **Maintenance guard**: Because `[UnsafeAccessor]` binds by string member name to private implementation details, restrict it strictly to tightly coupled internal adapters or pinned runtime versions with unit tests verifying the member still exists.

## 2. C# 14 `extension(...)` Block Limit with `[LibraryImport]`

In `.NET 10` / C# 14, `[LibraryImport]` source generators **cannot** emit P/Invoke implementations inside C# 14 `extension(...)` blocks. Keep all `[LibraryImport]` declarations inside traditional `internal static partial class` containers and expose clean wrapper methods separately if desired.

```csharp
using System.Runtime.InteropServices;

// [+] GOOD: LibraryImport stays in a standard internal static partial class
internal static partial class NativeTime
{
    [LibraryImport("kernel32.dll", EntryPoint = "GetTickCount64")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial ulong GetTickCount64();
}

// Optional C# 14 ergonomic facade delegates to NativeTime:
internal static class TimeExtensions
{
    internal static ulong ElapsedMs() => NativeTime.GetTickCount64();
}
```

## Checklist

- `[+]` Prefer `[UnsafeAccessor]` over `typeof(T).GetField(..., BindingFlags.NonPublic)` in hot paths and Native AOT builds.
- `[+]` Always pair `[UnsafeAccessor]` with targeted unit tests (renaming the private field fails at runtime with `MissingFieldException`).
- `[+]` Keep `[LibraryImport]` methods strictly inside `internal static partial class` types, never inside C# 14 `extension(...)` blocks.
- `[-]` Do not use `[UnsafeAccessor]` to mutate `readonly` fields or break third-party library security invariants.
