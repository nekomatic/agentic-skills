# Type Systems, Inference, Algebraic Effects & Nominal Numerics

| Field | Value |
| --- | --- |
| **Domain** | `compilers-types-and-vms` (Subject A, `INV-019` Slice 1) |
| **Target Scope** | Language-agnostic type-system design (Hindley-Milner, Remy levels, bidirectional checking, System F/HKT, traits/typeclasses, projections, composition vs inheritance, scoped-label effect rows, Perceus/`fip`/`fbip`, and nominal numeric formats) |
| **Side** | Shared (Compilers / Type Checkers / DSLs / Multi-Language Runtimes) |
| **Stage 4 Skills** | Active (platform-agnostic skills deferred to Subject A Stage 4) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-019/01` (`P01`--`P16`, Table 2A) |
| **Upstream Subject B** | [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (`BP-01`, `BP-04`, `CP-03`, `AP-01`, `AP-02`), [simd-vectorization-and-fast-approximations.md](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md) (`CP-02`) |

---

## 1. Context & When to Apply

Use this guide when designing or auditing a compiler front end, static DSL checker, query/shader IR type system, or effect/capability layer. It synthesizes **`INV-019` Slice 1 (`P01`--`P16`)** with **Subject B** hardware-arithmetic boundaries so numeric invariants (`E4M3FN` vs `E4M3FNUZ`, `satfinite` rounding, deterministic replay) are enforced by the type checker rather than by manual code review.

For bytecode VMs, compute-graph lowering, and resumable runtime representations (stackless async, fibers, CPS, verified frames), see the companion Subject A documents under `docs/best-practices/compilers-types-and-vms/`.

**License hygiene**: All snippets below are minimal, original, license-clean pseudocode and C#/Rust illustrations. Zero verbatim prose or illustrations are copied from `munificent/craftinginterpreters`; repository citations point strictly to static-inspection SHAs in `INV-019/01`.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Mutable union-find `TypeVar` (`Unbound`/`Link`/`Generic`) + opportunistic path compression | `P01` (`gleam/environment.rs`) | Near-linear unification without substitution maps; non-panicking `try_borrow_mut` under re-entrancy |
| `BP-02` | `[+]` | Synonym-expanded occurs check + deterministic variable-id binding order | `P02` (`gleam/type_.rs`, `koka/Unify.hs`) | Prevents infinite types and false synonym cycles (`a ~ id<a>`); traversal-independent errors |
| `BP-03` | `[+]` | Top-level-only generalisation or O(1) Remy levels for local polymorphism | `P03` (`gleam/analyse.rs`; Vytiniotis 2010) | Eliminates O(env) scans and local-let soundness traps; keeps diagnostics predictable |
| `BP-04` | `[+]` | Three-flavour variables (`Meta`/`Skolem`/`Bound`) + escape check in `subsume` | `P05` (`koka/Unify.hs`, `gleam/hydrator.rs`) | Guarantees rigid user signatures and `runST`-style encapsulation soundness |
| `BP-05` | `[+]` | Traits/typeclasses (coherence + termination) & composition over deep inheritance | `Table 2A`, `P12` (Wadler-Blott 1989) | Ad-hoc polymorphism with principal types; avoids fragile base classes and subtyping-in-HM pain |
| `BP-06` | `[+]` | Scoped-label row-polymorphic effect types + fresh-tail row unification | `P06`, `P14` (`koka/Unify.hs`; Leijen 2005/2014) | Decidable, inferred, duplicate-safe effect/capability rows without lacks constraints |
| `BP-07` | `[+]` | Resume-kind lattice + effect-directed selective monadic (CPS) lowering | `P07`, `P08` (`koka/AnalysisResume.hs`, `Monadic.hs`) | Tail-resumptive ops skip continuation capture; pure/numeric kernels stay zero-overhead direct-style |
| `BP-08` | `[+]` | Static scope-resolution pass before type checking or execution | `P13` (`craftinginterpreters/Resolver.java`) | Catches self-init/duplicate/`return`/`this` bugs statically; enables O(1) lexical slot indexing |
| `BP-09` | `[+]` | Nominal identity for data & distinct nominal types for numeric formats (`FP8`/`MX`/`Q`) | `P14`, `P16`, Subject B `BP-01`/`AP-02` | Turns `E4M3FN` vs `FNUZ` ABI bugs and unit mix-ups into compile-time type errors |
| `CP-01` | `[ ]` | Bidirectional expected-type checking (vs diagnostic-only speculative rollback) | `P04` (`gleam/expression.rs`; DK 2013/2021) | Removes lambda annotations and localizes errors; avoid partial rollback that retains links |
| `CP-02` | `[ ]` | Higher-kinded types (`System F`), associated types & type projections | `Table 2A` (Wells 1999; Rust/Scala 3) | Powerful generic APIs, but full F inference is undecidable and abstract projections can be unsound |
| `CP-03` | `[ ]` | Perceus precise RC + `fip`/`fbip` static in-place allocation contracts | `P09` (`koka/CheckFBIP.hs`; Lorenzen 2023) | Enforced zero-alloc paths for DSP/RT kernels; assumes acyclic immutable graphs or backup GC |
| `CP-04` | `[ ]` | Copy-down inheritance (`OP_INHERIT`) for closed-world immutable classes only | `P12` (`craftinginterpreters/vm.c`) | O(1) method lookup with no chain walk; silently freezes stale methods in open-world systems |
| `AP-01` | `[-]` | Level-free `generalise` reused on local `let` bindings or omitting the occurs check | `P02`, `P03` (`gleam/type_.rs`) | Unsound quantification accepts ill-typed programs; missing occurs check loops forever |
| `AP-02` | `[-]` | Structural typing for invariant-carrying data & implicit numeric/`FP8` coercions | `P14`, `P16`, Subject B `AP-02` | Conflates distinct entities and `E4M3FN`/`E4M3FNUZ`/`E5M2` bit encodings silently |
| `AP-03` | `[-]` | Unconstrained floating-point branching inside replayed durable workflows | `P15`, Subject B `AP-01`/`CP-02` | FMA/SIMD/`x87`/libm drift flips branches on replay, causing non-determinism failures |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Mutable Union-Find Type Variables with Opportunistic Compression (`P01`)

- **Why Best Practice**: Represent each type variable as a mutable cell with three states: `Unbound(id)`, `Link(type)`, and `Generic(id)` (Algorithm J style). Destructive linking avoids allocating and repeatedly applying global substitution maps, achieving near-linear unification in practice. Make path compression **opportunistic** (for example, `try_borrow_mut()` in Rust) so aliased cells during re-entrant unification never panic.
- **Why Not Alternatives**: Purely functional Algorithm W substitution maps copy type trees repeatedly, degrading on large generated expressions and IDE incremental checking.

```rust
// Original minimal union-find TypeVar skeleton with non-panicking path compression
enum TyVar { Unbound(u32), Link(Ty), Generic(u32) }

fn follow(cell: &std::cell::RefCell<TyVar>) -> Option<Ty> {
    match &*cell.borrow() {
        TyVar::Link(t) => Some(t.clone()),
        _ => None,
    }
}

fn compress(cell: &std::cell::RefCell<TyVar>, target: Ty) {
    if let Ok(mut slot) = cell.try_borrow_mut() {
        *slot = TyVar::Link(target); // Safe no-op if already borrowed
    }
}
```

### `[+]` BP-02: Synonym-Expanded Occurs Check & Deterministic ID Ordering (`P02`)

- **Why Best Practice**: Before linking `Unbound(id)` to `tp`, expand type synonyms first (`expand_syn(tp)`) and verify `id` does not occur free inside `tp`. If the expanded type equals the *same* variable (`a ~ id<a>`), treat it as a trivial no-op rather than a false infinite-type error. When unifying two `Meta` variables, order deterministically by variable ID (bind the younger/larger ID to the older/smaller ID) and check kinds before extending the substitution.
- **Why Not Alternatives**: Skipping synonym expansion falsely rejects legal transparent aliases; arbitrary tie-breaking makes error messages depend on AST traversal order.

### `[+]` BP-03: Top-Level-Only Generalisation or O(1) Remy Levels (`P03`)

- **Why Best Practice**: Either keep local `let` bindings monomorphic and call `generalise` **strictly** on top-level module definitions (where the environment contains zero monomorphic unknowns, as in Gleam and Vytiniotis et al. 2010), **or** tag every `Unbound` variable with a lexical **Remy level** and generalise only variables strictly deeper than the enclosing binding level.
- **Why Not Alternatives**: Scanning the entire environment's free variables on every `let` is O(env) and error-prone under incremental or nested inference.

```text
Original pseudocode: O(1) Remy-level gate before generalising a binding
  enter_level():  current_level += 1
  leave_level():  current_level -= 1
  generalise(ty): replace Unbound(id, lvl) with Generic(id) ONLY IF lvl > current_level
 (and on unify(var_a, ty_b), clamp every Unbound inside ty_b to min(lvl_b, lvl_a))
```

### `[+]` BP-04: Three-Flavour Variables (`Meta`/`Skolem`/`Bound`) & Escape Check (`P05`)

- **Why Best Practice**: Distinguish **solvable** `Meta` variables, **quantified** `Bound` variables (never unified directly), and **rigid** `Skolem` constants introduced when checking against user-annotated polymorphic signatures. Implement `subsume(actual, expected)` by skolemising `expected`, instantiating `actual`, unifying, and running a **skolem escape check** ensuring no skolem leaks into the substitution of any variable free in the environment.
- **Why Not Alternatives**: Omitting rigid/skolem distinction lets a function body silently specialise `fn id(x: a) -> a` to `Int -> Int`; omitting the escape check breaks `runST`-style region/capability encapsulation.

### `[+]` BP-05: Traits / Typeclasses & Composition Over Deep Inheritance (`Table 2A`, `P12`)

- **Why Best Practice**: Model ad-hoc polymorphism with **traits/typeclasses** (explicit instance declarations, coherence, and termination rules, compiled via dictionary passing or monomorphization) and model reuse via **composition plus interfaces/records**. This preserves principal types, local reasoning, and clean Hindley-Milner integration without subtyping blowup.
- **Why Not Alternatives**: Deep nominal inheritance hierarchies create fragile base classes, dispatch ambiguity, and poor interaction with global type inference (requiring specialised systems like MLsub).

### `[+]` BP-06: Scoped-Label Row-Polymorphic Effect Types (`P06`, `P14`)

- **Why Best Practice**: Attach structural effect/capability rows to function types (e.g., `(a) -> <exn,div|e> b`). Canonicalize rows by sorting labels while **keeping duplicate labels** (scoped labels, Leijen 2005), so nested handlers of the same effect stay sound without lacks constraints. Unify open rows by computing missing labels `ds1`/`ds2` on each side, linking each open tail to the opposite missing labels plus a **single fresh shared tail**, and raising `Infinite` if both tails share the same variable with non-empty `ds1`/`ds2`.
- **Why Not Alternatives**: Ad-hoc boolean flags or lacks-constrained rows fail to compose across generic higher-order callbacks or nested local handlers.

```text
Static note (INV-019/01 P06):
  In koka-lang/koka @ 60ccc01 src/Type/Unify.hs L433, the GT branch forwards
 (closed2, closed2) instead of (closed1, closed2) -- benign while unused, but
  preserve both sides' flags explicitly when implementing row-closure checks.
```

### `[+]` BP-07: Resume-Kind Lattice & Effect-Directed Selective CPS (`P07`, `P08`)

- **Why Best Practice**: Avoid paying continuation-capture overhead for every effect operation. Statically classify handler clauses on a **resume-kind lattice** (`ResumeNever < ResumeTail < ResumeScopedOnce < ResumeScoped < ResumeOnce < ResumeNormal`) with conservative fallback to `ResumeNormal` whenever `resume` escapes into a closure. Compile `ResumeTail` ops (state `get`/`put`, readers, loggers) as direct calls via an evidence vector with zero stack capture. Use effect rows to drive **selective monadic (CPS) translation**: pure/total functions remain direct-style machine code with zero continuation overhead (keeping Subject B SIMD/FMA kernels completely uncolored).
- **Why Not Alternatives**: Whole-program CPS allocates closures on every call and degrades tight numeric/DSP loops severely; manual coloring (`async`/`suspend`) pushes boilerplate onto every caller.

### `[+]` BP-08: Static Resolver Pass Before Type Checking or Execution (`P13`)

- **Why Best Practice**: Run an explicit lexical binding/resolution pass between parsing and type checking (or bytecode emission). Declare then define each local name, record lexical scope depths for O(1) slot indexing, and reject illegal constructs statically (reading a variable inside its own initializer, duplicate local names in one scope, top-level `return`, `this` outside a class, cyclic self-inheritance).
- **Why Not Alternatives**: Name-based lookup at runtime slows execution and hides subtle closure-capture bugs when later declarations shadow earlier ones.

### `[+]` BP-09: Nominal Identity for Data & Distinct Numeric Types (`P14`, `P16`, Subject B `BP-01`)

- **Why Best Practice**: Choose type identity per kind: **structural** for composable effect/capability rows (`BP-06`), **nominal** `(module, name, arity)` for domain data, opaque abstractions, and **numeric formats**. Provide separate operators or explicit rounding-named conversions (`satfinite`, `RNE`) with **zero implicit coercion** between `Int`, `Float`, `bf16`, `f16`, `f8E4M3FN`, `f8E5M2`, `f8E4M3FNUZ`, `MXFP4`, and fixed-point `Q` formats. This makes [Subject B `BP-01`/`AP-02`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) compiler-enforced rather than review-enforced.
- **Why Not Alternatives**: Aliasing all 8-bit floats to `uint8_t` or `fp8` permits silent `2x` bias mismatches and `NaN` corruption across NVIDIA/OCP vs AMD `MI300` targets.

```rust
// Original minimal nominal FP8 wrappers preventing implicit cross-format mixing
#[derive(Clone, Copy)] #[repr(transparent)] pub struct F8E4M3Fn(u8);   // OCP/NVIDIA, max 448, no Inf
#[derive(Clone, Copy)] #[repr(transparent)] pub struct F8E4M3Fnuz(u8); // AMD MI300, bias 8, NaN=0x80

// No implicit From<F8E4M3Fn> for F8E4M3Fnuz; caller names rounding/saturation explicitly:
pub fn convert_e4m3fn_to_fnuz_satfinite(v: F8E4M3Fn) -> F8E4M3Fnuz {
    let _ = v;
    unimplemented!("decode -> f32 -> clamp +/-240 -> encode with satfinite & preserve NaN")
}
```

### `[ ]` CP-01: Bidirectional Expected-Type Checking (`P04`)

- **Apply Only When**: Designing ergonomics for lambdas, records, or callback DSLs where callers expect omitted parameter annotations (`list.map(xs, fn(x) { x.name })`).
- **Do NOT Apply When**: Relying on ad-hoc speculative passes that save/restore *diagnostics only* without rolling back union-find mutations or bounding repeated inference (see Gleam issue `#3899`, where nested `use` caused `2^N` duplicate diagnostics and still re-infers arguments twice).
- **Why Conditional**: True check/synth bidirectional modes (`check(expr, expected)` vs `synth(expr)`) localize errors cleanly with linear work, whereas speculative re-inference requires an explicit union-find undo trail to avoid hidden exponential work or stale links.

### `[ ]` CP-02: Higher-Kinded Types (`System F`), Associated Types & Projections (`Table 2A`)

- **Apply Only When**: Library authors need container-polymorphic abstractions (`Functor`/`Monad`, generic tensor backends) or type-level functions (`Iterator::Item`, `associatedtype`) with strict coherence and cycle-rejection rules.
- **Do NOT Apply When**: Expecting global annotation-free inference (full `System F` inference is undecidable, Wells 1999) or exposing unconstrained abstract type projections `T#U` (unsound with abstract type members; removed for abstract types in Scala 3).
- **Why Conditional**: HKT and associated types significantly raise specification, diagnostic, and compile-time complexity; use explicit rank-1 generics and traits first unless your domain genuinely requires type constructors as parameters.

### `[ ]` CP-03: Perceus Precise RC + `fip`/`fbip` Static In-Place Contracts (`P09`)

- **Apply Only When**: Immutable functional or DSP/real-time paths (Subject E) that benefit from compiler-enforced zero-allocation (`fip`) or no-new-allocation (`fbip`) guarantees using explicit `Own` vs `Borrow` parameter modes and constructor reuse analysis.
- **Do NOT Apply When**: General object-oriented runtimes with arbitrary mutable cyclic object graphs unless paired with a cycle collector or backup tracing GC.
- **Why Conditional**: `fip`/`fbip` turns fragile optimizer behavior into a checked contract (analogous to `.NET` `ref struct`/`Span<T>` + allocation analyzers), but rejects unsupported constructs such as allocating closures or unannotated nested functions inside `fip` code.

### `[ ]` CP-04: Copy-Down Inheritance (`OP_INHERIT`) for Closed-World Classes (`P12`)

- **Apply Only When**: A scripting or embedded VM whose classes are permanently immutable after declaration, where copying superclass methods into the subclass table yields O(1) lookup with zero superclass chain walk.
- **Do NOT Apply When**: Open-world languages allowing runtime patching, extensions, or late class mutation (Ruby, Python, JS prototypes), where snapshotting silently freezes stale method definitions.
- **Why Conditional**: Prefer composition + traits (`BP-05`) for new language designs; use late-bound delegation with inline caches if open-world inheritance is required.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Level-Free `generalise` on Local `let` & Missing Occurs Check (`P02`, `P03`)

- **What It Looks Like**: Turning every remaining `Unbound` variable into `Generic` inside a local `let` binding without checking Remy levels or environment free variables, or skipping the occurs check during unification.
- **Why It Is a Bad Practice**: Quantifying an `Unbound` variable captured from an enclosing scope produces a bogus polymorphic type (for example, `f : forall a b. a -> b`), letting callers use the same local parameter as both `Int` and `String`. Omitting the occurs check allows cyclic graphs like `a := List(a)` that hang type traversal.
- **Replace With**: Restrict level-free `generalise` strictly to top-level definitions (`BP-03`), or add O(1) Remy levels; always run synonym-expanded occurs check (`BP-02`).

### `[-]` AP-02: Structural Invariant-Carrying Data & Implicit Numeric/`FP8` Coercions (`P14`, `P16`)

- **What It Looks Like**: Accepting `{ id: number }` structurally for distinct domain entities, or allowing implicit widening/bit-reinterpretation between `Int`/`Float`, `f8E4M3FN`/`f8E4M3FNUZ`/`f8E5M2`, or `Q16.16`/`i32`.
- **Why It Is a Bad Practice**: Structural coincidence bypasses domain invariants (e.g., passing an `OrderId` where a `UserId` is expected). Implicit numeric conversions hide rounding loss and permit silent `2x` bias shifts and `-0.0 -> NaN` corruption across hardware targets ([Subject B `AP-02`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)).
- **Replace With**: Nominal `(module, name, arity)` types for entities and distinct nominal numeric wrappers with explicit rounding-named conversions (`BP-09`).

### `[-]` AP-03: Floating-Point Decisions Inside Replayed Durable Workflows (`P15`)

- **What It Looks Like**: Calling `Math.Exp`, FMA reductions, or SIMD-width-dependent floating-point comparisons (`if (score > threshold)`) directly inside an event-sourced orchestrator function (Temporal, Azure Durable Functions, Dapr Workflow).
- **Why It Is a Bad Practice**: Event-sourced replay re-executes workflow code from history across worker upgrades, CPUs, and builds. FMA contraction ([Subject B `CP-02`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)), `-ffast-math` reassociation / `x87` spills ([Subject B `AP-01`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)), and libm ULP differences can flip a branch on replay, triggering hard non-determinism errors or silent divergence.
- **Replace With**: Execute floating-point scoring inside recorded **Activities**, or evaluate replay branch conditions using bit-exact integer / fixed-point units (`long scoreMicros`, [Subject B `BP-04`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)).

```csharp
// Original minimal C# example: keep float math out of replayed workflow branches
internal sealed record CreditDecision(bool Approved, long ScoreMicros);

internal static class WorkflowDecision
{
    public static CreditDecision Evaluate(long scoreMicros, long thresholdMicros) =>
        new(scoreMicros > thresholdMicros, scoreMicros); // Bit-exact across CPUs/builds
}
```

---

## 5. Production Hardening & Review Checklist

- [ ] Union-find `TypeVar` cells handle re-entrant borrows without panicking and compress links opportunistically (`BP-01`).
- [ ] Occurs check expands type synonyms first and orders `Meta` variable bindings deterministically by ID (`BP-02`).
- [ ] `generalise` is either provably restricted to top-level definitions or gated by O(1) Remy levels (`BP-03`, `AP-01`).
- [ ] User-annotated polymorphic signatures introduce rigid `Skolem` variables and enforce the escape check in `subsume` (`BP-04`).
- [ ] Effect/capability rows use scoped labels, fresh shared tails, and terminate on self-referential extension (`BP-06`); row-closure flags preserve both sides.
- [ ] Tail-resumptive effect handlers skip continuation capture via resume-kind analysis, and total code stays direct-style (`BP-07`).
- [ ] A static scope resolver runs prior to checking/execution, catching self-init and shadowing errors (`BP-08`).
- [ ] Numeric formats (`E4M3FN`, `E4M3FNUZ`, `E5M2`, `MXFP4`, `Q`-format) are distinct nominal types with explicit rounding-named conversions (`BP-09`, `AP-02`).
- [ ] Bidirectional speculative inference either uses proper `check`/`synth` modes or rolls back union-find mutations via a trail (`CP-01`).
- [ ] Event-sourced durable workflow branches never compute floating-point expressions directly during replay (`AP-03`).
- [ ] **Downstream handoff verified**:
  - **Subject A Doc 2/3** (compute graphs & VMs): effect rows mark pure fusible regions; nominal numeric types survive lowering to FP8/MX IR dialects.
  - **Subject C** (F#/JVM/C/C++/Rust/Python): map HM value restriction (F#), traits + associated types (Rust), and custom DSL checkers to `BP-01`--`BP-04`.
  - **Subject E** (audio DSP): apply `fip`/`fbip`-style zero-alloc contracts (`CP-03`) and direct-style lowering (`BP-07`) on real-time callbacks.

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P16`, Table 2A): `INV-019/01`
- Upstream Subject B numeric references:
  - [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [simd-vectorization-and-fast-approximations.md](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
  - `gleam-lang/gleam @ 5f51026` (Apache-2.0)
  - `koka-lang/koka @ 60ccc01` (Apache-2.0)
  - `munificent/craftinginterpreters @ 795e23c` (MIT code only; prose/illustrations excluded)
- Seminal papers & docs: Damas & Milner (1982), Remy (1992), Vytiniotis et al. (2010), Dunfield & Krishnaswami (2013, 2021), Wadler & Blott (1989), Leijen (2005, 2014), Plotkin & Pretnar (2009/2013), Xie & Leijen (2021), Reinking et al. (2021), Lorenzen et al. (2023), Wells (1999), Temporal & Azure Durable Functions determinism specs.
