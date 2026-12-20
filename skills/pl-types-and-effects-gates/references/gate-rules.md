# PL Types & Effects Gate Rules (Language-Agnostic)

Distilled from cross-source engineering best practices and official documentation.
(Subject B `numeric-formats-and-hardware-precision.md`).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `PLT001` | `ERROR` | Panicking `.borrow_mut` inside union-find `TypeVar` / `compress` / `follow` helpers | Re-entrant unification on aliased cells panics the compiler | Use `if let Ok(mut slot) = cell.try_borrow_mut` opportunistic path compression (Best Practice) |
| `PLT002` | `ERROR` | Floating-point ops (`Math.Exp`, `Math.Pow`, `fma`, `float`/`double`/`f32`/`f64` branch math, `-ffast-math`) inside replayed durable workflow orchestrators | FMA contraction, SIMD width, x87 spills, or libm drift flips replay branches | Move FP math into recorded Activities or branch on bit-exact integer/fixed-point units (Anti-Pattern) |
| `PLT003` | `ERROR` | Bare type alias collapsing FP8 formats to raw bytes (`type fp8 = u8`, `using fp8 = uint8_t`) or implicit conversion between `E4M3FN` and `E4M3FNUZ` | Silently conflates `2x` bias and `NaN=0x80` bit encodings across NVIDIA/OCP vs AMD MI300 | Use distinct nominal wrappers and explicit rounding-named conversions (`satfinite`, `RNE`) (Best Practice, Anti-Pattern) |
| `PLT004` | `WARN` | `generalise` / `generalize` function lacking Remy `level` / `top_level` / `current_level` check | Level-free generalisation on local `let` quantifies outer unknowns unsoundly | Restrict to top-level definitions or enforce O(1) Remy level gating (Best Practice, Anti-Pattern) |
| `PLT005` | `WARN` | `unify` / `link_var` helper referencing `Unbound`/`Link` without `occurs` check or `expand_syn` | Missing occurs check loops on cyclic types; skipping synonym expansion rejects legal aliases | Run synonym-expanded occurs check and bind deterministically by variable ID (Best Practice, Anti-Pattern) |
| `PLT006` | `WARN` | `subsume` / `skolem` checking function missing an escape check (`escape` / `free_vars`) | Allows rigid skolem variables to leak into outer environment substitutions | Verify no skolem escapes into any variable free in the environment (Best Practice) |
| `PLT007` | `WARN` | Row-unification branch forwarding duplicate closure flags `(closed2, closed2)` or `(closed1, closed1)` | Drops one side's row-closure state during scoped-label effect unification | Forward `(closed1, closed2)` explicitly on both branches (Best Practice) |
| `PLT008` | `WARN` | Speculative re-inference saving diagnostics without union-find rollback trail, or `OP_INHERIT` copy-down without closed-world guard | Stale links or `2^N` duplicate diagnostics; frozen stale methods in open-world classes | Use bidirectional `check`/`synth` modes or an undo trail; restrict copy-down to closed immutable classes (Trade-Off, Trade-Off) |

## Configuration Options

`assets/pl-types-and-effects-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level regex checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
