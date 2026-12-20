# 01. Hindley-Milner Unification, Remy Levels & Occurs Checks

## Contents

- [1. Mutable Union-Find Type Variables](#1-mutable-union-find-type-variables)
- [2. Synonym-Aware Occurs Check & ID Ordering](#2-synonym-aware-occurs-check--id-ordering)
- [3. Generalisation: Top-Level Only vs. Remy Levels](#3-generalisation-top-level-only-vs-remy-levels)
- [4. Anti-Patterns](#4-anti-patterns)
- [5. Verification Checklist](#5-verification-checklist)

## 1. Mutable Union-Find Type Variables

Represent inference variables with three explicit states (Algorithm J style)
instead of cloning global substitution maps on every unification step:

- `Unbound { id, level }`: unknown monomorphic variable waiting to be solved.
- `Link { type_ }`: solved variable forwarding to another type (union-find
  parent).
- `Generic { id }`: quantified rigid variable that must never be specialized.

When unifying through an existing `Link`, collapse chains opportunistically to
keep lookup near-constant time. In languages with runtime borrow checking
(`RefCell` in Rust), use non-panicking `try_borrow_mut` for path compression so
re-entrant unification never crashes on an aliased cell:

```rust
enum TyVar { Unbound(u32, u32), Link(Ty), Generic(u32) }

fn try_compress(cell: &std::cell::RefCell<TyVar>, target: Ty) {
    if let Ok(mut slot) = cell.try_borrow_mut() {
        *slot = TyVar::Link(target);
    }
}
```

## 2. Synonym-Aware Occurs Check & ID Ordering

Before linking `v := T`, walk `T` after expanding transparent type synonyms
(`expand_syn(T)`):

1. If `T` expands directly to `v` itself (`a ~ Id<a>`), succeed as a trivial
   no-op rather than raising a false cycle error.
2. If `v` occurs strictly inside `T` (for example `a ~ List<a>`), reject with
   `InfiniteType`.
3. Check kinds before extending the substitution.
4. When linking two `Meta` variables, bind the younger (higher `id`) to the
   older (lower `id`) to keep substitutions acyclic and diagnostics identical
   regardless of AST traversal order.

## 3. Generalisation: Top-Level Only vs. Remy Levels

| Strategy | Complexity | Soundness Rule | Best Fit |
| --- | --- | --- | --- |
| **Top-level only** | O(type size) | Quantify `Unbound` ONLY at module top level | Gleam-style simple languages |
| **Remy levels** | O(1) per var | Quantify only `Unbound` with `level > current_let_level` | ML/OCaml/Haskell local `let` |
| **Env FV scan** | O(env * type) | Quantify vars not free in `Gamma` | Toy checkers only (slow) |

Level-tracking rule:

```text
enter_level():      current_level += 1
leave_level():      current_level -= 1
unify(var_a, ty_b): clamp every Unbound inside ty_b to min(lvl_b, var_a.lvl)
generalise(ty):     promote Unbound(id, lvl) -> Generic(id) ONLY IF lvl > current_level
```

Why level-free local `generalise` breaks soundness:

```text
if level_free_generalise(x) is called on local let:
  outer(x: ?1) -> let f = fn(y) -> x   // ?1 leaks into forall a b. a -> b  [UNSOUND]
```

## 4. Anti-Patterns

- `[-]` Calling level-free `generalise` on local `let` bindings inside function
  bodies.
- `[-]` Omitting the occurs check without intentional equi-recursive type
  semantics.
- `[-]` Running the occurs check on unexpanded synonyms (`type Id<a> = a`).
- `[-]` Panicking on re-entrant mutable cell borrows during path compression.
- `[-]` Breaking `Meta`-to-`Meta` ties arbitrarily by traversal order.

## 5. Verification Checklist

- `[+]` Three-state `Unbound`/`Link`/`Generic` union-find cells.
- `[+]` Non-panicking opportunistic path compression (`try_borrow_mut`).
- `[+]` Synonym-expanded occurs check + kind check + deterministic ID ordering.
- `[+]` Documented top-level-only invariant or explicit O(1) Remy levels.
