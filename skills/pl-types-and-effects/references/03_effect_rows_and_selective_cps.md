# 03. Scoped-Label Effect Rows, Handlers & Selective CPS

## Contents

- [1. Row-Polymorphic Scoped-Label Effects](#1-row-polymorphic-scoped-label-effects)
- [2. Resume-Kind Lattice & Evidence Passing](#2-resume-kind-lattice--evidence-passing)
- [3. Effect-Directed Selective Monadic / CPS Lowering](#3-effect-directed-selective-monadic--cps-lowering)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. Row-Polymorphic Scoped-Label Effects

Attach a structural effect row to every function type:
`(args) -> (exn, div | e) result`.

- Represent rows canonically by flattening nested extensions and **sorting
  labels by name**.
- Retain duplicate labels (**scoped labels**, Leijen 2005) so nested handlers
  of the same effect remain sound without lacks constraints.
- On row unification of `R1` and `R2`:
  1. Extract missing label differences `(ds1, ds2)`.
  2. Keep **both** closure flags `(closed1, closed2)` explicit (never
     accidentally forward `(closed2, closed2)` or `(closed1, closed1)`).
  3. If both tails are the *same* `Meta` variable and either difference is
     non-empty, reject with `Infinite` (the row analogue of the occurs check).
  4. Otherwise extend each open tail with opposite missing labels plus a
     **single fresh shared tail** variable.

## 2. Resume-Kind Lattice & Evidence Passing

Classify every handler operation clause statically on a conservative lattice
(falling back to `ResumeNormal` whenever `resume` escapes into a closure):

```text
ResumeNever       (exceptions / abort -> unwind directly, no capture)
  < ResumeTail    (state get/put, reader, logger -> direct evidence call, zero capture)
  < ResumeScopedOnce
  < ResumeScoped
  < ResumeOnce
  < ResumeNormal  (escaped / multi-shot resume -> full delimited continuation capture)
```

`ResumeTail` operations execute directly through the handler's **evidence
vector** with zero continuation allocation or stack copying.

## 3. Effect-Directed Selective Monadic / CPS Lowering

Do not CPS-transform an entire program. Inspect inferred effect rows:

- Total / pure functions stay **direct-style** (ideal for numeric, DSP, and SIMD
  kernels with zero continuation overhead or function-coloring boilerplate).
- Only expressions whose effect row includes a handled yielding effect get
  rewritten into monadic `bind(expr, cont)` chains.

## 4. Anti-Patterns & Checklist

- `[-]` Whole-program CPS conversion allocating continuations in pure loops.
- `[-]` Ad-hoc boolean effect flags that fail to compose in higher-order code.
- `[-]` Duplicate-erasing effect sets that break nested handler shadowing.
- `[-]` Forwarding mismatched closure flags `(closed2, closed2)` during row
  unification.
- `[+]` Canonical sorted scoped-label rows with shared-tail unification and
  `Infinite` occurs check.
- `[+]` Tail-resumptive fast path via evidence passing; conservative fallback to
  `ResumeNormal`.
- `[+]` Selective CPS preserving direct-style pure numeric paths.
