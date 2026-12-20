# 05. `.fsi` Encapsulation, C# Interop, Style Rules & Hardening

Lock down F#'s `public`-by-default ABI, expose clean CLR boundaries for C# consumers,
standardize `.fsproj` compiler gates, and enforce normative RFC 2119 style rules
across F# 8/9/10 projects capped strictly at **`.NET 8 / 9 / 10`**.

## Contents

- [1. Overcoming `public`-by-Default with `.fsi` & `internal`](#1-overcoming-public-by-default-with-fsi--internal)
- [2. Clean C# <-> F# Interop Boundary Rules](#2-clean-c---f-interop-boundary-rules)
- [3. `.fsproj` / `Directory.Build.props` Baseline](#3-fsproj--directorybuildprops-baseline)
- [4. Normative Style Rules (RFC 2119)](#4-normative-style-rules-rfc-2119)
- [5. Positive Replacement Table](#5-positive-replacement-table)
- [6. Runtime & Security Safety Traps](#6-runtime--security-safety-traps)

## 1. Overcoming `public`-by-Default with `.fsi` & `internal`

Unlike C#'s `internal sealed` baseline, every F# module, type, and function defaults
to **`public`**. In library and multi-module core assemblies:

- Mark internal helper modules, builders, and implementation types `internal` or
  `private`.
- Author **`.fsi` signature files** for every public module. Signature files hide
  implementation details, lock down the exported ABI for SemVer discipline, and
  unlock parallel incremental type-checking in the F# compiler.

## 2. Clean C# <-> F# Interop Boundary Rules

Keep F#-idiomatic internals pure, and present CLR-friendly seams at public assembly
edges:

- **DI & middleware extensions**: Expose ASP.NET Core wiring via `[<Extension>]`
  static classes returning `IServiceCollection` / `IApplicationBuilder`
  (`services.Add...`, `app.Use...`).
- **Return types**: Expose **`Task<'T>`** (not `FSharpAsync<'T>`),
  **`IReadOnlyList<'T>`** (not `FSharpList<'T>`), and plain DTO records (avoid
  leaking raw multi-case DUs or `option<'T>` to reflection-heavy C# callers).
- **Method shape**: Expose uncurried tupled methods `(a: A, b: B)` at C# seams
  rather than curried multi-argument `FSharpFunc` delegates.
- **Operator modules**: Keep custom infix operators (`<!>`, `<*>`, `>>=`) inside
  opt-in `.Operator` namespaces so mixed teams never collide with them.

## 3. `.fsproj` / `Directory.Build.props` Baseline

Configure strict compiler flags once in `Directory.Build.props` (or each `.fsproj`):

```xml
<PropertyGroup>
  <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>
  <Nullable>enable</Nullable>
  <WarningLevel>5</WarningLevel>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <WarnOn>FS0052</WarnOn>
</PropertyGroup>
```

Never add post-.NET 10 target monikers or F# 11 async-runtime preview flags.

## 4. Normative Style Rules (RFC 2119)

1. Custom railway CE combinators (`Bind`, `Return`, `Delay`, `Run`, `Combine`,
   `BindReturn`) **SHOULD** be `member inline` with `[<InlineIfLambda>]` on lambda
   parameters to eliminate closure allocations.
2. HTTP, form, and config boundaries **SHOULD** use applicative
   `Validation<'T, 'E>` (`and!` / `MergeSources`) to collect independent errors in
   one pass (avoiding `O(N^2)` `errs1 @ errs2` concatenation on large batches). Switch
   to monadic `let!` only for dependent steps.
3. I/O-bound ASP.NET Core / CLR code **MUST** default to
   `ResumableStateMachine`-backed `taskResult {}` over cold `asyncResult {}`; reserve
   `async {}` for implicit cancellation propagation.
4. Projects targeting F# 9/10 **MUST** enable `<Nullable>enable</Nullable>`, type
   interop inputs as `T | null`, and normalize immediately via `Option.ofNull`.
5. Hot parsing and lookup paths **SHOULD** return struct `ValueOption<'T>`
   (`voption`) and enable `<WarnOn>FS0052</WarnOn>` to catch defensive struct copies.
6. Giraffe pipelines **MUST** compose Kleisli `HttpHandler` (`>=>`), `choose`, and
   fail-closed `403` auth/CSRF guards. Stream JSON with `SerializeToStreamAsync` and
   `FsharpFriendlySerializer` instead of buffering full `byte[]` payloads.
7. Libraries **SHOULD** ship `.fsi` signature files, default helpers to
   `internal`/`private`, and expose CLR-friendly `[<Extension>]` + `Task` APIs at C#
   interop boundaries.
8. `.fsproj` builds **MUST** set `<WarningLevel>5</WarningLevel>` and
   `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and **SHOULD** model
   distinct numeric formats (`F8E4M3Fn`, `FNUZ`, `Q15`) and units with `[<Struct>]`
   single-case DUs or `[<Measure>]` annotations.
9. Code **MUST NOT** use `Unchecked.defaultof<'T>` outside narrow `byref`/`out`
   interop wrappers, unchecked `Nullable.Value` / `SingleOrDefault` / throwing
   base64url GUID parsing, untimeouted `routex` regexes (ReDoS), or raw `Accept`
   header reflection.
10. Code **MUST NOT** adopt post-.NET 10 preview targets, and **SHOULD** quarantine
    infix operators (`<!>`, `>>=`) behind opt-in `.Operator` modules for mixed teams.
11. Prefer startup DI (`ValidateOnBuild = true`) and Kestrel `MaxRequestBodySize`
    over per-request `ctx.GetService<'T>` service locators or header-only
    `Content-Length` checks.
12. Prefer immutable records, discriminated unions, and `ReadOnlySpan<char>` /
    `ValueOption<'T>` parsing over mutable classes or boxing conversions
    (`ResizeArray` confined strictly inside local builder functions).

## 5. Positive Replacement Table

| Use This (Preferred F# Idiom) | Instead Of (Deprecated / Risky Form) |
| --- | --- |
| `member inline` + `[<InlineIfLambda>]` `ResultCE` | Non-inline CE allocating `FSharpFunc` per `let!` |
| Applicative `Validation<'T,'E>` (`and!`) at boundaries | Monadic `let!` stopping at first field error |
| `ResizeArray` accumulation for large error batches | `O(N^2)` left-nested `errs1 @ errs2` |
| `taskResult {}` (`ResumableStateMachine`) | Defaulting ASP.NET Core handlers to `asyncResult {}` |
| `<Nullable>enable</Nullable>` + `T \| null` + `Option.ofNull` | Unchecked null assumptions or `Option.ofObj` on records |
| `ValueOption<'T>` + `<WarnOn>FS0052</WarnOn>` | Boxed `Option` / hidden struct defensive copies |
| `.fsi` signatures + `internal` defaults | Unscoped F# `public`-by-default exports |
| `[<Struct>]` DU / `[<Measure>]` numeric types | Bare `float` / `byte` mixing units or FP8 formats |
| Startup DI + Kestrel `MaxRequestBodySize` | `ctx.GetService<'T>` + header-only `Content-Length` |
| `HasValue` / `Guid.TryParse` + `NonBacktracking` regex | `Unchecked.defaultof<'T>` / untimeouted `routex` |
| `SerializeToStreamAsync` + `FsharpFriendlySerializer` | Full `byte[]` LOH response buffering |
| `warbler` or explicit `fun next ctx ->` | Side-effecting values evaluated once at startup |

## 6. Runtime & Security Safety Traps

- `[-]` `Unchecked.defaultof<'T>` outside immediate `byref`/`out` interop variables
  (breaks non-null invariants and hides `null` inside domain types).
- `[-]` Unchecked `Nullable.Value` (such as `range.To.Value` / `range.From.Value`),
  `SingleOrDefault` on untrusted streams, or throwing base64url parsers
  (`ShortGuid.toGuid`) on untrusted headers/URLs. Match `HasValue` or use
  `Guid.TryParse` / `tryToGuid` returning `Result` or `voption`.
- `[-]` Untimeouted backtracking regexes in route constraints (`routex`) or
  `Regex(...)` constructors.
- `[-]` Reflecting raw `Accept` headers verbatim in `406` responses.
- `[-]` Exposing `FSharpAsync<'T>`, `FSharpList<'T>`, or curried delegates directly
  across external C# package boundaries.
