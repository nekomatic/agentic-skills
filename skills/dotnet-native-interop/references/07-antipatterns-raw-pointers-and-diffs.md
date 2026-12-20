# Native Interop Anti-Patterns: Raw Pointers, Races & `null!` Diffs

## Context

Distilled directly from static-audit findings across `AaronRobinsonMSFT/DNNE` (`master @ 96ad049`, MIT), `dotMorten/WinUIEx` (`main @ 57fa4bc`, MIT, /), and `microsoft/CsWin32` (`main @ 8475a46`, MIT).

## 1. Diff: Unchecked `new string(sbyte*)` Across FFI

```csharp
// [-] BAD (DNNE StringExports.cs): no null check, no length bound, heap allocates two strings!
// [UnmanagedCallersOnly]
// public static int Compare(sbyte* a, sbyte* b) => string.CompareOrdinal(new string(a), new string(b));

// [+] GOOD: Explicit lengths + null guards + zero-copy ReadOnlySpan<byte> comparison
internal static unsafe int CompareUtf8Bounded(byte* a, int aLen, byte* b, int bLen)
{
    if (a is null || b is null || aLen < 0 || bLen < 0)
        return int.MinValue;

    return new ReadOnlySpan<byte>(a, aLen).SequenceCompareTo(new ReadOnlySpan<byte>(b, bLen));
}
```

## 2. Diff: Non-Atomic `classidcounter++` & Unprotected Subclass Callback

```csharp
// [-] BAD (WinUIEx WindowMessageMonitor.cs L30, L84-L95): race condition + uncaught crash!
// classid = classidcounter++;
// handler.Invoke(msg); // Escaping exception terminates process inside [UnmanagedCallersOnly]!

// [+] GOOD: Atomic ID + try/catch inside unmanaged callback
private static int s_classIdCounter;
internal static nuint NextId() => (nuint)Interlocked.Increment(ref s_classIdCounter);
```

## 3. Diff: Returning `null` from `ToString` & `null!` Suppressions

```csharp
// [-] BAD (CsWin32 templates/PCSTR.cs L39 & Generator.Extern.cs L275):
// public override string ToString() => Value is null ? null : ...;
// explicitInterfaceSpecifier: null!

// [+] GOOD: Non-null ToString() returning string.Empty
internal static string FormatSafe(ReadOnlySpan<char> span) =>
    span.IsEmpty ? string.Empty : new string(span);
```

## Quick Triage Table

| Defect | Evidence | Impact | Fix |
| --- | --- | --- | --- |
| Missing `DefaultDllImportSearchPaths` | `[DllImport]` / `[LibraryImport]` | DLL hijacking from CWD | Add `DllImportSearchPath.System32` |
| Uncaught exception in `[UnmanagedCallersOnly]` | `WinUIEx` | Instant process termination | Wrap body in `try/catch` returning code |
| Unbounded `new string(sbyte*)` | `DNNE` | Access violation / heap alloc | Pass `(byte*, int)` -> `ReadOnlySpan<byte>` |
| `PCSTR.ToString` returns `null` | `CsWin32` | `NullReferenceException` on log | Return `string.Empty` |
| `[LibraryImport]` inside `extension` block | `CsWin32` | Source generator cannot emit | Keep in `internal static partial class` |
