---
name: pl-types-and-effects
description: >-
  Design, implement, and verify language-agnostic static type checkers,
  inference engines, algebraic effect systems, scope resolvers, and nominal
  numeric format boundaries. USE FOR: Hindley-Milner union-find TypeVar cells,
  synonym-expanded occurs checks, Remy levels, bidirectional check and synth
  modes, Meta Skolem Bound escape checks, coherent traits and HKT, scoped-label
  effect rows, resume-kind selective CPS, Perceus fip and fbip contracts, nominal
  FP8 MXFP4 Q-format wrappers, and FP domain modeling laws. DO NOT USE FOR:
  compute-graph IRs, e-graphs, MLIR, or bytecode VMs, standalone read-only type
  audits, deterministic static gate scripts, or host-language app frameworks.
license: MIT
compatibility: "Language-agnostic compiler and DSL front-end guidance (Rust, OCaml, Haskell, C#, Scala, Go, Python); passive reference skill"
metadata:
  style: tech
  domain: pl-types-and-effects
---

# Programming Language Type Systems, Inference & Algebraic Effects

This collective skill consolidates the platform-agnostic type-checker, inference,
algebraic effect, lexical resolution, ownership/reuse, nominal numeric safety,
and functional domain-modeling guidance needed to design, build, and harden
programming-language front ends, typed DSLs, and intermediate representations.

## How to Use This Skill

1. Confirm the target language surface: annotation budget (minimal HM vs.
   bidirectional), polymorphism scope (top-level only vs. local `let`), effect
   strategy (scoped-label rows vs. typed `Result`), and external untyped/FFI
   ingress boundaries.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For minimal wiring shapes across Rust and Python, inspect the matching folder
   under [examples/README.md](examples/README.md).
4. Before declaring any type-checker, effect-handler, or numeric-format change
   complete, walk the **Pre-Flight Checklist** at the end of this file.

## Soundness & Design Boundary

These invariants apply to every reference, template, and example in this
package regardless of host implementation language:

- **Soundness is non-negotiable.** Every unification engine must enforce a
  synonym-expanded occurs check (unless iso-recursive types are explicitly
  specified and termination-guarded) and prevent rigid skolem variables from
  escaping their quantifier scope.
- **Keep data nominal and effects structural.** Model domain IDs, entities, and
  hardware numeric formats (`E4M3FN`, `E4M3FNUZ`, `E5M2`, `MXFP4`, `Q15`/`Q31`)
  nominally with zero implicit bit-level coercion. Reserve structural rows for
  composable algebraic effects and capabilities.
- **Separate pure math from effectful orchestration.** Drive monadic/CPS
  lowering from inferred effect rows so pure numeric/DSP/SIMD kernels remain
  direct-style. Keep floating-point branches out of replayed durable workflows.
- **Deterministic diagnostics.** Bind `Meta` variables in deterministic ID order,
  preserve source spans, and report expected vs. inferred types instead of raw
  solver variable dumps.

Read [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md)
for the Socratic intake questions, trade-off matrix, and ADR template before
starting a new language or typed IR design.

## Mental Model (6 Invariants You Must Hold)

1. **Three-state union-find variables beat cloned substitution maps.** Model
   inference variables as mutable `Unbound(id, level)`, `Link(ty)`, and
   `Generic(id)` cells. Collapse chains opportunistically (`try_borrow_mut` in
   Rust) so aliased re-entrant unification never panics.
2. **Polymorphism requires top-level restriction or Remy levels.** Level-free
   `generalise` is sound *only* on module top-level definitions. Applying it to
   local `let` bindings quantifies outer monomorphic unknowns and accepts
   unsound programs.
3. **Three variable flavors guard higher-rank signatures.** Separate solvable
   `Meta`, rigid `Skolem`, and quantified `Bound` variables. Every `subsume`
   check must verify no `Skolem` leaks into free environment variables.
4. **Scoped-label rows eliminate lacks constraints.** Sort effect labels
   canonically while retaining duplicates so nested handlers of the same effect
   remain sound. Unify open rows with one fresh shared tail variable and reject
   self-referential tails (`Infinite`).
5. **Tail-resumptive handlers pay zero continuation cost.** Classify clauses on
   the resume-kind lattice (`ResumeNever < ResumeTail < ... < ResumeNormal`).
   Compile `ResumeTail` ops via direct evidence-vector calls; reserve CPS
   capture for non-tail or multi-shot handlers.
6. **Hardware numeric encodings are distinct nominal types.** `F8E4M3Fn`
   (OCP/NVIDIA, max `448`, no `Inf`) and `F8E4M3Fnuz` (AMD MI300, bias `+1`,
   `NaN=0x80`) share a byte width but differ semantically; raw reinterpretation
   silently corrupts values and `-0.0`.

## Capability Index

Use this section as a router. Start with the single most specific reference
below, then add a companion only when a task crosses that boundary.

- [00_architecture_and_decisions.md](references/00_architecture_and_decisions.md):
  Socratic architecture intake (6 questions), trade-off matrix (HM vs.
  bidirectional, nominal vs. structural, effect rows vs. `Result`), and
  anti-patterns to reject before coding.
- [01_hm_unification_and_remy_levels.md](references/01_hm_unification_and_remy_levels.md):
  Mutable union-find `TypeVar` (`Unbound`/`Link`/`Generic`), opportunistic
  non-panicking path compression, synonym-expanded occurs check, deterministic
  ID binding order, and top-level vs. O(1) Remy-level generalization.
- [02_bidirectional_skolems_traits_and_hkt.md](references/02_bidirectional_skolems_traits_and_hkt.md):
  Bidirectional `check`/`synth` modes, undo-trail discipline vs. speculative
  re-inference, `Meta`/`Skolem`/`Bound` separation, `subsume` escape check,
  trait/typeclass coherence, associated types, HKT/`System F` bounds, and
  composition vs. closed-world copy-down inheritance.
- [03_effect_rows_and_selective_cps.md](references/03_effect_rows_and_selective_cps.md):
  Canonical sorted scoped-label effect rows, duplicate-safe nested handlers,
  shared-tail row unification with explicit closure flags, resume-kind lattice,
  evidence passing, and selective monadic/CPS lowering.
- [04_perceus_fbip_and_scope_resolver.md](references/04_perceus_fbip_and_scope_resolver.md):
  Dedicated static scope-resolution pass (declare-then-define, O(1) lexical
  slots, illegal self-init/return/this checks), Perceus `Own`/`Borrow` RC,
  constructor reuse tokens, `fip`/`fbip` contracts, and cycle-GC boundaries.
- [05_nominal_numerics_and_replay_determinism.md](references/05_nominal_numerics_and_replay_determinism.md):
  Nominal identity for domain entities and `FP8`/`MXFP4`/`Q` numeric formats,
  explicit `satfinite`/`RNE`/`round_odd` conversions, and replay-safe integer
  branching for event-sourced durable workflows.
- [06_fp_domain_modeling_and_laws.md](references/06_fp_domain_modeling_and_laws.md):
  Smart constructors, making illegal states unrepresentable, railway error
  tracks, persistence ignorance, and algebraic-law checklists (`Semigroup`,
  `Monoid`, `Semilattice`, `Functor`, `Applicative`, `Group`).
- [07_pipeline_and_style_rules.md](references/07_pipeline_and_style_rules.md):
  Gated 6-phase implementation pipeline (Frame through Ship), HITL stop-gates,
  retry caps, RFC 2119 normative style rules, and positive replacement table.

## Bundled Templates & Worked Examples

- Architecture record template: [assets/adr-template.md](assets/adr-template.md)
  (1-page MADR ADR with EARS + RFC 2119 clauses and sign-off gate).
- Worked skeletons: [examples/README.md](examples/README.md)
  - `examples/hm_unifier/unify_skeleton.rs`: Three-state union-find `TyVar`,
    `try_borrow_mut` compression, synonym-expanded occurs check, Remy level
    clamp, and deterministic ID link order.
  - `examples/effect_rows/row_unify.py`: Canonical sorted scoped-label row
    unification with duplicate preservation, explicit closure flags, and
    resume-kind lattice classification.
  - `examples/nominal_numerics/fp8_wrappers.rs`: Nominal `F8E4M3Fn`,
    `F8E4M3Fnuz`, and `F8E5M2` transparent wrappers with explicit `satfinite`
    conversion boundary and replay-safe integer workflow decision.

## Common Task Workflows

1. **New DSL or typed IR**: Complete Questions 1--6 in
   `00_architecture_and_decisions.md`, fill `assets/adr-template.md`, and obtain
   sign-off before implementing AST type nodes.
2. **Debugging unsound inference or cryptic errors**: Inspect `01` (Remy levels
   and occurs check) and `02` (skolem escape and check-mode propagation); add a
   minimal ill-typed regression test before changing solver code.
3. **Adding algebraic effects to an existing language**: Follow `03` for
   scoped-label rows and tail-resumptive evidence passing; keep total numeric
   paths direct-style.
4. **Hardening hardware numeric & workflow boundaries**: Apply `05` to replace
   shared `u8`/`fp8` aliases with nominal wrappers and isolate float math into
   recorded Activities outside replayed orchestrators.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Architecture ADR signed off when introducing HKT, projections, effect rows,
  or copy-down inheritance.
- [ ] Static scope-resolution pass runs before type checking and computes O(1)
  lexical coordinates (rejecting self-init, duplicate locals, invalid
  `return`/`this`, and cyclic inheritance).
- [ ] Union-find `TypeVar` uses `Unbound`/`Link`/`Generic` with non-panicking
  opportunistic compression.
- [ ] Occurs check expands type synonyms first (`a ~ id<a>` is a no-op) and
  binds `Meta` variables deterministically by ID after checking kinds.
- [ ] `generalise` runs strictly on top-level bindings OR gates on O(1) Remy
  levels (`lvl > current_level`).
- [ ] `subsume` separates `Meta`/`Skolem`/`Bound` and runs a skolem escape
  check; speculative bidirectional checks roll back links via an undo trail.
- [ ] Effect rows sort labels while keeping duplicates, unify open tails with a
  fresh shared tail variable, preserve both closure flags, and route
  `ResumeTail` ops through direct evidence passing.
- [ ] Distinct nominal types guard `E4M3FN`, `E4M3FNUZ`, `E5M2`, `MXFP4`, and
  `Q` formats with explicit rounding-mode conversions.
- [ ] Zero unconstrained floating-point branching inside replayed durable
  workflows; `fip`/`fbip` contracts verify acyclicity or cycle collection.
- [ ] Negative soundness corpus passes (cycles, synonym-hidden cycles, skolem
  escapes, local-`let` generalization leaks, cross-format FP8 coercions) and
  diagnostics stay identical under shuffled traversal order.
- [ ] For an independent read-only audit or deterministic AST/text linting, run
  the paired review and gate checks against the completed change.

## Conventions Used Across This Skill

- **HM**: Hindley-Milner type inference with let-polymorphism.
- **HKT**: Higher-kinded types (type constructors abstracted as parameters).
- **FIP / FBIP**: Functional In-Place / Functional But In-Place reuse contracts.
- **EARS**: Easy Approach to Requirements Syntax (Ubiquitous, Event-Driven,
  Where clauses paired with RFC 2119 keywords).
- All code examples are minimal original skeletons illustrating invariants;
  they are not standalone buildable compiler crates.
