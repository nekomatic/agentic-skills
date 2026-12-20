# 02. Acyclic E-Graphs (`aegraphs`), Local Caps & Saturating Cost

## Contents

- [1. Skeleton/Pure Split & Scoped Elaboration](#1-skeletonpure-split--scoped-elaboration)
- [2. Local Per-Node Rewrite Caps](#2-local-per-node-rewrite-caps)
- [3. Saturating Cost Arithmetic](#3-saturating-cost-arithmetic)
- [4. Checklist](#4-checklist)

## 1. Skeleton/Pure Split & Scoped Elaboration

Full cyclic e-graphs can be too slow for latency-sensitive JIT compilers.
Acyclic e-graphs (Cranelift `aegraph` pattern) guarantee structural
termination in a single pass:

1. Split IR into a side-effecting **skeleton** (control flow, calls, memory
   stores, traps) and **pure** value nodes.
2. Run GVN + algebraic rewrites introducing temporary **acyclic** `Union` nodes.
3. Extract the lowest-cost representative per equivalence class.
4. Run **scoped elaboration** along the CFG dominator tree to place pure nodes
   once at dominance-respecting points, hoist loop-invariant pure nodes (LICM),
   and rematerialize cheap constants.
5. Verify IR before and after the pass; `Union` nodes must never escape.

## 2. Local Per-Node Rewrite Caps

Global-only budgets allow one pathological expression to starve the entire
compile. Enforce local caps per node/class:

- `MATCHES_LIMIT`: max rewrite matches per node.
- `ECLASS_ENODE_LIMIT`: max equivalent representations per e-class.
- `EXTRACTOR_FUEL`: bounded extraction search fuel.
- `rewrite_depth`: max recursive rewrite depth.

## 3. Saturating Cost Arithmetic

Always use **saturating unsigned addition** clamped below `MAX_FINITE` when
summing extraction costs:

- Wrapping `u32` addition turns maximally expensive subtrees into `0` (or tiny
  costs), tricking the extractor into picking worst code.
- Reserve `u32::MAX` as sentinel `INF` and propagate `INF` explicitly.

## 4. Checklist

- `[+]` Skeleton/pure split with temporary `Union` nodes confined mid-pass.
- `[+]` Local per-node caps (`MATCHES_LIMIT`, `ECLASS_ENODE_LIMIT`,
  `EXTRACTOR_FUEL`, `rewrite_depth`).
- `[+]` Saturating `Cost` arithmetic with `MAX_FINITE` and `INF`.
- `[+]` IR verifier passes cleanly before and after elaboration.
