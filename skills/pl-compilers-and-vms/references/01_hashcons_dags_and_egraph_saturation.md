# 01. Hash-Consed DAGs & Bounded Equality Saturation

## Contents

- [1. Typed Bit-Exact Hash-Consing](#1-typed-bit-exact-hash-consing)
- [2. Deferred Rebuild Cycle & Semilattice Analyses](#2-deferred-rebuild-cycle--semilattice-analyses)
- [3. Bounded Saturation Budgets vs. OOM Loops](#3-bounded-saturation-budgets-vs-oom-loops)
- [4. Extraction: Greedy Tree vs. ILP DAG](#4-extraction-greedy-tree-vs-ilp-dag)
- [5. Checklist](#5-checklist)

## 1. Typed Bit-Exact Hash-Consing

Structural CSE collapses identical immutable DAG nodes via a weak-reference
hash-cons table keyed by `(op, dtype, src_ids, literal_key(arg))`. Two subtle
collisions break soundness:

- **Dynamic host equality**: in Python, `True == 1 == 1.0` hash equally! Always
  tag the memo key with the runtime type (`("bool", arg)`, `("int", arg)`).
- **IEEE-754 edge values**: `-0.0 == +0.0` and `NaN != NaN` corrupt memo
  tables; key floats by raw bit pattern (`struct.pack("<d", arg)`) plus
  `math.isnan(arg)`.

## 2. Deferred Rebuild Cycle & Semilattice Analyses

Separate each equality-saturation iteration into three explicit phases:

1. **Search**: read-only pattern matching across canonical e-classes.
2. **Apply**: insert rewritten e-nodes and queue pending unions.
3. **Rebuild**: restore hash-cons congruence invariance and merge e-class
   metadata **once** per batch (much faster than rebuilding after every union).

Attach constant-folding, interval bounds, or known-bits data as an **e-class
analysis** (`make`, `merge`, `modify`) forming a true join-semilattice
(associative, commutative, idempotent) so merges stay monotonic.

## 3. Bounded Saturation Budgets vs. OOM Loops

Expansive rules (associativity + commutativity + distributivity) grow e-graphs
exponentially. Always enforce **all three** caps and surface an explicit
`StopReason` (`Saturated`, `IterationLimit`, `NodeLimit`, `TimeLimit`):

- Iteration limit (`repeat N`, never unbounded `saturate` on expansive rules).
- Node limit (`eclass_enode_limit` / total node cap).
- Portable wall-clock time limit (monotonic deadline, never POSIX-only
  `SIGALRM` which fails silently on Windows).

Pair caps with a `BackoffScheduler` that temporarily bans match-exploding
rules.

## 4. Extraction: Greedy Tree vs. ILP DAG

| Extractor | Sharing Awareness | Latency | Best Fit |
| --- | --- | --- | --- |
| Greedy bottom-up tree (`AstSize`/`AstDepth`) | Ignores CSE sharing | Very fast (`O(N)`) | Prototyping, small kernels |
| ILP / MaxSAT DAG (`CBC`/`HiGHS`) | Exact global sharing | Slow (worst-case exponential) | Offline superoptimization |
| `aegraph` elaboration | Linear-ish JIT compile time | Single-pass acyclic | Online JIT / Wasm compilers |

## 5. Checklist

- `[+]` Memo keys carry explicit type tags, `-0.0` sign bits, and NaN identity.
- `[+]` Batched `search -> apply -> rebuild` with monotone semilattice analyses.
- `[+]` Hard iteration, node, and portable deadline caps + `BackoffScheduler`.
