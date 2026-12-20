# 02. Strict Nullness, `ValueOption`, `FS0052` & Nominal Numeric DUs

Eliminate null-reference escapes, unnecessary heap boxing, silent struct defensive
copies, and unit/format mix-ups across F# 8, 9, and 10 on `.NET 8/9/10`.

## 1. F# 9/10 Strict Nullness & `Option.ofNull`

Enable `<Nullable>enable</Nullable>` on F# 9/10 (`net9.0` / `net10.0`) projects.
Under strict nullness, CLR reference types coming from C# libraries, JSON
deserializers, or reflection require explicit `| null` annotations (for example,
`string | null` or `IDisposable | null`).

- **Convert immediately at the boundary** using **`Option.ofNull`** or
  **`ValueOption.ofNull`** (`obj.ReferenceEquals(value, null)`).
- **Prefer `Option.ofNull` over `Option.ofObj`**: `Option.ofObj` requires the `'T: null`
  constraint, which prevents guarding F# records, DUs, or generic values that
  reflection or `System.Text.Json` can still populate with `null`.
- **Multi-targeting `net8.0`**: When a single `.fsproj` multi-targets
  `net8.0;net9.0;net10.0`, isolate TFM-conditional type aliases (such as `| null`
  annotations) inside one small internal module so domain modules stay clean across
  all target frameworks.

```fsharp
let normalizeHeader (raw: string | null) : string voption =
    match raw with
    | null -> ValueNone
    | value ->
        let trimmed = value.Trim()
        if trimmed.Length = 0 then ValueNone else ValueSome trimmed

let ofNullableBoundary (value: 'T) : 'T option =
    if obj.ReferenceEquals(box value, null) then None else Some value
```

Note: In F# 9/10 with strict nullness enabled, `FSharp.Core` provides `Option.ofNull`
and `ValueOption.ofNull` for reference values typed `'T | null`. Never let raw
`T | null` flow past the adapter layer into core domain types.

## 2. `ValueOption<'T>` (`voption`), `FS0052` & SRTP `tryParse`

- `option<'T>` is a reference DU: `Some v` allocates a heap object on every call.
- **`ValueOption<'T>` (`voption`)** is a `[<Struct>]` DU (`ValueSome` / `ValueNone`)
  that avoids heap allocation on hot parsing and lookup paths.
- **Enable `<WarnOn>FS0052</WarnOn>`** in `.fsproj` or `Directory.Build.props`.
  `FS0052` flags implicit defensive copies of read-only structs (for example, calling
  instance methods on an `inref`/readonly struct field).
- **Struct size trade-off**: Avoid wrapping structs larger than roughly `16--24`
  bytes inside `voption` when they are passed by value repeatedly; copying large
  inline payloads can cost more than allocating a reference `option`.
- **Zero-cost generic parsing**: Wrap .NET `TryParse` / `TryGetValue` APIs using
  SRTP (`^T` static member constraints) or .NET `System.IParsable<'T>` returning
  `voption<'T>` without throwing or boxing:

```fsharp
let inline tryParseSpan<'T when 'T :> System.ISpanParsable<'T>> (text: System.ReadOnlySpan<char>) : 'T voption =
    match 'T.TryParse(text, System.Globalization.CultureInfo.InvariantCulture) with
    | true, value -> ValueSome value
    | false, _ -> ValueNone
```

## 3. Nominal `[<Struct>]` Single-Case DUs & `[<Measure>]` Units

Encode distinct numeric formats, hardware representations, and physical units as
zero-cost compile-time types so mixing incompatible quantities fails compilation
with zero runtime boxing:

```fsharp
[<Struct>] type F8E4M3Fn   = private F8E4M3Fn of byte   // OCP/NVIDIA max 448, no Inf
[<Struct>] type F8E4M3Fnuz = private F8E4M3Fnuz of byte // AMD MI300 bias 8, NaN = 0x80
[<Struct>] type Q15        = private Q15 of int16       // [-1, 1 - 2^-15]

[<Measure>] type ms
[<Measure>] type hz

let satAddQ15 (Q15 a) (Q15 b) : Q15 =
    let widened = int a + int b
    Q15(int16 (max -32768 (min 32767 widened)))

let samplePeriodMs (sampleRate: float<hz>) : float<ms> =
    1000.0<ms * hz> / sampleRate
```

### Guardrails for Struct DUs & Fixed-Point Helpers

- Mark constructors `private` when invariants apply (range, NaN encoding, non-empty)
  and expose validated smart constructors returning `Result` or `voption`.
- Widen arithmetic (`int a + int b`, `int64 a * int64 b`) and clamp explicitly inside
  module helpers so silent overflow or wraparound is impossible.
- Avoid `[<Struct>]` on recursive payload DUs (triggers infinite-size compile errors
  or heavy stack frames).

## 4. Anti-Patterns

- `[-]` Returning, storing, or initializing domain bindings with
  `Unchecked.defaultof<'T>` outside immediate `byref`/`out` interop wrappers.
- `[-]` Relying solely on `Option.ofObj` at reflection, JSON, or generic record
  boundaries where `'T: null` does not hold.
- `[-]` Passing raw `| null` annotations deeper than the boundary adapter layer.
- `[-]` Wrapping structs larger than ~24 bytes in `voption` on copy-heavy call paths.
- `[-]` Using bare `float`, `int16`, or `byte` to represent incompatible units or
  distinct FP8/fixed-point encodings.

## 5. Checklist

- `[+]` `<Nullable>enable</Nullable>` active on F# 9/10 (`net9.0` / `net10.0`) projects.
- `[+]` Boundary nulls normalized via `Option.ofNull` / `ValueOption.ofNull`.
- `[+]` `voption` used for small hot-path parse/lookup values with `<WarnOn>FS0052</WarnOn>`.
- `[+]` Generic parsers use `ISpanParsable<'T>` / SRTP returning `voption<'T>`.
- `[+]` Distinct numeric encodings and physical units use `[<Struct>]` DUs or `[<Measure>]`.
