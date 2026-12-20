# 07. Gated Implementation Pipeline & RFC 2119 Style Rules

## Contents

- [1. 6-Phase Implementation Pipeline](#1-6-phase-implementation-pipeline)
- [2. HITL Hard Stop-Gates & Retry Caps](#2-hitl-hard-stop-gates--retry-caps)
- [3. Normative Style Rules (RFC 2119)](#3-normative-style-rules-rfc-2119)
- [4. Positive Replacement Table](#4-positive-replacement-table)
- [5. Sign-Off Summary Template](#5-sign-off-summary-template)

## 1. 6-Phase Implementation Pipeline

`1. Frame -> 2. Soundness & Numeric Gate -> 3. Resolver/Inference Build -> 4. Effect & Escape Audit -> 5. Property/Soundness Tests -> 6. Ship`

### Phase 1: Frame
- `[ ]` Target polymorphism model recorded (HM top-level vs. Remy levels vs.
  bidirectional checking).
- `[ ]` Advanced features scoped (HKT/`System F`, associated types, annotation
  budgets).
- `[ ]` Composition vs. inheritance decided (`OP_INHERIT` copy-down only for
  closed-world immutable classes).
- `[ ]` Nominal numeric types inventoried (`E4M3FN`, `E4M3FNUZ`, `E5M2`, `MX`,
  `Q15`/`Q31`).

### Phase 2: Soundness & Numeric Gate
- `[ ]` **GATE-1** approved before adding undecidable inference, projections,
  or open-world copy-down inheritance.
- `[ ]` Three-flavour variable model (`Meta`/`Skolem`/`Bound`) and trait
  coherence/termination rules specified.
- `[ ]` Scoped-label effect rows chosen (duplicate-safe, no lacks constraints).
- `[ ]` Perceus RC / `fip` / `fbip` acyclicity or backup-GC assumptions written.

### Phase 3: Resolver / Inference Build
- `[ ]` Static scope-resolution pass runs before type checking (O(1) lexical
  slots, self-init/duplicate/return/this checks).
- `[ ]` Union-find `TypeVar` (`Unbound`/`Link`/`Generic`) uses non-panicking
  `try_borrow_mut` compression.
- `[ ]` Occurs check expands synonyms first (`a ~ id<a>` no-op); binds `Meta`
  vars by deterministic ID after kind check.
- `[ ]` `generalise` runs strictly on top-level bindings OR gates on O(1) Remy
  levels.
- `[ ]` Speculative bidirectional checks (if enabled) use a full undo trail.

### Phase 4: Effect & Escape Audit
- `[ ]` **GATE-2** approved before changing `generalise` levels, skolem escape
  checks, or nominal numeric rules.
- `[ ]` `subsume` enforces rigid skolem escape checks (`runST` soundness).
- `[ ]` Row unification allocates fresh shared tail variables and preserves
  both closure flags `(closed1, closed2)`.
- `[ ]` Resume-kind lattice compiles `ResumeTail` ops via direct evidence
  passing and keeps pure numeric kernels direct-style.
- `[ ]` Zero implicit `E4M3FN`/`E4M3FNUZ`/`E5M2` coercions and zero
  unconstrained float branches in replayed durable workflows.

### Phase 5: Property / Soundness Tests
- `[ ]` Negative corpus asserts rejection of cyclic types, synonym-hidden
  cycles, skolem escapes, local-`let` leaks, and cross-format FP8 coercions.
- `[ ]` Shuffled AST/module traversal yields identical diagnostics.
- `[ ]` `fip`/`fbip` static checks (if enabled) pass zero-allocation assertions.

### Phase 6: Ship
- `[ ]` **GATE-3** approved before freezing diagnostic codes or shipping
  effect-lowering changes.
- `[ ]` Decidability boundaries, annotation rules, and numeric format ABI
  guarantees documented cleanly.
- `[ ]` Independent Pass 2 read-only audit completed.

## 2. HITL Hard Stop-Gates & Retry Caps

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** | Undecidable `System F`/HKT inference, abstract type projections, open-world `OP_INHERIT`, structural typing for invariant data | Written decidability/termination proof or annotation boundary |
| **GATE-2** | Changing `generalise` levels, relaxing skolem escape, altering FP8 nominal types, adding speculative rollback | Verified negative corpus rejecting ill-typed programs |
| **GATE-3** | Freezing diagnostic schemas or shipping effect-lowering changes | Regression corpus + Pass 2 read-only sign-off |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5;
  then stop and escalate with minimal counterexample ASTs.
- Keep effect-lowering CPS transforms behind a per-module flag for rollback.

## 3. Normative Style Rules (RFC 2119)

1. Unification engines **MUST** use mutable union-find cells with non-panicking
   opportunistic path compression.
2. Unification **MUST** expand type synonyms before the occurs check and
   **MUST** bind `Meta` variables in deterministic ID order.
3. Implementations **MUST** generalize only at top level or track O(1) Remy
   levels (`level`-free local `let` generalization **MUST NOT** be reused).
4. Rigid user annotations **MUST** separate `Meta`/`Skolem`/`Bound` and run an
   escape check in `subsume`.
5. Language designs **SHOULD** prefer coherent traits/typeclasses and
   composition over deep inheritance inside HM checkers.
6. Effect systems **SHOULD** use scoped-label rows with fresh-tail unification
   and **SHOULD** skip continuation capture for `ResumeTail` operations.
7. Compilers **MUST** run a static scope-resolution pass before checking.
8. Distinct numeric formats (`E4M3FN`, `E4M3FNUZ`, `E5M2`, `MX`, `Q15`)
   **MUST** use distinct nominal types with zero implicit coercions.
9. Durable replayed workflows **MUST NOT** branch on unconstrained floats.
10. Compiler helper passes **MUST** default to immutable AST/IR views, explicit
    `Result`/`Option` errors, and module-private visibility.

## 4. Positive Replacement Table

| Use This (Sound Pattern) | Instead Of (Unsound / Fragile Form) |
| --- | --- |
| Mutable union-find `TypeVar` + `try_borrow_mut` | Global substitution-map cloning on every unify |
| Synonym-expanded occurs check + ID-ordered bind | Skipping occurs check / arbitrary link order |
| Top-level-only gen or O(1) Remy levels | Level-free `generalise` on local `let` bindings |
| `Meta` / `Skolem` / `Bound` + `subsume` escape | Single conflated variable flavor |
| Scoped-label effect rows + fresh-tail unify | Unchecked effect sets / ad-hoc lacks hacks |
| Selective CPS (direct-style tail-resumptive ops) | Unconditional full continuation capture |
| Nominal `E4M3FN` / `E4M3FNUZ` / `E5M2` wrappers | Shared `u8` / `fp8` alias or implicit casts |
| Static scope-resolution pass (`O(1)` slot index) | Late runtime variable-name hash lookups |
| Integer/Activity replay workflow branches | Unconstrained FP branching in durable workflows |

## 5. Sign-Off Summary Template

```markdown
### Pipeline Summary: pl-types-and-effects
- Component: <resolver|unifier|effects|fip|numerics> | Host Lang: <lang>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: Audit <N>/3 | Tests <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Soundness: OccursCheck [ ] | Remy/TopLevel [ ] | SkolemEscape [ ] | NominalNumerics [ ]
```
