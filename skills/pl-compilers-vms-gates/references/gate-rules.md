# PL Compilers & VMs Gate Rules (Language-Agnostic)

Provenance:

and `bytecode-vms-jit-and-resumable-state-machines.md`.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `PLC001` | `ERROR` | Unbounded `saturate` schedule (`ResolvedSchedule::Saturate` or `(saturate...)`) without `repeat` / `iter_limit` / `node_limit` / `time_limit` | Expansive AC/distributive rules grow e-graphs until OOM or hang | Replace with `(repeat N...)` or `Runner` limits + `BackoffScheduler` and report `StopReason` (Best Practice, Anti-Pattern) |
| `PLC002` | `ERROR` | Wrapping `Cost` addition (`wrapping_add` or raw `a + b` on `Cost`) without `saturating_add` / `MAX_FINITE` | Integer wraparound turns expensive subtrees into falsely "cheap" extraction targets | Use `saturating_add` clamped below `MAX_FINITE` (Best Practice, Anti-Pattern) |
| `PLC003` | `ERROR` | NaN-boxing bit-packing (`QNAN \|` / `TAG_MASK \|` / `SIGN_BIT \|`) near raw float bit casts without `is_nan`/`isnan`/`canonical` guard | Untrusted external NaN payloads spoof `nil`, booleans, or object pointers | Canonicalize all external/FFI/deserialized NaNs to a fixed quiet NaN before boxing (Trade-Off, Anti-Pattern) |
| `PLC004` | `ERROR` | Unmasked register ordinal array access (`regs[raw_ordinal]` / `registers[reg]` without `& MASK`) or bytecode loader lacking verifier | Malformed bytecode modules trigger OOB register/stack corruption | Verify bytecode at load time and mask every register ordinal at dispatch (Best Practice, Anti-Pattern) |
| `PLC005` | `ERROR` | POSIX-only `signal.alarm` / `SIGALRM` used as compile or autotune timeout | Silently disables timeouts on Windows, letting pathological kernels hang forever | Use portable process/thread watchdog timers (Trade-Off, Anti-Pattern) |
| `PLC006` | `WARN` | Float constant-folding helper without `is_nan`/`isnan` check, or default `-ffast-math`/`reassoc` flag | Host-folded NaN bit patterns diverge from target silicon; reassociation breaks determinism | Skip folding NaN results, restrict reassociation to wrapping integers (Best Practice, Anti-Pattern) |
| `PLC007` | `WARN` | Python hash-cons memo key `(op, dtype, srcs, arg)` lacking `literal_key` / `struct.pack` / `isinstance(arg, bool)` check | Python collapses `True == 1`, `1 == 1.0`, and `-0.0 == +0.0` inside dict keys | Key hash-cons tables by literal type tag, `-0.0` sign bit, and NaN payload (Best Practice, Anti-Pattern) |
| `PLC008` | `WARN` | Single-axis purity check (`no_side_effects`/`writes_memory`) without `speculat` check, or fixed global `CallFrame frames[...]` / raw `open_upvalues` pointer warning | Hoisting trapping ops causes UB on untaken paths; global frames block concurrency | Separate memory effects from speculatability (Best Practice); use per-coroutine stacks & index-safe upvalues (Anti-Pattern) |

## Configuration Options

`assets/pl-compilers-vms-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level regex checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
