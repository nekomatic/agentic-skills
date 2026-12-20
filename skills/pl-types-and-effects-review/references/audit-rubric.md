# PL Type Systems, Inference & Effects Audit Rubric

## Severity Rules

- **`BLOCK`**: Soundness holes (occurs check, local `let` generalization, skolem escape), non-deterministic durable replay, or silent cross-format numeric type confusion.
- **`CONCERNS`**: Unclean speculative rollback, excessive inheritance depth, missing lexical resolver pass, or unverified RC/FIP claims.
- **`INFO`**: Verified best-practice controls worth noting in Pass 2.

## Rule Catalog

### -- Missing / Shallow Occurs Check (`BLOCK`)
- **Look for**: `bind(var, ty)` writing a `Link(ty)` without recursively checking whether `var` appears free inside `ty` (or skipping type-synonym expansion such as `id<a>`).
- **Compensating control**: Explicit equirecursive type mode documented and termination-guarded.
- **Fix**: Expand synonyms during occurs check; bind using canonical ID ordering with path compression.

### -- Level-Free Local `let` Generalization (`BLOCK`)
- **Look for**: Calling `generalise(env, ty)` on nested local `let` bindings without comparing Remy region levels against enclosing free type variables.
- **Compensating control**: Restricting polymorphism strictly to top-level definitions (`gleam`-style).
- **Fix**: Generalize only at top-level items, or track monotonic integer levels per `let` scope.

### -- Skolem Escape Across `subsume` (`BLOCK`)
- **Look for**: Unifying a universally quantified `Skolem` variable with an outer `Meta` variable created before the quantifier entered scope.
- **Fix**: Separate `Meta` / `Skolem` / `Bound` flavors and reject outer meta occurrences before instantiating or closing scope.

### -- Floating-Point Branching in Replayed Durable Workflows (`BLOCK`)
- **Look for**: `if (score > 0.7)` or `Math.Pow`/`Exp` driving control flow directly inside deterministic workflow replay code.
- **Fix**: Move float calculations into side-effecting Activities or use fixed-point/integer thresholds for replay decisions (cross-ref Subject B).

### -- Implicit Coercion Across Distinct `FP8`/`MX` Numeric Formats (`BLOCK`)
- **Look for**: Passing raw `uint8` / `byte[]` or shared `"fp8"` aliases interchangeably across `E4M3FN`, `E5M2`, `E4M3FNUZ`, and `MXFP4`.
- **Fix**: Define distinct nominal wrapper types per encoding with explicit checked conversion functions (`satfinite`).

### -- Speculative Inference Leaking Unification Links (`CONCERNS`)
- **Look for**: Retrying bidirectional lambda checking while rolling back diagnostics only (leaving mutated `Link` entries and paying double inference work).
- **Fix**: Use an undo trail for unification links or require explicit parameter annotations on ambiguous callbacks.

### -- Structural Data Aliasing & Deep Inheritance (`CONCERNS`)
- **Look for**: Invariant-carrying domain types modeled as anonymous structural records/maps, or deep copy-down class hierarchies where traits/composition apply.
- **Fix**: Reserve structural rows for algebraic effects; use nominal data types and trait/interface composition.

### -- Missing Static Scope Resolver or Unverified `fip`/`fbip` (`CONCERNS`)
- **Look for**: Resolving variable shadowing dynamically at runtime, or claiming zero-allocation reuse (`fip`/`fbip`) without compiler-checked Perceus drop/reuse verification.
- **Fix**: Add a dedicated static lexical resolution pass and enforce reuse contracts mechanically.

## Pass 2 False-Positive Filters

- Intentional `top-level-only` generalization without Remy levels is **CLEAN**.
- Scoped-label effect rows sharing a fresh tail variable across unified branches are **CLEAN**.
- Closed-world single-inheritance frameworks mandated by host APIs are **INFO**, not `CONCERNS`.
