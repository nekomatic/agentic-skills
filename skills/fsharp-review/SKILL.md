---
name: fsharp-review
description: >-
  Read-only Pass 2 critic auditing F# (.NET 8/9/10) libraries,
  FsToolkit.ErrorHandling computation expressions, Giraffe web handlers,.fsi
  encapsulation, and C# interop. USE FOR: Two-pass reviews of Unchecked.defaultof
  misuse, unchecked Nullable.Value or ShortGuid.toGuid throws, untimeouted Giraffe
  routex regexes, raw Accept header reflection, O(N^2) list-append validation
  batches, missing.fsi signature files leaking public APIs, cold asyncResult in hot
  paths, FS0052 struct defensive copies, and post-.NET 10 previews. DO NOT USE FOR:
  C# ASP.NET Core reviews, Java/Kotlin JVM reviews, or
  scaffolding new F# services.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "F# 8/9/10 on .NET 8/9/10 (excludes .NET 11 previews); read-only Pass 2 audit (no execution)"
metadata:
  style: review
  domain: multi-language-engineering
  scope: platform-specific
  read-only: "true"
---

# F# (`.NET <= 10`) Two-Pass Critic

Grounded in `FsToolkit.ErrorHandling` (MIT) and `Giraffe` (Apache-2.0) engineering conventions. Strict `.NET 8/9/10` cap (excludes post-.NET 10 / F# 11 previews).

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run `dotnet`, `fsi`, or build scripts.
3. **Strict `.NET <= 10` cap**: Flag any `.NET 11+` target moniker or F# 11 preview feature.
4. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan
- Inspect `.fsproj` TFMs/warnings (`WarningLevel=5`, `TreatWarningsAsErrors`, `FS0052`), `.fs`/`.fsi` pairs, `ResultCE`/`TaskResultCE`/`Validation` builders, Giraffe `HttpHandler` pipelines (`routex`, Auth/CSRF, `Accept`, `Content-Length`), and interop helpers.
- Record every hit matching the rule catalog in [references/audit-rubric.md](references/audit-rubric.md) with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and evidence.

### Pass 2 -- Verification & Minimal Diff Proposal
- Check compensating controls: `inline` + `[<InlineIfLambda>]` on CE builders, `warbler` wrapping per-request state, fail-closed `403` Auth/CSRF handlers, `[<Struct>]` DUs / `[<Measure>]` numeric tags, and `FSharp.Core` nullness annotations (`T | null`).
- Emit Verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal unified diffs inline without editing disk.

## Output Contract

```markdown
## F# (.NET <= 10) Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Surface: <FsToolkit | Giraffe | Interop | Library | Fsproj>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Anti-Pattern | `Handlers.fs:28` | `routex` regex without match timeout | Bound regex timeout or switch to typed `routef` |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <`Unchecked.defaultof` strictly inside initialized `byref` buffer wrapper kept and why>
```

## Top High-Signal Checks

| Category | Severity | What Triggers It | Preferred Replacement |
| --- | --- | --- | --- |
| Security | `BLOCK` | Untimeouted Giraffe `routex` regex (ReDoS) or raw `Accept` reflection | Typed `PrintfFormat` `routef` + explicit allowlisted content negotiation |
| Safety | `BLOCK` | `Unchecked.defaultof<'T>` outside low-level `byref` wrappers | Explicit `Option` / `ValueOption` / `Result` + F# 9/10 strict nullness |
| Safety | `BLOCK` | Unchecked `Nullable.Value`, `SingleOrDefault`, or throwing `ShortGuid.toGuid` | `HasValue` / `Option.ofNullable` / `Result` try-parsers with explicit error cases |
| Target Cap | `BLOCK` | Post-.NET 10 TFM or F# 11 async-runtime preview in production | Pin `net8.0` / `net9.0` / `net10.0` only |
| Encapsulation | `CONCERNS` | Missing `.fsi` files leaking `public`-by-default internals to C# callers | Add `.fsi` signature files + `[<Extension>]` / `Task` interop surface |
| Performance | `CONCERNS` | O(N^2) `errs1 @ errs2` accumulation in `Validation` batches | Use `ResizeArray` / `ImmutableList` / `seq` builder in `MergeSources` |
| Concurrency | `CONCERNS` | Cold `asyncResult {}` in ASP.NET Core hot paths or missing `warbler` | Default to resumable `taskResult {}`; wrap per-request values in `warbler` |
| Struct Hygiene | `CONCERNS` | Missing `FS0052` warning or unboxed multi-format numeric `float`/`byte` | Enable `<WarnOn>FS0052</WarnOn>`, `voption`, `[<Struct>]` DUs, `[<Measure>]` |
