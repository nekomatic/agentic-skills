# Examples

Minimal original skeletons showing how the invariants from `references/` fit
together in code. Each folder holds a focused, non-buildable sketch rather than
a complete compiler crate; adapt types, error reporting, and spans to your own
host language.

| Folder | Pairs with reference |
| --- | --- |
| `hm_unifier/` | `references/01_hm_unification_and_remy_levels.md` |
| `effect_rows/` | `references/03_effect_rows_and_selective_cps.md` |
| `nominal_numerics/` | `references/05_nominal_numerics_and_replay_determinism.md` |

Read each example alongside its paired reference. The reference explains *why*
the invariant matters; the example shows the minimal shape that enforces it.
