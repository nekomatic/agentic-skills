# 07. Gated Implementation Pipeline & RFC 2119 Style Rules

## Contents

- [1. 6-Phase Implementation Pipeline](#1-6-phase-implementation-pipeline)
- [2. HITL Hard Stop-Gates & Retry Caps](#2-hitl-hard-stop-gates--retry-caps)
- [3. Normative Style Rules (RFC 2119)](#3-normative-style-rules-rfc-2119)
- [4. Positive Replacement Table](#4-positive-replacement-table)
- [5. Sign-Off Summary Template](#5-sign-off-summary-template)

## 1. 6-Phase Implementation Pipeline

`1. Frame -> 2. IR & Verifier Gate -> 3. Rewrite/Lowering/VM Build -> 4. Purity, IEEE & Safety Audit -> 5. Fuzz/Stress-GC/Replay Verify -> 6. Ship`

### Phase 1: Frame
- `[ ]` IR topology chosen (hash-consed DAG, `egg`/`egglog`, `aegraph`, MLIR).
- `[ ]` Extraction strategy selected (greedy tree vs. bounded ILP DAG).
- `[ ]` VM/execution model and suspension model selected.

### Phase 2: IR & Verifier Gate
- `[ ]` **GATE-1** approved before adopting NaN-boxing, ILP extraction,
  autotuning, stackful fibers, or durable workflows.
- `[ ]` Typed bit-exact hash-cons key schema and saturation budgets specified.
- `[ ]` Load-time bytecode verifier schema enforces bounds, register counts,
  operand types, and block targets; no fixed global `FRAMES_MAX`.

### Phase 3: Rewrite / Lowering / VM Build
- `[ ]` Deferred rebuild (`search -> apply -> rebuild`) with monotone semilattice
  analyses.
- `[ ]` `aegraph` splits skeleton/pure ops and confines `Union` nodes mid-pass.
- `[ ]` MLIR uses block args, staged patterns, and VLA vectors (`SVE`/`RVV`).
- `[ ]` 256-entry padded computed-goto + `switch` fallback + masked register
  ordinals + open/closed upvalues implemented.

### Phase 4: Purity, IEEE & Safety Audit
- `[ ]` **GATE-2** approved before changing float folding/reassociation,
  trapping-op hoisting, fusion legality, or verifier rules.
- `[ ]` Zero unbounded `saturate` schedules; cost arithmetic is saturating.
- `[ ]` Two-axis purity + speculatability gates GVN/LICM/fusion.
- `[ ]` Integer-only reassociation, NaN-safe float folding, dominance +
  external-user fusion checks, portable non-`SIGALRM` watchdogs.
- `[ ]` Eager ref release before yields; quiet-NaN canonicalization on boxing.

### Phase 5: Fuzz / Stress-GC / Replay Verify
- `[ ]` Malformed/truncated bytecode fuzz suite confirms fail-closed rejection.
- `[ ]` `DEBUG_STRESS_GC` passes in CI; durable replay tests show zero float
  drift; cross-target numeric parity suite passes.

### Phase 6: Ship
- `[ ]` **GATE-3** approved before loading remote/untrusted bytecode or
  switching default lowering targets.
- `[ ]` Target-isolated executable variants documented; `switch` fallback and
  unfused-lowering escape hatch verified.

## 2. HITL Hard Stop-Gates & Retry Caps

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** | NaN-boxing, ILP extraction, autotuning, stackful fibers, durable workflows | Quiet-NaN plan, timeout caps, moving-stack upvalue design |
| **GATE-2** | Float reassociation/FMA, trapping-op hoisting, fusion legality, verifier bounds | IEEE parity proof, dominance proof, verifier negative tests |
| **GATE-3** | Untrusted/remote bytecode loading or switching default lowering targets | Clean fuzz run, stress-GC pass, Pass 2 read-only sign-off |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5.
- Keep `switch` dispatch and unfused lowering wired for regression rollback.

## 3. Normative Style Rules (RFC 2119)

1. Hash-consed DAGs **MUST** include literal type, `-0.0` bits, and NaN flag.
2. Equality saturation **MUST** batch `search -> apply -> rebuild` and enforce
   `StopReason`, `BackoffScheduler`, and `repeat N` caps.
3. `aegraph` mid-ends **MUST** separate skeleton/pure ops, confine `Union`
   nodes mid-pass, and verify IR before and after elaboration.
4. Rewrite engines **MUST** enforce local per-node caps and saturating `Cost`.
5. GVN/LICM/fusion **MUST** gate on memory purity AND speculatability plus
   dominance/external users before profitability knobs.
6. Default folders **MUST** reassociate integers only and skip NaN host folds.
7. Autotuning watchdogs **MUST** use portable non-signal timeouts.
8. Bytecode hosts **MUST** run a load-time verifier, mask register ordinals,
   and fail closed on unknown opcodes.
9. Computed-goto tables **MUST** pad to 256 entries with a `switch` fallback.
10. Closures **MUST** use open/closed upvalues safe on moving stacks; idle
    resumable frames **MUST** release ref-counted object registers eagerly.
11. NaN-boxed values **MUST** canonicalize untrusted NaNs using `memcpy`.
12. GC-managed VMs **SHOULD** run `DEBUG_STRESS_GC` in CI and use per-instance
    frame stacks.

## 4. Positive Replacement Table

| Use This (Sound IR / VM Pattern) | Instead Of (Unsound / Unsafe Form) |
| --- | --- |
| Typed bit-exact hash-cons key (`f64_bits`, `isnan`) | Untyped key conflating `True == 1` or `-0.0 == +0.0` |
| Bounded `BackoffScheduler` / `StopReason` | Unbounded `saturate` loop on AC rules |
| Saturating cost addition + per-node caps | Wrapping `u32` cost math / uncapped e-class growth |
| Two-axis purity + speculatability gating | Hoisting trapping ops on "pure" alone |
| Integer-only reassociation & NaN-safe folding | Default float reassociation across targets |
| Portable thread/monotonic watchdog | `SIGALRM`-only compile timeout |
| Load-time verifier + masked reg ordinal | Unchecked serialized bytecode execution |
| 256-entry padded dispatch + `switch` fallback | Unpadded jump table / computed-goto-only build |
| Open/closed upvalues + per-VM frame stack | Raw moving-stack pointers / global `FRAMES_MAX` |
| Canonical quiet-NaN boxing (`memcpy`) | Boxing raw untrusted external NaN payloads |

## 5. Sign-Off Summary Template

```markdown
### Pipeline Summary: pl-compilers-and-vms
- Component: <dag|egraph|aegraph|mlir|vm|jit|statemachine> | Targets: <CPU|GPU|NPU|Wasm>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: Audit <N>/3 | Verify <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Safety: TypedKeys [ ] | SatBudget [ ] | BytecodeVerifier [ ] | QuietNaN [ ] | StressGC [ ]
```
