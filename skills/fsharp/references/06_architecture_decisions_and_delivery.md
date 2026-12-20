# 06. Architecture Intake, Decision Matrix & 6-Phase Delivery

Run a structured architecture intake before scaffolding F# 8/9/10 projects, choose
justified trade-offs using the matrix below, and deliver through six gated phases
strictly capped at **`.NET 8 / 9 / 10`**.

## Contents

- [1. Socratic Architecture Intake (Questions 1--6)](#1-socratic-architecture-intake-questions-1--6)
- [2. Architecture Decision Matrix](#2-architecture-decision-matrix)
- [3. Six-Phase Delivery Flow & Stop-Gates](#3-six-phase-delivery-flow--stop-gates)
- [4. Retry Caps, Rollback & Sign-Off Template](#4-retry-caps-rollback--sign-off-template)
- [5. Per-Phase Exit Checklists](#5-per-phase-exit-checklists)

## 1. Socratic Architecture Intake (Questions 1--6)

Before scaffolding `.fsproj` modules, `FsToolkit` CE layers, Giraffe/Falco routes,
or C# interop facades, confirm these six commitments and capture them in a 1-page
ADR using `assets/adr-template.md`:

1. **Error & Async CE Model**: Will workflows use hot **`taskResult {}`**
   (`ResumableStateMachine`, `.NET` Task interop) or cold **`asyncResult {}`**, and
   where do forms/APIs need applicative **`validation {}` (`and!`)** error
   accumulation instead of short-circuiting monadic `Bind`?
2. **HTTP Pipeline Style**: Should web endpoints use **Giraffe** Kleisli
   `HttpHandler` composition (`>=>`, `choose`, fail-closed auth/CSRF) with typed
   `PrintfFormat` routes, **Falco** lightweight `HttpContext -> Task` endpoints, or
   standard C# Minimal APIs calling an F# core?
3. **Encapsulation & Visibility (`.fsi` vs `internal`)**: Because F# defaults to
   `public`, which modules will use **`.fsi` signature files** or explicit
   `internal` access to lock down implementation details and keep interop clean?
4. **Nullness & Structural Safety**: Will the project enable F# 9/10 strict nullness
   (`T | null` + `Option.ofNull`), `WarningLevel=5`, `TreatWarningsAsErrors`, and
   `<WarnOn>FS0052</WarnOn>` (defensive struct copies) while banning
   `Unchecked.defaultof<'T>`?
5. **Domain Numerics & Zero-Copy**: Where do `[<Struct>]` single-case DUs,
   `voption`, and **`[<Measure>]`** units prevent mixing incompatible numeric
   formats (`Q15`, `F8E4M3Fn`, currencies, sample rates)?
6. **C# / `.NET` Interop Boundary**: Will F# expose `[<Extension>]` methods and
   idiomatic C# DTOs/`Task`s at the boundary (hiding curried functions,
   `FSharpList`, and nested DUs from external C# consumers)?

Flag incompatible choices immediately (for example, `asyncResult {}` overhead on
high-RPS ASP.NET Core handlers, missing `.fsi`/`internal` discipline leaking
internals, or unchecked `SingleOrDefault` / `Unchecked.defaultof<'T>`).

## 2. Architecture Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | `.NET <= 10` Impact |
| --- | --- | --- | --- | --- |
| `taskResult {}` (`ResumableStateMachine`) | Hot ASP.NET Core / `Task`-native pipelines needing zero-alloc early `Error` exit | Requiring cold deferred retryable computations | Subtle task-already-started reuse bugs | Best throughput on `.NET 8/9/10` |
| `asyncResult {}` (`Async<'T>`) | Cold, repeatable, or `Async.Parallel` F#-native workflows | High-RPS `Task`-heavy ASP.NET Core handlers | Extra `Task <-> Async` bridging overhead | Idiomatic for pure F# tools |
| Applicative `validation {}` (`and!`) | Collecting all independent input/domain validation errors at once | Dependent sequential DB/IO steps (use monadic `Bind`) | Accidentally nesting short-circuiting steps | Clean `400`/`422` error lists |
| Giraffe `HttpHandler` (`>=>`) | Pure F# HTTP APIs wanting compositional auth/CSRF fail-closed pipelines | Mixed C#-dominant teams expecting Minimal API conventions | Startup pre-evaluation if forgetting `warbler` | Mature Apache-2.0 stack |
| Falco `HttpContext -> Task` | Lightweight F# APIs mapping straight to ASP.NET Core endpoint routing | Teams already standardized on Giraffe Kleisli combinators | Fewer nested pipeline combinators out of box | Clean endpoint mapping |
| `.fsi` Signature Files + `internal` | F# libraries or multi-module cores needing strict encapsulation | Tiny throwaway single-file `.fsx` scripts | Slight maintenance overhead updating `.fsi` | Fixes F#'s `public`-by-default leak |
| `[<Struct>]` DU / `voption` / `[<Measure>]` | Hot numeric/domain kernels needing zero boxing and unit safety | Large recursive payload DUs (stack bloat) | Defensive copy warnings (`FS0052`) | Zero runtime cost for `[<Measure>]` |

Explicitly reject these in every ADR:

- `[-]` `Unchecked.defaultof<'T>` or throwing base64url GUID parses on untrusted input.
- `[-]` Leaving every helper/module `public` instead of `.fsi` files or explicit `internal`.
- `[-]` Calling `Range.To.Value` or `SingleOrDefault` unchecked on streaming inputs.
- `[-]` Adopting F# 11 / post-.NET 10 preview syntax inside production `.NET 8/9/10` projects.

## 3. Six-Phase Delivery Flow & Stop-Gates

`1. Frame -> 2. Boundary & .fsi Surface Gate -> 3. Railway / Web Build -> 4. Nullness, AOT & Security Audit -> 5. Hygiene + Tests -> 6. Ship`

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Frame | Confirm `.NET 8/9/10` TFM, F# `8/9/10` version, hosting (Giraffe, Falco, or C# host), AOT/trim needs, and C# interop boundary. | Scope card + TFM/AOT constraints recorded. |
| 2. Boundary & `.fsi` Surface Gate | Define `.fsi` signature files enforcing `internal` defaults, CLR-friendly `[<Extension>]` + `Task` surface, `[<Struct>]` DU / `[<Measure>]` numerics, and `WarningLevel=5` + `TreatWarningsAsErrors` + `FS0052`. | **GATE-1** approved before adding routes or public APIs. |
| 3. Railway / Web Build | Implement `inline` + `[<InlineIfLambda>]` `ResultCE`, applicative `Validation<'T,'E>` (`and!`), `taskResult {}` default, `ValueOption<'T>`, Giraffe `>=>`/`choose` or Falco endpoints, and chunked `SerializeToStreamAsync`. | Clean compile under `WarningLevel=5` + `FS0052`. |
| 4. Nullness, AOT & Security Audit | Enforce F# 9/10 `<Nullable>enable</Nullable>` + `Option.ofNull`, fail-closed auth/CSRF `403` chains, Kestrel `MaxRequestBodySize`, `%2F` decode safety, regex timeouts, and zero `MakeTuple` reflection on AOT paths. | **GATE-2** cleared for auth, CSRF, ReDoS, and AOT safety. |
| 5. Hygiene + Tests | Pass F# hygiene gate (zero `Unchecked.defaultof`, immutable DUs/records, zero-copy `voption`/`Span`/streaming, `.fsi` `internal` defaults), verify C# interop ergonomics, and run boundary/property tests. | All tests green; zero defensive-copy or `FS*` warnings. |
| 6. Ship | Verify `.NET <= 10` target cap, clean NuGet/service artifact, rollback tag, and hand off for independent Pass 2 read-only audit. | **GATE-3** approved before release. |

### Stop-Gates Requiring Explicit Confirmation

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (API & Interop Surface) | Exposing new `public` F# types/modules to C# consumers, opting into infix operators (`<!>`/`>>=`), or using `PrintfFormat` reflection routes on AOT heads. | Reviewed `.fsi` signature file, C# caller ergonomics check, and AOT compatibility decision. |
| **GATE-2** (Auth, Regex & Limits) | Modifying Auth/CSRF pipelines, adding `routex` regex routes, changing `MaxRequestBodySize`, or touching `ctx.GetService<'T>` / `warbler` deferral. | Fail-closed `403` proof, `TimeSpan` / `NonBacktracking` regex check, and `%2F` path-traversal test. |
| **GATE-3** (Release) | Publishing F# NuGet packages or deploying web services to production. | Clean `WarningLevel=5` build, zero post-.NET 10 TFMs, and independent read-only review sign-off. |

## 4. Retry Caps, Rollback & Sign-Off Template

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 (`Nullness, AOT & Security Audit`)
  and max **3** cycles in Phase 5 (`Hygiene + Tests`). After 3 failed cycles, stop
  and escalate with exact compiler/test diagnostics.
- **Zero Shortcuts**: Never add `Unchecked.defaultof<'T>`, suppress `FS0052`/nullness
  warnings globally, or skip Auth/CSRF handlers to pass a test.
- **Rollback**: Keep route contracts backwards-compatible and retain the previous
  signed release tag for immediate rollback.

```markdown
### Delivery Summary: F# (.NET <= 10)
- Target TFM: net8.0 | net9.0 | net10.0 | F#: 8 | 9 | 10 | Surface: Lib | Giraffe | Falco | Mixed
- Phase Reached: 1..6 | Status: [+] COMPLETE | [ ] AWAITING GATE-N | [-] ESCALATED
- Fix Cycles Used: Audit N/3 | Tests N/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Hygiene: Zero Unchecked.defaultof [ ] | StrictNullness [ ] | FS0052 [ ] | .fsi internal [ ]
- Next Step: Independent read-only Pass 2 audit against domain invariants
```

## 5. Per-Phase Exit Checklists

### Phase 1: Frame
- [ ] Target TFM strictly within `net8.0`, `net9.0`, or `net10.0` (zero preview flags).
- [ ] F# language version confirmed (`8`, `9`, or `10`); F# 9/10 strict nullness plan recorded.
- [ ] Hosting & interop topology mapped (library vs Giraffe vs Falco vs C# consumer host).
- [ ] Native AOT requirement checked against `PrintfFormat` `MakeTuple` reflection limits.

### Phase 2: Boundary & `.fsi` Surface Gate
- [ ] **GATE-1** approved before exposing new `public` types or opt-in infix operators.
- [ ] `.fsi` signature files enforce `internal` defaults over `public`-by-default behavior.
- [ ] `.fsproj` enables `<WarningLevel>5</WarningLevel>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<WarnOn>FS0052</WarnOn>`.
- [ ] Numeric units and hardware formats (`F8E4M3Fn`/`FNUZ`/`Q15`) wrapped in `[<Struct>]` DUs or `[<Measure>]`.
- [ ] CLR-friendly C# interop surface uses `[<Extension>]` + `Task`/`Result` without leaking operator modules.

### Phase 3: Railway / Web Build
- [ ] Custom `ResultCE` combinators marked `inline` with `[<InlineIfLambda>]`.
- [ ] `Using` `IDisposable` scopes kept outside hot inner loops.
- [ ] Boundary validation uses applicative `Validation<'T,'E>` (`and!`) without `O(N^2)` list append loops.
- [ ] Web/C#-interop paths default to `taskResult {}`; cold `asyncResult {}` reserved for ambient cancellation.
- [ ] Hot lookups/parsing use `ValueOption<'T>` and `ISpanParsable<'T>` / SRTP `tryParse`.
- [ ] Giraffe pipelines compose `>=>`, `choose`, `warbler`, and startup DI (or Falco `HttpContext -> Task`).
- [ ] JSON responses stream via `SerializeToStreamAsync` + `FsharpFriendlySerializer` with pinned options.

### Phase 4: Nullness, AOT & Security Audit
- [ ] **GATE-2** approved before modifying Auth/CSRF chains, `routex` regex routes, or body limits.
- [ ] `<Nullable>enable</Nullable>` active on F# 9/10; external `T | null` converted via `Option.ofNull`.
- [ ] Zero `Unchecked.defaultof<'T>` outside `byref` wrappers; zero unchecked `Nullable.Value` or throwing GUID parses.
- [ ] Auth/CSRF handler chains fail closed with `403`.
- [ ] Request limits enforced via Kestrel `MaxRequestBodySize` (not header-only `Content-Length`).
- [ ] Zero untimeouted regexes (ReDoS), zero raw `Accept` reflection, and explicit `%2F` path canonicalization.

### Phase 5: Hygiene + Tests
- [ ] Retry counter tracked (max 3 fix cycles before escalating).
- [ ] Nullability: zero `Unchecked.defaultof` escapes, `null!`, or unguarded `Option.get`/`Value`.
- [ ] Immutability: immutable DUs, records, and lists (`ResizeArray` confined to local builders only).
- [ ] Zero-copy: `voption`, `Span`/`ReadOnlySpan`, `[<Struct>]` DUs, and streaming JSON over full `byte[]`.
- [ ] Accessibility: `.fsi` files hide internal helpers; `public` reserved strictly for documented contracts.
- [ ] C# interop smoke test confirms ergonomic calls (`Task`, `[<Extension>]`, uncurried DTOs).
- [ ] Unit/property tests cover malformed `Range`/base64url, `%2F` routes, auth `403`, and applicative errors.

### Phase 6: Ship
- [ ] **GATE-3** approved before publishing packages or deploying services.
- [ ] Zero post-.NET 10 TFMs confirmed across `.fsproj` files.
- [ ] Rollback version tag pinned; ready for independent read-only Pass 2 audit.
