# 05. Nominal Numerics & Replay-Safe Durable Workflows

## Contents

- [1. Nominal Data vs. Structural Effect Identity](#1-nominal-data-vs-structural-effect-identity)
- [2. Distinct Hardware Numeric Formats](#2-distinct-hardware-numeric-formats)
- [3. Replay-Safe Durable Workflow Branches](#3-replay-safe-durable-workflow-branches)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. Nominal Data vs. Structural Effect Identity

| Kind | Identity Rule | Rationale |
| --- | --- | --- |
| Domain entities, opaque IDs, units | **Nominal** `(module, name, arity)` | Stops `OrderId` from silently substituting for `UserId` |
| Narrow hardware numeric formats | **Nominal newtypes** (zero implicit coercion) | Turns bit-layout mix-ups into compile errors |
| Effect / capability / permission rows | **Structural** (canonical sorted scoped labels) | Composes cleanly and preserves principal inference |

## 2. Distinct Hardware Numeric Formats

Never collapse distinct hardware floating-point or fixed-point encodings into a
single `byte`, `uint8_t`, or `fp8` alias. Require distinct nominal types and
**explicit conversions naming their rounding/saturation mode** (`satfinite`,
`RNE`, `round_odd`):

| Format | Key Encoding Detail | Hazard If Conflated |
| --- | --- | --- |
| `F8E4M3Fn` | OCP/NVIDIA, max `448`, no `Inf`, `NaN=0x7F/0xFF` | Reinterpreting as `FNUZ` halves/doubles values |
| `F8E4M3Fnuz` | AMD MI300, bias `+1` (8), `NaN=0x80`, unsigned zero | `-0.0` bit pattern becomes `NaN` |
| `F8E5M2` | IEEE-like exponent with `Inf`, gradient range | Precision/range mismatch vs. `E4M3` |
| `E2M1FN` (`MXFP4`) | No `Inf`/`NaN`, paired with `UE8M0` block scale | Missing shared scale exponent corrupts tensors |
| `Q15` / `Q31` | Fixed-point signed integer fractions | Implicit shift mismatch silently wraps |

Also keep `Int` vs. `Float` operators separate with zero implicit narrowing or
widening coercion. Prefer arbitrary-precision, checked, or saturating integers
where overflow must not become undefined behavior.

## 3. Replay-Safe Durable Workflow Branches

Event-sourced orchestrators (Temporal, Durable Functions, Dapr Workflow) replay
workflow code from the beginning against persisted event history across CPU
models, SIMD widths, and runtime upgrades.

Beyond banning wall clocks, RNG, GUIDs, and direct I/O, **never branch on
floating-point math inside replayed workflow code**: FMA contraction,
`-ffast-math` reassociation, `x87` register spills, SIMD reduction order, and
`libm` ULP drift can flip `if (score > threshold)` across workers and trigger
non-determinism failures.

**Fix**: Execute float math inside recorded **Activities**; compare bit-exact
integers or fixed-point units (`long scoreMicros`) inside orchestrator
branches.

## 4. Anti-Patterns & Checklist

- `[-]` `type fp8 = u8` / `using fp8 = uint8_t` shared across `E4M3FN` and
  `E4M3FNUZ`.
- `[-]` Implicit narrowing casts or mixed `Int`/`Float` arithmetic.
- `[-]` Floating-point branching inside event-sourced/replayed durable
  workflows.
- `[+]` Distinct nominal wrapper per hardware numeric format with named
  rounding/saturation conversions.
- `[+]` Integer/fixed-point replay decisions with float math isolated in
  recorded Activities.
