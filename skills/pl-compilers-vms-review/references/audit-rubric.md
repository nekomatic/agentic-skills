# Compilers, E-Graphs, MLIR & Bytecode VM Audit Rubric

## Severity Rules

- **`BLOCK`**: Memory/type safety holes, miscompilations, OOM/hang DoS on untrusted inputs, or IEEE-754 soundness breaks.
- **`CONCERNS`**: Non-portable timeouts, phase-order fragility, missing `remat` pressure relief, or closed-toolchain shortcuts.
- **`INFO`**: Verified best-practice invariants (`aegraph` verification, 256-entry padded dispatch table, stress-GC).

## Rule Catalog

### -- Unbounded `saturate` or Missing Deferred `rebuild` (`BLOCK`)
- **Look for**: Bare `saturate` loops over AC/distributive/term-minting rules; rules searching an un-rebuilt hashcons after `union`.
- **Compensating control**: Finite-domain Datalog analysis rules proven to terminate.
- **Fix**: `(repeat N...)`, `IterationLimit`/`NodeLimit`/`TimeLimit`, `BackoffScheduler`, and strict `search -> apply -> rebuild`.

### -- Untyped Hash-Cons Keys (`BLOCK`)
- **Look for**: Python/dynamic dict keys conflating `bool`/`int`/`float` (`True == 1`), or float keys ignoring `-0.0` sign bit or NaN payloads.
- **Fix**: Include `(op, dtype, src_ids, type(arg), raw_bit_pattern)` in every interning key.

### -- Float Reassociation, Host NaN Folding, or Wrapping `Cost` (`BLOCK`)
- **Look for**: Reassociating `(a + b) + c` on floats by default, folding NaN results on the compiling host, or summing extraction costs with unchecked integer add.
- **Fix**: Reassociate wrapping integers only, skip NaN host folds, keep IEEE-exact sign identities only, and saturate `Cost` below `MAX_FINITE`.

### -- Single-Axis "Pure" Hoisting (`BLOCK`)
- **Look for**: Hoisting integer div-by-zero or guarded loads across control flow solely because they do not write memory.
- **Fix**: Gate motion on both memory effects and speculatability (`ConditionallySpeculatable`).

### -- Cyclic or Correctness-Critical Canonicalization (`CONCERNS`)
- **Look for**: Mutually inverse greedy rewrites (`A -> B`, `B -> A`) or downstream passes crashing if canonicalization hits iteration cap.
- **Fix**: Enforce converging rewrites, bounded recursion declarations, and best-effort-only canonicalization contracts.

### -- Unchecked Dispatch-Region Producer Fusion (`BLOCK`)
- **Look for**: Fusing producers into consumer dispatch regions without checking dominance and external users.
- **Fix**: Check legality (dominance, external users, effects) *before* consulting target profitability flags.

### -- Unverified Bytecode or Unchecked Register/Stack Access (`BLOCK`)
- **Look for**: Executing externally loaded bytecode without a load-time verifier, bank ordinal masks, padded 256-entry dispatch table, or checked stack push.
- **Compensating control**: Closed single-process scripting compiler with proven compile-time stack caps (`clox`-style).
- **Fix**: Verify module + function bytecode at load, mask register indices, and fail closed on unknown opcodes.

### -- Uncanonicalized NaN-Boxing (`BLOCK`)
- **Look for**: Boxing raw doubles arriving from FFI, deserialization, or bit-casts without normalizing NaNs against `QNAN | tag`.
- **Fix**: Canonicalize all untrusted NaNs to a single quiet NaN prior to boxing; avoid NaN-boxing on >48-bit tagged pointer architectures.

### -- `SIGALRM`-Only Autotune Timeouts or Raw Fiber Upvalues (`CONCERNS`)
- **Look for**: `if hasattr(signal, "alarm")` disabling compile timeouts silently on Windows, or raw stack-slot pointers surviving fiber stack moves/yields.
- **Fix**: Use portable process/thread watchdog timeouts; hoist closed upvalues off movable stacks and release refs eagerly before yields.

## Pass 2 False-Positive Filters

- Integer-only wrapping reassociation is **CLEAN**.
- Exact IEEE sign identities (`fneg(fneg x) -> x`, `fma(-x, -y, z) -> fma(x, y, z)`) are **CLEAN**.
- `switch` fallback alongside computed-goto dispatch is **INFO** (recommended portability control).
