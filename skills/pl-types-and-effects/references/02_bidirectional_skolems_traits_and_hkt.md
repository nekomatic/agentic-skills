# 02. Bidirectional Checking, Skolems, Traits & HKT

## Contents

- [1. Check vs. Synthesise Modes](#1-check-vs-synthesise-modes)
- [2. Three-Flavour Variables & Skolem Escape Check](#2-three-flavour-variables--skolem-escape-check)
- [3. Traits, Typeclasses, HKT & Projections](#3-traits-typeclasses-hkt--projections)
- [4. Copy-Down Inheritance vs. Composition](#4-copy-down-inheritance-vs-composition)
- [5. Anti-Patterns & Checklist](#5-anti-patterns--checklist)

## 1. Check vs. Synthesise Modes

Bidirectional typing (Dunfield-Krishnaswami 2013/2021) splits judgements into:

- **Synthesise (`synth(e) => T`)**: compute a type bottom-up (literals,
  variables, annotated terms).
- **Check (`check(e <= T)`)**: push a known expected type top-down into
  unannotated lambdas, constructors, records, and match branches so errors stay
  close to the faulty subexpression.

Avoid diagnostic-only speculative re-inference of call arguments for nested
callbacks: rolling back diagnostics alone leaves unification mutations active
and risks `2^N` repeated inference work and duplicate errors. Prefer true check
mode or a trailed union-find store with full undo support.

## 2. Three-Flavour Variables & Skolem Escape Check

Separate three distinct variable flavours during inference:

- **`Meta`**: solvable unification variable.
- **`Skolem`**: rigid constant representing a universally quantified variable in
  an expected signature; unifies only with itself (`NoMatchSkolem` otherwise).
- **`Bound`**: quantified variable inside a stored scheme; never unified
  directly.

To check subsumption (`actual <= expected`):

1. Skolemise `expected` into `(skolems, rho1)`.
2. Instantiate `actual` into `(metas, rho2)`.
3. Unify `rho2 ~ rho1`.
4. **Escape check**: verify no skolem leaked into any variable free in the
   environment (`fv(Gamma)`) or `expected`; otherwise reject with `NoSubsume`.

Skipping the escape check breaks `runST`-style region encapsulation by letting
scoped capabilities escape into outer mutable references.

## 3. Traits, Typeclasses, HKT & Projections

| Need | Preferred Mechanism | Rule / Risk |
| --- | --- | --- |
| Unannotated lambda args | True `check`/`synth` bidirectional mode | Avoid diagnostic-only rollback |
| Ad-hoc operator overloading | Coherent traits / typeclasses | Orphan + non-overlap rules; dict passing or monomorphization |
| Associated types | Single impl determines type fn (`Iterator::Item`) | Guard against cyclic associated-type resolution |
| Container-generic APIs | Rank-1 generics first; annotated HKT when justified | Full `System F` inference is undecidable (Wells 1999) |
| Abstract type projections | Avoid unconstrained `T#U` | Unsound with abstract type members |

## 4. Copy-Down Inheritance vs. Composition

- Prefer **composition plus traits/interfaces** over deep inheritance
  hierarchies to preserve principal types and avoid fragile base classes.
- **Copy-down inheritance (`OP_INHERIT`)** snapshots parent methods for O(1)
  dispatch only for **closed-world immutable classes**. Open-world runtimes
  need late-bound delegation with inline caches so base-class updates do not
  leave stale snapshots.

## 5. Anti-Patterns & Checklist

- `[-]` Diagnostic-only rollback during speculative lambda inference.
- `[-]` Skipping the skolem escape check across `subsume`.
- `[-]` Mixing deep nominal class subtyping directly into global HM unification.
- `[-]` Unconstrained abstract type projections (`T#U`) or expecting full
  global `System F` inference.
- `[+]` Expected-type propagation into unannotated lambdas via check mode.
- `[+]` `Meta`/`Skolem`/`Bound` separation + escape check in `subsume`.
- `[+]` Coherence and termination rules for trait/typeclass resolution.
