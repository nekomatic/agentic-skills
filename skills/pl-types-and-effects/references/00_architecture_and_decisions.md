# 00. Architecture Intake & Decision Matrix

## Contents

- [1. Hard Intake Gate](#1-hard-intake-gate)
- [2. Socratic Intake Questions](#2-socratic-intake-questions)
- [3. Trade-Off Matrix](#3-trade-off-matrix)
- [4. Anti-Patterns to Reject Explicitly in ADR](#4-anti-patterns-to-reject-explicitly-in-adr)

## 1. Hard Intake Gate

- Do **not** scaffold AST type nodes, unification engines, effect handlers, or
  trait solvers until Questions 1--6 are answered and the 1-page ADR
  (`assets/adr-template.md` at the skill root) is explicitly approved.
- Flag unsound combinations early: dropping the occurs check without
  iso-recursive rules, mixing unchecked ambient exceptions with claimed pure
  effect rows, or unbounded backtracking constraint solvers.

## 2. Socratic Intake Questions

1. **Inference Discipline (HM vs. Bidirectional)**: Do you need full principal
   Hindley-Milner (`HM`) inference with annotations optional everywhere, or
   bidirectional checking (`check` / `synth`) to support subtyping, higher-rank
   types, and local error messages?
2. **Error Quality & Unification Safety**: Will unification enforce an explicit
   **occurs check** (rejecting infinite cyclic types) and track source spans and
   provenance for diagnostics instead of raw type-variable dumps?
3. **Nominal vs. Structural Data**: Should domain records/ADTs carry
   **nominal** identity (preventing accidental swaps of `UserId` vs. `OrderId`),
   with structural rows/protocols reserved strictly for open polymorphism or
   interop?
4. **Effect Representation**: Will side effects (`IO`, `Error`, `State`, `Async`)
   use explicit **algebraic effect rows**, typed error unions / `Result`,
   capability parameters, or unchecked ambient exceptions?
5. **Polymorphism & Coherence**: Are generics/traits resolved statically
   (monomorphization / dictionary passing) with orphan-coherence rules, or do
   you require higher-kinded types (`HKT`) / defunctionalized encodings?
6. **Gradual / Escape-Hatch Boundary**: If interoperating with untyped code or
   FFI, where is the **single explicit trust boundary** validating dynamic
   values before entering the typed core?

## 3. Trade-Off Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **Bidirectional Typing** (`check`/`synth`) | Supporting subtyping, records, higher-rank types, or sharp IDE errors | Requiring zero annotations on deeply nested lambdas | Requires strategic annotation sites | Predictable linear error localization |
| **Hindley-Milner (`HM` + Let-Poly)** | Small ML-like DSLs wanting principal types with minimal annotations | Heavy OOP subtyping or dependent/higher-rank extensions | Exponential worst-case let-polymorphism; non-local errors | Strong principal-type guarantee |
| **Nominal ADTs + Structural Rows** | Domain correctness (distinct IDs/units) plus open protocol boundaries | Pure untyped bag-of-fields scripting | Over-engineering tiny internal helpers | Strongest invariant safety |
| **Algebraic Effect Rows** | Tracking `IO`/`Error`/`State`/`Async` statically and mocking via handlers | Teams expecting zero effect-annotation ceremony | Effect-row polymorphism complexity in generics | Composable pure core + testable shells |
| **Typed `Result`/`Raise` Errors** | Practical production languages (Rust/F#/Kotlin/C#) without full effect rows | Swallowing errors via unchecked ambient throws | Nested wrapping without sugar (`?`/`CE`/`bind`) | Low learning curve, AOT-friendly |
| **Static Trait / Typeclass Coherence** | Compile-time dispatch with predictable global instances | Allowing conflicting orphan instances silently | Expressiveness limits without newtype wrappers | Deterministic resolution |

## 4. Anti-Patterns to Reject Explicitly in ADR

- `[-]` Skipping the occurs check in HM unification without explicit
  recursive-type rules (non-termination / unsoundness).
- `[-]` Claiming pure functions while allowing ambient unchecked I/O or global
  mutable state.
- `[-]` Leaking dynamic `any`/`object` types past the ingress boundary into the
  typed core.
- `[-]` Emitting cryptic raw unification-variable IDs without source spans and
  expected-vs-actual hints.
