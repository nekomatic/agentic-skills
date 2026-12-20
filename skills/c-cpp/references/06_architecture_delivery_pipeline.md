# Architecture: 6-Phase Gated Native Delivery Pipeline

Strict 6-phase workflow for building, auditing, sanitizing, and shipping native
C (`libuv`) and Modern C++20/23 (`Abseil`) libraries, event-loop daemons, and C
ABI boundaries.

## Contents

- [1. Phase Flow & Exit Gates](#1-phase-flow--exit-gates)
- [2. HITL Stop-Gates, Retry Caps & Rollback](#2-hitl-stop-gates-retry-caps--rollback)
- [3. Per-Phase Exit Checklists](#3-per-phase-exit-checklists)
- [4. Sign-Off Template](#4-sign-off-template)

## 1. Phase Flow & Exit Gates

`1. Frame -> 2. Ownership & ABI Gate -> 3. C/C++ Build -> 4. Lifetime & UB Audit -> 5. Hygiene + Sanitizers / Tests -> 6. Ship`

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Frame | Select C (`libuv` minimal ABI) vs C++20/23 (`Abseil`), host consumer ABI, exception policy, and IEEE-754 / fixed-point precision rules. | Scope card + ownership model recorded. |
| 2. Ownership & ABI Gate | Define RAII ownership (`unique_ptr` vs `shared_ptr`), narrow raw-pointer/FFI wrappers, view lifetimes, and `static`/anonymous-namespace linkage. | **GATE-1** approved before exporting ABI symbols. |
| 3. C/C++ Build | Implement two-phase `uv_close` + `uv_alloc_cb`, `absl::StatusOr`/`std::expected` + `MutexLock`, and lifetime-bound `Span`/`string_view`/`ClippedSubstr`. | Clean compile with `-Wall -Wextra -Werror`. |
| 4. Lifetime & UB Audit | Audit zero immediate `free(uv_handle_t)`, zero dangling views/naked `new`/`delete`, and UB-free signed-overflow/cast/quiet-NaN checks. | **GATE-2** cleared for memory safety and UB. |
| 5. Hygiene + Sanitizers / Tests | Verify `const`/`constexpr`, zero-copy slices/arenas, narrow symbol visibility, ASan/UBSan/TSan runs, and malformed-ABI boundary tests. | Zero sanitizer findings. |
| 6. Ship | Verify exported C/ABI headers, `soname`/semver, and complete an independent read-only Pass 2 review. | **GATE-3** approved before release. |

## 2. HITL Stop-Gates, Retry Caps & Rollback

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (ABI & Ownership) | Exporting new C ABI headers, custom allocators, or raw-pointer APIs. | Ownership contract and narrow exported surface. |
| **GATE-2** (Teardown & UB) | Multi-threaded `uv_async_send` queues or widening/narrowing integer/float casts. | Separate wake-queue proof and UB/overflow/NaN audit. |
| **GATE-3** (Release) | Publishing `.so`/`.dll`/`.dylib` artifacts or daemon binaries. | Clean ASan/UBSan/TSan run and independent review sign-off. |

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** in Phase 5.
  After 3 failed cycles, **STOP** and escalate with exact sanitizer stack
  traces.
- **Zero Shortcuts**: Never suppress sanitizer errors, silence narrowing
  warnings blindly, or introduce naked `new`/`delete`.
- **Rollback**: Keep shared libraries ABI-versioned (`soname`/semver) and retain
  previous verified artifacts.

## 3. Per-Phase Exit Checklists

### Phase 1: Frame
- [ ] Target chosen: C (`libuv`) minimal ABI vs C++20/23 (`Abseil`).
- [ ] FFI caller boundary, exception policy, and two-phase `uv_close` semantics mapped.
- [ ] Fixed-point/IEEE-754 precision and quiet-NaN rules recorded.

### Phase 2: Ownership & ABI Gate
- [ ] **GATE-1** approved before exporting new ABI headers, custom allocators, or raw-pointer APIs.
- [ ] Implementation symbols default to `static` (C) or anonymous namespace (C++).
- [ ] C++ ownership uses RAII (`unique_ptr` vs `shared_ptr`, non-owning raw ptrs/refs, `nullptr`) following `I.11`/`R.1`/`R.3`/`R.11`/`R.20`/`R.21`/`R.30`/`ES.46`/`ES.47`.

### Phase 3: C/C++ Build
- [ ] `libuv` closes handles strictly in two phases (`uv_close` -> `close_cb`), pairs `uv_async_send` with a separate queue, supplies caller-owned `uv_alloc_cb`, and checks negative `UV_ERRNO_MAP`.
- [ ] C++ uses `absl::StatusOr` (`ABSL_MUST_USE_RESULT`) or `std::expected` (`[[nodiscard]]`) and scoped `MutexLock`/`ReaderMutexLock`/`WriterMutexLock`.
- [ ] Zero-copy views (`absl::Span`, `std::span`, `std::string_view`, `ClippedSubstr`) carry lifetime-bound annotations.

### Phase 4: Lifetime & UB Audit
- [ ] **GATE-2** approved before shipping multi-threaded `uv_async_send` queues or widening/narrowing cast logic.
- [ ] Zero immediate `free(uv_handle_t)` after `uv_close`.
- [ ] Zero unchecked `.value()`, dangling `string_view`/`Span`, or naked `new`/`delete`.
- [ ] Zero signed-integer overflow UB, unverified narrowing casts, or quiet-NaN stripping.

### Phase 5: Hygiene + Sanitizers / Tests
- [ ] Max **3** fix cycles tracked before escalating.
- [ ] `const`/`constexpr` defaults, zero-copy arenas/views, and narrow symbol visibility verified.
- [ ] ASan + UBSan (`-fno-sanitize-recover=all`) and TSan pass cleanly in external CI.
- [ ] Shutdown and malformed-ABI boundary tests pass cleanly.

### Phase 6: Ship
- [ ] **GATE-3** approved before publishing shared libraries or daemon binaries.
- [ ] Exported header/ABI compatibility and `soname`/semver verified.
- [ ] Independent read-only Pass 2 audit completed cleanly.

## 4. Sign-Off Template

```markdown
### Pipeline Summary: c-cpp delivery
- Language / Runtime: <C libuv | C++20/23 Abseil> | Targets: <linux | win | mac>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: Audit <N>/3 | Verify <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Checks: ASan/UBSan/TSan [ ] | Narrow ABI [ ] | UB-Free Numerics [ ]
```
