# 06. FP Domain Modeling & Algebraic-Law Checklists

## Contents

- [1. Domain Modeling with Types](#1-domain-modeling-with-types)
- [2. Algebraic Structures & Property Laws](#2-algebraic-structures--property-laws)
- [3. When Not to Over-Abstract](#3-when-not-to-over-abstract)

## 1. Domain Modeling with Types

- **Smart constructors**: Keep domain wrapper constructors private and
  validate invariants at construction time, returning a typed `Result`/`Either`
  instead of throwing exceptions on expected input errors.
- **Make illegal states unrepresentable**:
  - Replace loosely coupled boolean flag combinations with closed sum types
    (ADTs).
  - Replace nullable fields that co-vary across lifecycle phases with distinct
    state variants.
  - Use `NonEmptyList` when a collection invariant requires at least one item.
- **Railway error track**: Unify step errors into a closed domain error
  hierarchy -- use monadic `flatMap`/`bind` for fail-fast sequential pipelines
  and applicative `zip`/`ap` validation when accumulating all field errors.
- **Persistence ignorance**: Keep serialization, wire DTOs, and ORM mappings
  strictly at outer boundary adapters so core domain types remain pure.

## 2. Algebraic Structures & Property Laws

| Structure | Required Operations & Laws | Best-Fit Use Case |
| --- | --- | --- |
| `Semigroup` | Associative `combine(a, b)` | Merging non-empty configs, logs, or partial metrics |
| `Monoid` | `Semigroup` + identity `empty` | Fold/reduce aggregations, parallel map-reduce |
| `Semilattice` | Associative, commutative, idempotent `combine` | CRDTs, e-class analyses, deduplicated merges |
| `Functor` | `map` preserving identity and composition | Transforming container values without altering shape |
| `Applicative` | `pure` + independent combination (`ap`/`zip`) | Accumulating all validation errors across fields |
| `Group` | `Monoid` + `inverse` | Reversible ledger deltas, undoable state diffs |

## 3. When Not to Over-Abstract

Introduce algebraic abstractions only when the laws enable reuse, safe
parallelism, or property-based testing (`checkAll` law verification). For
straightforward CRUD handlers or single-purpose scripts, plain nominal records
and `Result` keep code clearer than unnecessary typeclass towers.
