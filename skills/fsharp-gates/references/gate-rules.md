# F# (`.NET <= 10`) Gate Rules

Distilled from cross-source engineering best practices and official documentation
(`FsToolkit.ErrorHandling` MIT, `Giraffe` Apache-2.0).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `FSH001` | `ERROR` | Post-.NET 10 preview TFM (major >= 11) or async-runtime preview flag in `.fsproj`/`.props` | Violates repository `.NET 8/9/10` support policy | Cap TFMs at `net8.0;net9.0;net10.0` |
| `FSH002` | `ERROR` | `Unchecked.defaultof<...>` outside immediate `byref`/`out` interop wrapper | Bypasses F# non-null safety and injects hidden `null` values into domain code | Use `Option`/`ValueOption` or restrict `Unchecked.defaultof` strictly to `byref` slots |
| `FSH003` | `ERROR` | `routex` route or `Regex(` call lacking `RegexOptions.NonBacktracking` or explicit timeout (`TimeSpan`) | Crafted URLs or inputs can trigger catastrophic backtracking ReDoS | Pass `TimeSpan` matchTimeout or `RegexOptions.NonBacktracking` |
| `FSH004` | `ERROR` | Unchecked `.To.Value` / `.From.Value` on `Nullable` range headers or unchecked `ShortGuid.toGuid` | Throws unhandled exceptions on malformed client `Range` or base64url inputs | Match `HasValue` / `Guid.TryParse` returning `Result` or `voption` |
| `FSH005` | `WARN` | `.fsproj` missing `<WarningLevel>5</WarningLevel>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<WarnOn>FS0052</WarnOn>`, or `<Nullable>enable</Nullable>` | Allows defensive struct copies, unchecked warnings, and null leaks silently | Enable strict compiler flags in `.fsproj` or `Directory.Build.props` |
| `FSH006` | `WARN` | Custom CE combinator `member _.Bind` / `member _.Return` missing `inline` or `[<InlineIfLambda>]` | Allocates `FSharpFunc` closures at every `let!` step on hot railway pipelines | Mark CE methods `member inline` and annotate lambdas `[<InlineIfLambda>]` |
| `FSH007` | `WARN` | Left-nested `errs @` list concat in validation loops or `EndpointRouting` `MakeTuple` reflection under `PublishAot` | Causes O(N^2) validation allocations and breaks trimming/Native AOT | Use `ResizeArray<'E>` internally for large batches; use typed Minimal API delegates under AOT |
| `FSH008` | `WARN` | `Option.ofObj` on generic/record boundary, `ctx.GetService<` service locator, or raw `Accept` header echo in `406` body | Misses non-`'T: null` record nulls, moves DI errors to request time, or reflects untrusted headers | Use `Option.ofNull`, startup DI wiring, and canonical error strings |

## Configuration Options

`assets/fsharp-dotnet-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; `//` comment lines are skipped for line-level checks.
- Properties set in a sibling `Directory.Build.props` are honored for `FSH005`.
