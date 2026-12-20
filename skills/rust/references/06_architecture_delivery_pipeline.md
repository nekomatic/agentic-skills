# 06. Gated 6-Phase Delivery Pipeline

Strict 6-phase gated workflow for building, auditing, checking, and shipping
Rust libraries, Tokio async daemons, and safe FFI wrapper crates.

## Contents

- [1. Phase Flow & Gate Summary](#1-phase-flow--gate-summary)
- [2. HITL Hard Stop-Gates](#2-hitl-hard-stop-gates)
- [3. Retry Caps & Rollback Protocol](#3-retry-caps--rollback-protocol)
- [4. Per-Phase Exit Checklists](#4-per-phase-exit-checklists)
- [5. Sign-Off Template](#5-sign-off-template)

## 1. Phase Flow & Gate Summary

`1. Frame -> 2. Ownership & unsafe Gate -> 3. Tokio / Crate Build -> 4. Cancellation & Lock Audit -> 5. Hygiene + Clippy / Miri / Tests -> 6. Ship`

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Frame | Define crate boundaries, async runtime (`Tokio`), FFI exposure, and numeric/NaN precision constraints. | Scope card + ownership model recorded. |
| 2. Ownership & `unsafe` Gate | Confine `unsafe` blocks behind safe APIs with `// SAFETY:` proofs; default items to private / `pub(crate)`. | **GATE-1** approved before adding `unsafe` or public FFI exports. |
| 3. Tokio / Crate Build | Build with bounded `mpsc::channel`, `JoinSet<T>`, `spawn_blocking`, `&[T]`/`bytes::Bytes`, and tiered `[lints.clippy]`. | Clean `cargo check` with warnings denied. |
| 4. Cancellation & Lock Audit | Audit `tokio::select!` cancellation safety + `biased;` starvation, zero `MutexGuard`/`RefCell` across `.await`, and cast/overflow safety. | **GATE-2** cleared for async safety and UB. |
| 5. Hygiene + Clippy / Miri / Tests | Check zero unchecked `unwrap` on untrusted paths, immutable defaults, zero-copy slices, Clippy, Miri (for `unsafe`), and cancellation tests. | Zero Clippy `correctness` or Miri findings. |
| 6. Ship | Verify semver/public API surface and complete an independent read-only Pass 2 review. | **GATE-3** approved before release. |

## 2. HITL Hard Stop-Gates

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (`unsafe` Scope) | Adding `unsafe` blocks, raw-pointer FFI shims, or `transmute`. | Written `// SAFETY:` invariant proof and minimal safe wrapper. |
| **GATE-2** (Cancellation & Locks) | Introducing `tokio::select!` (`biased;`) or shared lock state across async tasks. | Cancellation-safety proof and zero lock-across-`.await` audit. |
| **GATE-3** (Release) | Publishing crates or daemon binaries. | Clean Clippy/Miri/test run and independent review sign-off. |

## 3. Retry Caps & Rollback Protocol

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5.
  After 3 failed cycles, **STOP** and escalate with exact diagnostics.
- **Zero Shortcuts**: Never scatter blind `#[allow(clippy::...)]`, `transmute`
  hacks, or suppress Miri failures.
- **Rollback Checks**: Maintain semver compatibility and keep previous verified
  release artifacts.

## 4. Per-Phase Exit Checklists

### Phase 1: Frame
- [ ] Runtime scope defined (`Tokio` async daemon vs sync library vs FFI crate).
- [ ] Drop-cancellation semantics mapped across async boundaries.
- [ ] Numeric/FP precision and quiet-NaN rules specified.

### Phase 2: Ownership & `unsafe` Gate
- [ ] **GATE-1** approved before introducing `unsafe` or raw-pointer FFI exports.
- [ ] Every `unsafe` block carries documented `// SAFETY:` invariants.
- [ ] Implementation items default to private / `pub(crate)` visibility.

### Phase 3: Tokio / Crate Build
- [ ] Bounded `mpsc::channel`, `JoinSet<T>`, and `spawn_blocking` used for async
  backpressure and CPU/sync I/O.
- [ ] Zero-copy slices (`&[T]`, `bytes::Bytes`) used over redundant cloning.
- [ ] Clippy enforces tiered governance (`correctness` deny + selective
  `restriction` lints -- NOT entire `restriction` group).

### Phase 4: Cancellation & Lock Audit
- [ ] **GATE-2** approved before shipping `tokio::select!` (`biased;`) or
  complex lock handoffs.
- [ ] Zero `std::sync::MutexGuard` or `RefCell` borrows held across `.await`.
- [ ] Every `tokio::select!` branch verified cancellation-safe; `biased;`
  checked against starvation.
- [ ] Zero unchecked lossy `as` casts or quiet-NaN stripping.

### Phase 5: Hygiene + Clippy / Miri / Tests
- [ ] Max **3** fix cycles tracked before escalating.
- [ ] Zero unchecked `unwrap`/`expect` on untrusted paths; immutable bindings by
  default.
- [ ] Clippy, Miri (for `unsafe`), and cancellation/backpressure tests pass
  cleanly in external CI.

### Phase 6: Ship
- [ ] **GATE-3** approved before publishing crates or daemon binaries.
- [ ] Semver compatibility and narrow public API verified.
- [ ] Independent read-only Pass 2 review completed with zero unresolved
  blockers.

## 5. Sign-Off Template

```markdown
### Pipeline Summary: Rust Delivery
- Crate / Runtime: <Rust Tokio|Library|FFI> | Targets: <linux|win|mac>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: Audit <N>/3 | Verify <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Checks: Clippy [ ] | Miri [ ] | Cancel-Safe select! [ ] | UB-Free Numerics [ ]
```
