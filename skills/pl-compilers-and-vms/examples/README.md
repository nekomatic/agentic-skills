# Examples

Minimal original skeletons showing how the invariants from `references/` fit
together in code. Each folder holds a focused, non-buildable sketch rather than
a complete compiler or VM crate.

| Folder | Pairs with reference |
| --- | --- |
| `hashcons_and_cost/` | `references/01_hashcons_dags_and_egraph_saturation.md`, `references/02_aegraphs_caps_and_saturating_cost.md`, and `references/03_speculatability_ieee_folding_and_remat.md` |
| `verified_vm/` | `references/05_bytecode_vms_verifier_and_nan_boxing.md` |

Read each example alongside its paired reference. The reference explains *why*
the invariant matters; the example shows the minimal shape that enforces it.
