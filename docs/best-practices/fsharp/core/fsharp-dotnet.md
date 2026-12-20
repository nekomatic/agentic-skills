# F# (`.NET <= 10`) Engineering: Railway CEs, Giraffe & Interop

| Field | Value |
| --- | --- |
| **Domain** | `multi-language-engineering` (Subject C, `INV-020` Doc 1/4) |
| **Target Scope** | F# `8 / 9 / 10` on `.NET 8 / 9 / 10` exclusively (post-.NET 10 previews excluded) |
| **Side** | Server / Domain / Library / C#-Interop Shared |
| **Stage 4 Skills** | Active (platform-specific F# `.NET <= 10` skills planned in Step 6) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-020/01` (`P01`--`P16`) |
| **Upstream Subjects** | [type-systems-inference-and-effects.md](../../pl/compilers-types-vms/type-systems-inference-and-effects.md) (`BP-03`, `BP-09`), [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-01`, `BP-04`) |

---

## 1. Context & When to Apply

Use this guide when writing F# `8 / 9 / 10` domain libraries, ASP.NET Core / Giraffe web services, or mixed F#/C# solutions targeting **`.NET 8 / 9 / 10`**. It synthesizes **`INV-020` Slice 1 (`P01`--`P16`)** with **Subject A** type/state-machine theory and **Subject B** numeric/zero-copy precision invariants.

**Version & licensing guardrails**: Post-.NET 10 runtime-async preview targets are strictly excluded even where upstream repositories multi-target them. All snippets below are minimal, original, license-clean F# illustrations; upstream SHAs are recorded in `INV-020/01` (`FsToolkit.ErrorHandling` MIT, `Giraffe` Apache-2.0).

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | `inline` + `[<InlineIfLambda>]` zero-allocation `ResultCE` | `P01` (`FsToolkit/ResultCE.fs`) | Eliminates closure allocs in railway pipelines; exhaustive typed errors |
| `BP-02` | `[+]` | Applicative `Validation<'T,'E>` (`and!` / `MergeSources`) at API boundaries | `P02` (`FsToolkit/ValidationCE.fs`) | Returns all independent field errors in one round-trip; keeps `let!` for dependent steps |
| `BP-03` | `[+]` | `ResumableStateMachine` `taskResult {}` default vs cold `asyncResult {}` | `P03`, `P04`, Subject A | Single-CLR state machine perf + ASP.NET Core interop; reserve `async {}` for implicit cancellation |
| `BP-04` | `[+]` | F# 9/10 strict nullness (`<Nullable>enable</Nullable>`, `T \| null`) + `Option.ofNull` | `P05` (`FsToolkit/Nullness.fs`, `Option.fs`) | Blocks null leak across reflection/C# boundaries without requiring `'T : null` |
| `BP-05` | `[+]` | Struct `ValueOption<'T>` (`voption`), `<WarnOn>FS0052</WarnOn>` & SRTP `tryParse` | `P06` (`FsToolkit/ValueOption.fs`, `.fsproj`) | Zero-alloc hot parsing/lookups; catches accidental defensive struct copies at compile time |
| `BP-06` | `[+]` | Giraffe Kleisli `HttpHandler` (`>=>`), `choose` & fail-closed Auth/CSRF chains | `P08`, `P11` (`Giraffe/Core.fs`, `Auth.fs`, `Csrf.fs`) | Pre-compiled routing tree; declarative `403` fail-closed auth/CSRF guards |
| `BP-07` | `[+]` | Chunked `SerializeToStreamAsync`, `FsharpFriendlySerializer` & pooled streams | `P12` (`Giraffe/Json.fs`, `Middleware.fs`) | Avoids full `byte[]` buffering and supports F# DUs/options explicitly |
| `BP-08` | `[+]` | `.fsi` signature encapsulation, `internal` defaults & CLR-friendly C# interop | `P14` (`Giraffe/Middleware.fs`, `FsToolkit`) | Overrides F# `public`-by-default; speeds parallel builds; clean `[<Extension>]` + `Task` APIs |
| `BP-09` | `[+]` | `WarningLevel=5`, `TreatWarningsAsErrors` & `[<Struct>]` DU / `[<Measure>]` numerics | `P16`, Subject A `BP-09`, Subject B `BP-01`/`BP-04` | Enforces distinct `F8E4M3Fn`/`FNUZ`/`Q15` types and physical units with zero boxing |
| `CP-01` | `[ ]` | Low-priority `Source` extension modules & quarantined infix operators | `P07` (`FsToolkit/ResultCE.fs`, `TaskResultOp.fs`) | Improves inference cleanly; keep `<!>`/`>>=` opt-in for mixed C#/F# readability |
| `CP-02` | `[ ]` | Startup pre-evaluation vs `warbler` per-request deferral | `P09` (`Giraffe/Core.fs`) | Prevents frozen startup timestamps/state; prefer DI handlers over closure capture |
| `CP-03` | `[ ]` | `PrintfFormat` typed routes vs `EndpointRouting` reflection & `%2F` decode | `P10` (`Giraffe/FormatExpressions.fs`, `EndpointRouting.fs`) | Compile-time route arity safety, but `MakeTuple` reflection breaks Native AOT; watch `..%2F` |
| `CP-04` | `[ ]` | `ctx.GetService<'T>()` locator & header-based `Content-Length` limits | `P13` (`Giraffe/HttpContextExtensions.fs`, `RequestLimitation.fs`) | Throws at request time and misses chunked bodies; use startup DI + Kestrel `MaxRequestBodySize` |
| `AP-01` | `[-]` | `Unchecked.defaultof<'T>` outside `byref` wrappers, unchecked `Nullable.Value`/`ShortGuid` | `P15` (`FsToolkit`, `Giraffe/Streaming.fs`, `ShortGuid.fs`) | Breaks non-null invariants and throws on malformed `Range` or base64url inputs |
| `AP-02` | `[-]` | Untimeouted `routex` regexes & raw `Accept` header reflection | `P13`, `P15` (`Giraffe/Routing.fs`, `Negotiation.fs`) | Exposes ReDoS CPU exhaustion and unencoded header reflection in error bodies |
| `AP-03` | `[-]` | Adopting post-.NET 10 previews, `public` leakage & $O(N^2)$ `errs1 @ errs2` batches | `P02`, `P14`, repo policy | Violates `.NET <= 10` cap, bloats public ABI, and degrades large validation batches |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: `inline` + `[<InlineIfLambda>]` Zero-Allocation `ResultCE` (`P01`)

- **Why Best Practice**: Mark custom railway CE combinators (`Bind`, `Delay`, `Run`, `Combine`, `BindReturn`) as `member inline` with `[<InlineIfLambda>]` on lambda parameters so the F# compiler lowers `let!`/`return` chains to flat branching IL with **zero closure allocations**. Note that `Using` wraps `binder` inside an inner closure to guard `IDisposable.Dispose()` against `null` from C#, so keep `IDisposable` scopes outside hot inner loops.
- **Why Not Alternatives**: Non-inline builders allocate an `FSharpFunc<_,_>` object at every `let!` step.

```fsharp
// Original minimal inline Result CE combinator (zero closure allocation)
type SyncResultBuilder() =
    member inline _.Return(value: 'T) : Result<'T, 'E> = Ok value
    member inline _.Bind
 (input: Result<'T, 'E>, [<InlineIfLambda>] binder: 'T -> Result<'U, 'E>)
        : Result<'U, 'E> =
        match input with
        | Ok v -> binder v
        | Error e -> Error e
```

### `[+]` BP-02: Applicative `Validation<'T,'E>` (`and!`) at Boundaries (`P02`)

- **Why Best Practice**: Use `Validation<'T, 'E>` (`Result<'T, 'E list>`) with applicative `and!` (`MergeSources`) at HTTP DTO, form, and config boundaries so callers receive **every** independent error in one round-trip, then convert dependent steps back to short-circuiting `let!`.
- **Why Not Alternatives**: Monadic `let!` stops on the first failing field, forcing slow iterative retries by API clients.

```fsharp
// Original minimal applicative boundary validation example
let validateUser (email: string) (age: int) : Result<string * int, string list> =
    let e1 = if email.Contains "@" then Ok email else Error [ "Email missing '@'" ]
    let e2 = if age >= 18 then Ok age else Error [ "Age must be >= 18" ]
    match e1, e2 with
    | Ok m, Ok a -> Ok(m, a)
    | Error a, Error b -> Error(a @ b)
    | Error a, _ | _, Error a -> Error a
```

### `[+]` BP-03: `ResumableStateMachine` `taskResult {}` Default vs Cold `asyncResult {}` (`P03`, `P04`)

- **Why Best Practice**: Directly instantiating **Subject A's stackless state-machine model** on CLR, `FsToolkit`'s `taskResult {}` uses compiler-intrinsic `ResumableStateMachine<'Data>` (`[ <Struct>]` state data checking `IsResultError` without intermediate `Task` continuations, even supporting `for` over `IAsyncEnumerable<'T>` with early `Error` exit). Default to **`taskResult {}`** in ASP.NET Core / Giraffe / C#-interop layers (passing explicit `CancellationToken`); reserve cold **`asyncResult {}`** / `parallelAsyncValidation {}` for F#-native workflows needing ambient cancellation flow or deep async recursion.
- **Why Not Alternatives**: Converting repeatedly between `Async` and `Task` inside hot loops adds scheduling overhead; hand-rolling custom `ResumableCode` triggers `FS3513` complexity -- reuse `FsToolkit.ErrorHandling`.

### `[+]` BP-04: F# 9/10 Strict Nullness (`T | null`) & `Option.ofNull` (`P05`)

- **Why Best Practice**: Enable `<Nullable>enable</Nullable>` on `.NET 9 / 10` (F# 9/10) projects. Isolate TFM-conditional aliases (`IDisposable | null`) in one internal module when multi-targeting `.NET 8` / `netstandard2.0`. At CLR, JSON, and reflection boundaries, convert nullable values immediately with **`Option.ofNull`** (uses `Object.ReferenceEquals(value, null)` without requiring `'T : null`) so raw `| null` values never enter domain code.
- **Why Not Alternatives**: `Option.ofObj` constrains `'T : null`, failing to guard F# record types that occasionally receive `null` from deserializers or reflection.

### `[+]` BP-05: Struct `voption`, `<WarnOn>FS0052</WarnOn>` & SRTP `tryParse` (`P06`)

- **Why Best Practice**: Use `[<Struct>] ValueOption<'T>` (`ValueSome`/`ValueNone`) for hot parsing and lookup paths to avoid heap allocations. Enable **`<WarnOn>FS0052</WarnOn>`** in `.fsproj` to detect implicit defensive struct copies (the F# counterpart to C#'s `readonly struct` hygiene). Use SRTP (`static member TryParse`) or C# `IParsable<T>` for zero-cost generic parsing.
- **Why Not Alternatives**: Wrapping large structs (`> ~24` bytes) in `voption` copied repeatedly by value can cost more than heap-allocated `option<'T>`.

### `[+]` BP-06: Giraffe Kleisli `HttpHandler` (`>=>`) & Fail-Closed Auth/CSRF (`P08`, `P11`)

- **Why Best Practice**: Compose handlers with `>=>` (checking `ctx.Response.HasStarted`), `choose`, `earlyReturn`, and `skipPipeline`, letting `GiraffeMiddleware` pre-compile `handler earlyReturn` once at startup. Chain `requiresAuthentication >=> authorizeByPolicyName "Admin" >=> validateCsrfToken` declaratively (which fails closed with `403 Forbidden` on antiforgery exceptions) *after* ASP.NET Core `UseAuthentication()` and `UseAuthorization()`.
- **Why Not Alternatives**: Scattering imperative auth/CSRF checks inside individual handler bodies risks omission on new routes.

### `[+]` BP-07: Chunked Stream JSON, `FsharpFriendlySerializer` & Buffer Pooling (`P12`)

- **Why Best Practice**: Stream large JSON responses directly via `SerializeToStreamAsync` (`WriteJsonChunkedAsync`) rather than materializing full `byte[]` arrays, pool intermediate buffers with `RecyclableMemoryStreamManager`, and register `FsharpFriendlySerializer` (`JsonFSharpConverter` with pinned `JsonFSharpOptions`) explicitly so DU/option wire schemas stay stable across upgrades.
- **Why Not Alternatives**: Default `System.Text.Json` lacks idiomatic F# DU/option handling, and `SerializeToBytes` spikes LOH allocations on large payloads.

### `[+]` BP-08: `.fsi` Signature Encapsulation & CLR-Friendly C# Interop (`P14`)

- **Why Best Practice**: F# symbols default to **`public`**. Author **`.fsi` signature files** (or explicit `internal`/`private` modifiers) on library modules to lock down the ABI surface and unlock parallel incremental type checking. At C#-facing assembly boundaries, expose `[<Extension>]` static members (`app.Use...()` / `services.Add...()`), `Task<'T>`, `IReadOnlyList<'T>`, and plain DTO records instead of `FSharpAsync<'T>`, `FSharpList<'T>`, or curried multi-argument delegates.
- **Why Not Alternatives**: Exposing curried functions forces C# callers into nested `FSharpFunc<A, FSharpFunc<B, C>>` invocation boilerplate.

### `[+]` BP-09: `WarningLevel=5`, `TreatWarningsAsErrors` & Nominal Numeric DUs (`P16`)

- **Why Best Practice**: Set `<WarningLevel>5</WarningLevel>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<WarnOn>FS0052</WarnOn>` in `Directory.Build.props`. Model **Subject A** nominal numeric types (`BP-09`) and **Subject B** precision/saturation boundaries (`BP-01`, `BP-04`) using single-case **`[<Struct>]` DUs** and **`[<Measure>]` units** so distinct formats (`F8E4M3Fn`, `F8E4M3Fnuz`, `Q15`) and physical units (`ms`, `hz`) cannot mix at compile time with zero runtime boxing.

```fsharp
// Original minimal F# (.NET 10) nominal numeric + unit wrappers (zero boxing)
[<Struct>] type F8E4M3Fn   = private F8E4M3Fn of byte   // OCP/NVIDIA max 448, no Inf
[<Struct>] type F8E4M3Fnuz = private F8E4M3Fnuz of byte // AMD MI300 bias 8, NaN=0x80
[<Struct>] type Q15        = private Q15 of int16       // [-1, 1 - 2^-15]

[<Measure>] type ms
[<Measure>] type hz

let satAddQ15 (Q15 a) (Q15 b) : Q15 =
    let widened = int a + int b                         // No signed-overflow UB
    Q15 (int16 (max -32768 (min 32767 widened)))
```

### `[ ]` CP-01: Low-Priority `Source` Extensions & Quarantined Operators (`P07`)

- **Apply Only When**: Authoring a custom CE library needing overload-priority `Source` helpers in `[<AutoOpen>]` extension modules (inherent members win, reducing annotation noise) or opt-in infix operators (`<!>`, `<*>`, `>>=`) quarantined in a dedicated `.Operator` namespace.
- **Do NOT Apply When**: Working in mixed C#/F# teams where cryptic operators hurt readability; prefer `taskResult { let! ... and! ... }`.

### `[ ]` CP-02: Startup Pre-Evaluation vs `warbler` Per-Request Deferral (`P09`)

- **Apply Only When**: A Giraffe handler computes per-request values (`DateTimeOffset.UtcNow`, dynamic config, scoped state). Wrap construction in `warbler (fun _ -> ...)` or explicit `fun (next: HttpFunc) (ctx: HttpContext) -> ...`.
- **Do NOT Apply When**: Writing static constant responses (`text "ok"`), or when DI-injected request handler functions are cleaner than closure capture.

### `[ ]` CP-03: `PrintfFormat` Typed Routing vs `EndpointRouting` & `%2F` (`P10`)

- **Apply Only When**: Targeting JIT ASP.NET Core apps that benefit from compile-time `PrintfFormat` route template checking (`%i`, `%d`, `%O`).
- **Do NOT Apply When**: Publishing `.NET 10` **Native AOT** services (`EndpointRouting`'s `FSharpType.MakeTupleType` / `FSharpValue.MakeTuple` reflection breaks trimming/AOT and boxes value types -- use Minimal APIs with typed delegates instead). Also sanitize decoded `%2F -> /` parameters strictly before any path operation to block `..%2F` traversal.

### `[ ]` CP-04: `ctx.GetService<'T>()` Locator & Header-Based Body Limits (`P13`)

- **Apply Only When**: Prototyping internal endpoints where DI wiring happens incrementally.
- **Do NOT Apply When**: Shipping production APIs: `ctx.GetService<'T>()` fails at *request time* (`MissingDependencyException`) instead of startup (`ValidateOnBuild`), and `Content-Length` checks miss chunked transfer bodies while returning `406` instead of `411`/`413`. Pass dependencies from startup and enforce Kestrel **`MaxRequestBodySize`**.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: `Unchecked.defaultof<'T>` & Unchecked `Nullable.Value` / `ShortGuid` (`P15`)

- **What It Looks Like**: Returning or storing `Unchecked.defaultof<'T>` in domain types, calling `range.To.Value` without checking `HasValue`, or calling `ShortGuid.toGuid` directly on unvalidated user strings (`Giraffe/Streaming.fs` L70--L95, `ShortGuid.fs` L42--L46).
- **Why It Is a Bad Practice**: `Unchecked.defaultof` bypasses F# non-null safety and leaks `null`; unchecked `Nullable.Value`, `SingleOrDefault()`, and fixed-length base64url parsing throw unhandled runtime exceptions on attacker-controlled headers or URLs.
- **Replace With**: Restrict `Unchecked.defaultof` strictly to immediate `byref`/`out` interop variables; pattern-match `HasValue` / `Guid.TryParse` returning `Result` or `voption`.

### `[-]` AP-02: Untimeouted `routex` Regexes & Raw `Accept` Reflection (`P13`, `P15`)

- **What It Looks Like**: Compiling regex routes (`Giraffe/Routing.fs` L100--L102) without `matchTimeout` or `RegexOptions.NonBacktracking`, and echoing raw `Accept` headers verbatim in `406` error bodies (`Negotiation.fs` L35--L42).
- **Why It Is a Bad Practice**: Backtracking regexes allow CPU-exhaustion ReDoS on crafted URLs, and reflecting untrusted headers verbatim risks content-type confusion or injection in downstream clients/logs.
- **Replace With**: Pass explicit `TimeSpan` timeout or `RegexOptions.NonBacktracking`, and emit fixed canonical error messages with structured logging.

### `[-]` AP-03: Post-.NET 10 Previews, `public` Leakage & $O(N^2)$ List Concat (`P02`, `P14`)

- **What It Looks Like**: Targeting post-.NET 10 preview TFMs or runtime-async preview flags, omitting `.fsi` / `internal` modifiers on library internals, or repeatedly calling `errs1 @ errs2` across thousands of left-nested validation steps.
- **Why It Is a Bad Practice**: Violates the `.NET 8 / 9 / 10` support policy, permanently locks internal helpers into the public NuGet ABI, and turns large batch validation into $O(N^2)$ allocation churn.
- **Replace With**: Cap TFMs at `net8.0;net9.0;net10.0`, add `.fsi` signatures, and accumulate huge error batches with `ResizeArray<'E>` internally before freezing.

---

## 5. Production Hardening & Review Checklist

- [ ] `.fsproj` / `Directory.Build.props` sets `<WarningLevel>5</WarningLevel>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<WarnOn>FS0052</WarnOn>`, `<Nullable>enable</Nullable>` (F# 9/10), and caps TFMs at `net8.0;net9.0;net10.0` (`BP-04`, `BP-05`, `BP-09`, `AP-03`).
- [ ] Custom `Result`/railway CEs use `member inline` + `[<InlineIfLambda>]`; API boundaries use `Validation` (`and!`) with `ResizeArray` for large batches (`BP-01`, `BP-02`, `AP-03`).
- [ ] ASP.NET Core / C#-interop paths default to `taskResult {}` with explicit `CancellationToken` (`BP-03`).
- [ ] Nullable CLR/JSON values convert immediately via `Option.ofNull` / `ValueOption.ofNull` (`BP-04`).
- [ ] Giraffe pipelines compose `requiresAuthentication >=> authorizeByPolicyName >=> validateCsrfToken`, wrap dynamic handlers in `warbler`, and stream large JSON via `SerializeToStreamAsync` (`BP-06`, `BP-07`, `CP-02`).
- [ ] Public libraries use `.fsi` files, expose `[<Extension>]` + `Task` + plain DTOs to C#, and avoid `EndpointRouting` reflection on Native AOT apps (`BP-08`, `CP-03`).
- [ ] Zero `Unchecked.defaultof` outside `byref` wrappers, zero unchecked `Nullable.Value`/`ShortGuid` throws, explicit `NonBacktracking`/timeout on regex routes, and Kestrel `MaxRequestBodySize` enforced (`CP-04`, `AP-01`, `AP-02`).
- [ ] Distinct numeric formats (`F8E4M3Fn`/`FNUZ`/`Q15`) and units (`ms`/`hz`) use `[<Struct>]` single-case DUs / `[<Measure>]` (`BP-09`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P16`): `INV-020/01`
- Upstream Subjects A & B:
  - [type-systems-inference-and-effects.md](../../pl/compilers-types-vms/type-systems-inference-and-effects.md)
  - [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - `demystifyfp/FsToolkit.ErrorHandling @ d53b432` (MIT)
  - `giraffe-fsharp/Giraffe @ de8e841` (Apache-2.0)
