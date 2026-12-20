---
name: fsharp
description: >-
  Build, architect, and harden F# 8, 9, and 10 applications on .NET 8, 9, and 10
  using FsToolkit.ErrorHandling railway CEs, Giraffe and Falco HTTP pipelines,
  strict nullness, ValueOption, signature files, and C# interop boundaries. USE
  FOR: inline InlineIfLambda ResultCE, applicative Validation and!, taskResult
  ResumableStateMachine vs asyncResult, Option.ofNull, voption FS0052 checks,
  Giraffe Kleisli >=>/choose/warbler, Falco handlers, FSharp.SystemTextJson
  streaming, .fsi encapsulation, Measure/Struct DU numerics, and F# ADR/delivery
  planning. DO NOT USE FOR: C#-only ASP.NET Core or Minimal APIs, JVM Kotlin/Java
  plugins or services, native C/C++/Rust, or post-.NET 10 previews.
license: MIT
compatibility: F# 8, 9, and 10 targeting .NET 8.0, 9.0, or 10.0 exclusively (post-.NET 10 previews excluded).
metadata:
  style: tech
---

# F# Engineering (.NET 8/9/10)

This skill carries the F# 8, 9, and 10 domain knowledge needed to design, implement,
and harden domain libraries, Giraffe/Falco web services, and mixed F#/C# solutions on
**`.NET 8 / 9 / 10` exclusively**. Post-.NET 10 target monikers and F# 11 preview
syntax are out of scope and must never appear in production projects.

## How to use this skill

1. Confirm the target framework (`net8.0`, `net9.0`, or `net10.0`), F# language
   version (`8`, `9`, or `10`), hosting model (library, Giraffe, Falco, or C# Minimal
   API host), AOT/trimming constraints, and C# interop boundary. Read the **mental
   model** below before writing modules or routes.
2. Pick the single most specific reference file from the **Capability index** that
   matches your active task and read it before editing. Add companion references only
   when your task crosses a boundary (for example, adding C# interop to a Giraffe API).
3. For end-to-end wiring -- how `.fsproj` flags, domain types, CE builders, workflows,
   and HTTP handlers fit together -- open the matching folder under `examples/`.
4. For new services or major refactors, walk the intake questions, decision matrix,
   and phased exit gates in `references/06_architecture_decisions_and_delivery.md` and
   draft a 1-page ADR from `assets/adr-template.md`.
5. Before declaring any F# task done, walk the **Pre-flight checklist** below.

Do not invent package API overloads, compiler warning codes, or Giraffe/Falco helper
names. When a target-version detail is uncertain (such as `net8.0` vs `net9.0+` strict
nullness annotations or Native AOT trimming support for a route helper), surface the
question and check the installed SDK and package metadata directly.

## Mental model -- five invariants you must hold

These five invariants explain almost every allocation, nullability, concurrency,
security, and interop bug in production F# codebases.

1. **Railway CEs must stay zero-allocation and distinguish monadic vs applicative.**
   Mark custom `Result` CE combinators (`Bind`, `Return`, `Delay`, `Run`, `Combine`,
   `BindReturn`) `member inline` with `[<InlineIfLambda>]` so `let!` compiles to flat
   IL branches without `FSharpFunc` closures. Use `let!` only for dependent steps; use
   applicative `validation { let! ... and! ... }` at API/form/config boundaries to
   collect every independent error in one pass without `O(N^2)` `errs @ more` loops.
2. **Hot CLR I/O defaults to `taskResult {}`; cold `asyncResult {}` is opt-in.**
   `FsToolkit.ErrorHandling`'s `taskResult {}` lowers to a `[<Struct>]`
   `ResumableStateMachine` with early `Error` exit and supports `IAsyncEnumerable<'T>`.
   Use it for ASP.NET Core, Giraffe, Falco, and C# interop with explicit
   `CancellationToken` passing. Reserve cold `asyncResult {}` and
   `parallelAsyncValidation {}` for F#-native workflows needing ambient cancellation
   or deep recursive async composition. Never ping-pong `Async <-> Task` in hot loops.
3. **Nullness stops at the boundary; structs stay unboxed and guarded.**
   Enable `<Nullable>enable</Nullable>` on F# 9/10 (`net9.0`/`net10.0`), type external
   reference inputs as `T | null`, and convert immediately via `Option.ofNull` or
   `ValueOption.ofNull` (not `Option.ofObj`, which cannot guard non-`'T: null` records).
   Use `ValueOption<'T>` (`voption`) for hot parse/lookup paths alongside
   `<WarnOn>FS0052</WarnOn>` to catch defensive struct copies. Ban
   `Unchecked.defaultof<'T>` outside immediate `byref`/`out` interop wrappers.
4. **Web handlers are pre-compiled functions -- defer per-request work and fail closed.**
   Giraffe pre-compiles `handler earlyReturn` once at startup: any expression outside
   `fun next ctx ->` freezes at boot unless wrapped in `warbler`. Chain fail-closed
   `403` auth and CSRF guards after `UseAuthentication`/`UseAuthorization`, enforce
   Kestrel `MaxRequestBodySize` (never header-only `Content-Length`), guard regexes
   with `RegexOptions.NonBacktracking` or explicit `TimeSpan` timeouts, sanitize
   decoded `%2F` route parameters, stream JSON via `SerializeToStreamAsync`, and avoid
   `EndpointRouting` `MakeTuple` reflection on Native AOT heads.
5. **F# defaults to `public`; lock the ABI with `.fsi` files and CLR-friendly seams.**
   Unlike C#'s `internal sealed` default, every F# binding is `public` unless scoped.
   Author `.fsi` signature files and mark helpers `internal`/`private` to shrink the
   public surface and unlock parallel incremental builds. At C#-facing edges expose
   `[<Extension>]` static members, `Task<'T>`, `IReadOnlyList<'T>`, uncurried methods,
   and plain DTO records -- never raw `FSharpAsync`, `FSharpList`, or curried funcs.

## Capability index

Use this section as a router. Do not bulk-read every reference. Start with the single
most specific reference below, then add companion references only when the task
crosses that boundary.

Reference filenames are prefixed by category for fast scanning: `01_core`, `02_types`,
`03_async`, `04_web`, `05_interop`, and `06_architecture`.

- [01_core_railway_ces_and_validation.md](references/01_core_railway_ces_and_validation.md): Zero-allocation `inline` + `[<InlineIfLambda>]` `ResultCE`, null-safe `Using`, applicative `Validation<'T,'E>` (`and!` / `MergeSources`), `ResizeArray` non-`O(N^2)` error batching, low-priority `Source` extensions, and `.Operator` namespace quarantine.
- [02_types_nullness_voption_and_numerics.md](references/02_types_nullness_voption_and_numerics.md): F# 9/10 strict nullness (`<Nullable>enable</Nullable>`, `T | null`), `Option.ofNull` vs `Option.ofObj`, `net8.0` multi-target isolation, `ValueOption<'T>` (`voption`), `<WarnOn>FS0052</WarnOn>`, SRTP/`IParsable<T>` `tryParse`, and nominal `[<Struct>]` single-case DUs + `[<Measure>]` (`F8E4M3Fn`, `F8E4M3Fnuz`, `Q15`, `ms`, `hz`).
- [03_async_taskresult_and_statemachines.md](references/03_async_taskresult_and_statemachines.md): Hot `taskResult {}` (`ResumableStateMachine`, `IAsyncEnumerable<'T>` early `Error` exit, explicit `CancellationToken`) vs cold `asyncResult {}` and `parallelAsyncValidation {}`, avoiding `FS3513` hand-rolled `ResumableCode`, and eliminating `Async <-> Task` ping-pong.
- [04_web_giraffe_and_falco_pipelines.md](references/04_web_giraffe_and_falco_pipelines.md): Giraffe Kleisli `HttpHandler` (`>=>`, `choose`, `earlyReturn`, `skipPipeline`, `warbler`), Falco lightweight `HttpContext -> Task` endpoints, typed `PrintfFormat` `routef` vs Native AOT `MakeTuple` caveats, fail-closed auth/CSRF `403` chains, chunked `SerializeToStreamAsync` + `FsharpFriendlySerializer` + `RecyclableMemoryStreamManager`, Kestrel `MaxRequestBodySize`, `%2F` path traversal, `NonBacktracking` regexes, safe `406` responses, and startup DI.
- [05_interop_fsi_style_and_hardening.md](references/05_interop_fsi_style_and_hardening.md): `.fsi` signature files and `internal`/`private` defaults, C# interop boundary rules (`[<Extension>]`, `Task<'T>`, `IReadOnlyList<'T>`, DTOs), `.fsproj`/`Directory.Build.props` baseline (`WarningLevel=5`, `TreatWarningsAsErrors`, `FS0052`, `Nullable=enable`), normative RFC 2119 style rules, positive replacement table, and banned runtime traps.
- [06_architecture_decisions_and_delivery.md](references/06_architecture_decisions_and_delivery.md): Six-question Socratic architecture intake, option trade-off matrix, ADR + EARS workflow, 6-phase delivery flow, HITL stop-gates, retry caps and rollback rules, and per-phase exit checklists.

## Common task playbooks

Decision sketches combining references for common F# tasks (boundary validation,
Giraffe/Falco endpoints, async state-machine workflows, multi-targeting `net8.0` to
`net10.0`, C# interop library seams, and numeric domain kernels) are in
[references/common-task-playbooks.md](references/common-task-playbooks.md).

## Pre-flight checklist before declaring work done

Run through this whenever you touch `.fs`, `.fsi`, `.fsx`, `.fsproj`, or
`Directory.Build.props`. Most regressions show up here.

- [ ] Target frameworks are strictly within `net8.0`, `net9.0`, or `net10.0` (zero
  post-.NET 10 TFMs or F# 11 preview flags).
- [ ] `.fsproj` or `Directory.Build.props` enables `<WarningLevel>5</WarningLevel>`,
  `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<WarnOn>FS0052</WarnOn>`,
  and `<Nullable>enable</Nullable>` (with `net8.0` nullness aliases isolated if
  multi-targeting).
- [ ] Custom `Result`/railway CE combinators are `member inline` with
  `[<InlineIfLambda>]` on lambda parameters, and `Using` scopes sit outside hot loops.
- [ ] Boundary DTO, form, and config validation uses applicative `Validation<'T,'E>`
  (`and!`) without `O(N^2)` `errs @ more` list concatenation in large batches.
- [ ] ASP.NET Core, Giraffe, Falco, and C# interop paths default to `taskResult {}`
  with explicit `CancellationToken` (no `Async <-> Task` ping-pong in hot loops).
- [ ] External CLR, JSON, and reflection inputs are typed `T | null` and normalized
  immediately with `Option.ofNull` / `ValueOption.ofNull`.
- [ ] Zero `Unchecked.defaultof<'T>` outside immediate `byref`/`out` interop wrappers;
  zero unchecked `Nullable.Value`, `SingleOrDefault`, or throwing base64url GUID parses.
- [ ] Hot lookups and parsers return `ValueOption<'T>` (`voption`) for small structs,
  and distinct numeric formats or units use `[<Struct>]` single-case DUs or `[<Measure>]`.
- [ ] Giraffe per-request dynamic handlers are wrapped in `warbler` or explicit
  `fun next ctx ->`; Auth/CSRF chains fail closed with `403` after `UseAuthentication`
  and `UseAuthorization`.
- [ ] Request limits use Kestrel `MaxRequestBodySize`; regex routes set
  `RegexOptions.NonBacktracking` or explicit `TimeSpan` timeouts; decoded `%2F` route
  params are canonicalized and root-checked; `406` responses emit fixed strings.
- [ ] Large JSON responses stream via `SerializeToStreamAsync` with pinned
  `JsonFSharpOptions`; Native AOT heads avoid `EndpointRouting` `MakeTuple` reflection.
- [ ] Dependencies are wired at startup (`ValidateOnBuild = true`), not via
  `ctx.GetService<'T>` per request.
- [ ] Public modules use `.fsi` signature files and explicit `internal`/`private`
  helpers; C# interop exposes `[<Extension>]`, `Task<'T>`, `IReadOnlyList<'T>`, and
  plain DTOs; infix operators live inside opt-in `.Operator` namespaces.
- [ ] Unit and boundary tests cover malformed headers/GUIDs, `%2F` routes, auth `403`,
  applicative error accumulation, and C# caller ergonomics (report exact results).

Report each check as `[+]` passed, `[-]` failed, or `[ ]` not run with the actual
command, target framework, and observed result. Static analysis does not replace
compiling and testing inside a real host project.

## Conventions used across this skill

- "CE" = F# Computation Expression (`result {}`, `validation {}`, `taskResult {}`).
- "DU" = Discriminated Union; "SRTP" = Statically Resolved Type Parameters.
- "Kleisli handler" = Giraffe's `HttpFunc -> HttpFunc` pipeline composed with `>=>`.
- "Strict nullness" = F# 9/10 `<Nullable>enable</Nullable>` requiring explicit `| null`.
- All code samples are original minimal F# 8/9/10 snippets strictly capped at `.NET 10`.
- Status notation uses ASCII markers: `[+]` pass/done, `[-]` fail/anti-pattern, `[ ]`
  conditional or not yet assessed.

## Where to look inside this skill

The skill is self-contained -- references explain the *why*, the ADR template frames
decisions, and examples show the *how*:

- `references/` -- capability-indexed deep dives and `common-task-playbooks.md`.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS/RFC 2119 template for F# intake.
- `examples/README.md` -- index of bundled minimal F# 8/9/10 reference skeletons.
- `examples/railway_validation_ce/` -- `Domain.fs` + `ValidationCE.fs` demonstrating
  `[<Struct>]` DUs, `[<Measure>]`, `voption`, strict nullness, `[<InlineIfLambda>]`,
  and `ResizeArray`-backed validation error accumulation.
- `examples/giraffe_web_api/` -- `Handlers.fs` + `Program.fs` demonstrating typed
  HTTP pipelines, startup DI, fixed canonical error bodies, and `NonBacktracking`
  regex validation.
- `examples/taskresult_statemachine/` -- `Workflow.fs` demonstrating `taskResult`-style
  async workflow orchestration, `TryParse`/`tryToGuid`, `HasValue` guards, and
  `Option.ofNull`.

These examples are minimal static reference skeletons rather than compiled NuGet
packages; do not claim compilation or runtime execution without building them in a
real `.NET 8/9/10` host project.
