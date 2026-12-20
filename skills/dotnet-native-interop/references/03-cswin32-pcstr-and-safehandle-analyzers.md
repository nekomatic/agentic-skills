# `CsWin32` Zero-Copy `PCSTR`/`PCWSTR` & `PInvoke015`--`018` Analyzers

## Context

`microsoft/CsWin32` (`main @ 8475a46`, MIT) generates strongly typed Win32 interop bindings directly from Windows metadata. Two flagship patterns are zero-copy `PCSTR`/`PCWSTR` structs (`templates/PCSTR.cs`, `PCWSTR.cs`) and compile-time `SafeHandle` lease analyzers `PInvoke015`--`PInvoke018` (`SafeHandleAnalyzer.cs` L12--L58, L109--L128).

## 1. Zero-Copy `PCSTR` / `PCWSTR` Wrapper (`AsSpan`, Safe `ToString`)

Wrap native pointers inside an `internal unsafe readonly struct` with `checked` length calculation and expose `ReadOnlySpan<char>` / `ReadOnlySpan<byte>` via `AsSpan`. Note our fix for: return `string.Empty` (never `null`) from `ToString` when the pointer is null!

```csharp
using System.Runtime.InteropServices;

internal readonly unsafe struct SafePcWStr(char* value) : IEquatable<SafePcWStr>
{
    internal readonly char* Value = value;

    internal bool IsNull => Value is null;

    internal ReadOnlySpan<char> AsSpan() =>
        Value is null ? ReadOnlySpan<char>.Empty : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(Value);

    internal ReadOnlySpan<char> AsBoundedSpan(int maxChars)
    {
        if (Value is null || maxChars <= 0)
            return ReadOnlySpan<char>.Empty;

        int len = 0;
        while (len < maxChars && Value[len] != '\0')
            len++;
        return new ReadOnlySpan<char>(Value, len);
    }

    public bool Equals(SafePcWStr other) => Value == other.Value;
    public override bool Equals(object? obj) => obj is SafePcWStr other && Equals(other);
    public override int GetHashCode() => ((nint)Value).GetHashCode();

    // Non-null ToString() invariant (fixes CsWin32 null return on ToString()):
    public override string ToString() => Value is null ? string.Empty : new string(AsSpan());
}
```

## 2. `CsWin32` `SafeHandle` Scoped Lifetime Rules (`PInvoke015`--`PInvoke018`)

| Analyzer ID | Severity | Compile-Time Rule |
| --- | --- | --- |
| **`PInvoke015`** | Error | Handle leases MUST be bound in a `using var lease = owner.Lease;` scope |
| **`PInvoke016`** | Error | Raw native handle values require an active `SafeHandle` owner or lease scope |
| **`PInvoke017`** | Error | Raw leased handles MUST NOT escape their owning `using` scope |
| **`PInvoke018`** | Error | Never pass a `SafeHandle`-owned raw handle directly to a native free/close function |

Configure `NativeMethods.json` with `"allowMarshaling": false` for zero-marshalling, Native AOT-safe Win32 projections:

```json
{
  "$schema": "https://aka.ms/CsWin32.schema.json",
  "allowMarshaling": false,
  "public": false
}
```

## Checklist

- `[+]` Set `"public": false` and `"allowMarshaling": false` in `NativeMethods.json` for app-internal Native AOT Win32 interop.
- `[+]` Inspect native strings via `AsSpan` / `AsBoundedSpan(maxChars)` rather than allocating `string` copies on hot paths.
- `[+]` Return `string.Empty` (never `null`) from custom interop `ToString` overrides.
- `[-]` Never cache a raw leased handle beyond its `using var lease =...` block (`PInvoke017`).
