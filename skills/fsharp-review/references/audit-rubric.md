# F# (`.NET <= 10`) Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: ReDoS/reflection vulnerabilities, unsafe null/default corruption, unchecked throws on untrusted inputs, or `.NET 11+` target violations.
- **`CONCERNS`**: Public API leakage, quadratic validation scaling, hot-path `asyncResult` overhead, missing `FS0052` defensive-copy warnings.
- **`INFO`**: Clean `inline`/`[<InlineIfLambda>]` CEs, `warbler` deferral, `.fsi` encapsulation.

## Rule Catalog

### Untimeouted `routex` Regex or Raw `Accept` Reflection (`BLOCK`)
- **Look for**: Giraffe `routex` matching attacker-controlled paths with backtracking regexes and no `RegexTimeout`, or reflecting untrusted `Accept` header strings.
- **Fix**: Prefer typed `PrintfFormat` `routef` routes (or enforce explicit match timeout + `NonBacktracking`) and allowlist media types.

### Unsafe `Unchecked.defaultof<'T>` (`BLOCK`)
- **Look for**: Using `Unchecked.defaultof<'T>` to initialize domain reference types or non-nullable bindings.
- **Compensating control**: Strictly encapsulated low-level `byref`/`Span` output-parameter interop initialized before returning.
- **Fix**: Use `Option`/`ValueOption`/`Result` and F# 9/10 strict nullness (`T | null` + `Option.ofNull`).

### Unchecked `Nullable.Value` / `SingleOrDefault` / Throwing Parsers (`BLOCK`)
- **Look for**: Reading `.Value` on `Nullable`/`Range.To`, calling `SingleOrDefault` on untrusted streams, or `ShortGuid.toGuid` without `Try*` handling.
- **Fix**: Match explicitly via `Option.ofNullable` / `Result` returning domain errors.

### Post-.NET 10 / F# 11 Preview Targets (`BLOCK`)
- **Look for**: Post-`.NET 10` target monikers in `.fsproj` or F# 11 preview flags.
- **Fix**: Target `net8.0`, `net9.0`, or `net10.0` exclusively.

### Missing `.fsi` Encapsulation & Leaky Interop (`CONCERNS`)
- **Look for**: Library modules exposing internal helpers publicly (F# defaults to `public`), or leaking curried F# `Async`/DUs raw across C# package boundaries.
- **Fix**: Add `.fsi` signature files; expose C#-friendly `Task`/`[<Extension>]`/DTO wrappers.

### Quadratic `errs1 @ errs2` Validation Accumulation (`CONCERNS`)
- **Look for**: Repeated F# singly-linked list append `@` inside `and!` / `MergeSources` validation over large batches.
- **Fix**: Accumulate via `ResizeArray` / `Array` / `Chain` / `NonEmptyList` builder with O(1) append.

### Cold `asyncResult {}` on Hot Paths & Pre-Evaluated `HttpHandler` (`CONCERNS`)
- **Look for**: Wrapping ASP.NET Core request pipelines in cold `asyncResult {}` instead of resumable `taskResult {}`, or capturing `DateTime.UtcNow` / `Guid.NewGuid` once at startup inside a Giraffe `HttpHandler`.
- **Fix**: Use `taskResult {}` for hot server I/O; wrap per-request computations in `warbler`.

### Missing `FS0052` Guard or Untyped Numeric Formats (`CONCERNS`)
- **Look for**: Large `struct` values silently copied without `<WarnOn>FS0052</WarnOn>`, or raw `byte`/`float` blurring distinct hardware formats (`E4M3FN`, `Q15`).
- **Fix**: Enable `WarningLevel=5`, `TreatWarningsAsErrors`, `<WarnOn>FS0052</WarnOn>`, `[<Struct>]` single-case DUs, and `[<Measure>]`.

## Pass 2 False-Positive Filters

- Startup-computed immutable config captured intentionally outside `warbler` is **CLEAN**.
- Quarantined infix operators kept internal to one domain DSL module are **INFO**.
- `%2F` route handling validated explicitly behind reverse-proxy normalization is **CLEAN**.
