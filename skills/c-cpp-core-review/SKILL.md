---
name: c-cpp-core-review
description: >-
  Read-only Pass 2 critic auditing C11/C17 (libuv) and Modern C++20/23
  (Abseil/RAII) pull requests and diffs without modifying files. USE FOR:
  defect triage and severity-ranked findings on post-uv_close use-after-free,
  unchecked StatusOr value access, dangling Span/string_view lifetimes, naked
  new/delete ownership, coalescing uv_async_send loss, signed-overflow UB, and
  quiet-NaN narrowing defects. DO NOT USE FOR: writing or scaffolding new
  C/C++ features, automated Python gate scans, or Rust/Tokio audits.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "C11/C17 (libuv), C++20/23 (Abseil); read-only Pass 2 audit (no execution)"
metadata:
  style: review
  domain: multi-language-engineering
  scope: c-cpp
  read-only: "true"
---

# C11/C17 & C++20/23 Core Two-Pass Critic

Distilled from cross-source engineering best practices and official documentation.
Rule IDs reference `isocpp/CppCoreGuidelines` by ID only with zero verbatim copy.

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run `cmake`, `clang`, `gcc`, or compiled binaries.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan
- Inspect `libuv` `uv_close`/`uv_alloc_cb`/`uv_async_send`, C++ `StatusOr`/`std::expected`/`Span`/`string_view`, raw pointers, mutex locks, and signed arithmetic.
- Record concrete defects with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and supporting code evidence.

### Pass 2 -- Verification & Minimal Diff Proposal
- Verify compensating controls (`close_cb` free, `uv_is_closing`, `.ok()`/`.has_value()` check, `ABSL_ATTRIBUTE_LIFETIME_BOUND`, `ASan`/`UBSan`/`TSan` CI lanes) and emit a verdict (`BLOCK` / `CONCERNS` / `CLEAN`) with inline unified diffs.

## Top High-Signal Checks

| Defect Class | Severity | What Triggers It | Safe Replacement |
| --- | --- | --- | --- |
| Post-`uv_close` UAF | `BLOCK` | Immediate `free(handle)` after `libuv` `uv_close` | Two-phase teardown freeing strictly inside `close_cb` |
| Unchecked error / dangling view | `BLOCK` | Unchecked `absl::StatusOr::value()` or dangling `Span`/`string_view` | Check `.ok()` / `.has_value()` + lifetime-bound annotations |
| Naked ownership / manual unlock | `BLOCK` | Raw owning `new`/`delete` or manual `.lock()` / `.unlock()` (`I.11`, `R.1`/`R.11`/`R.20`/`R.21`) | `std::unique_ptr` / RAII `absl::MutexLock` / scoped wrappers |
| Numeric UB / NaN loss | `BLOCK` | Signed-integer overflow UB, unguarded shift, or `f32 -> bf16` dropping quiet-NaN bit | Unsigned wraparound / checked math + `0x00400000u` NaN guard |
| Coalescing wake loss | `CONCERNS` | Assuming 1:1 `uv_async_send` delivery without a payload queue | Pair `uv_async_send` with a separate synchronized queue drained until empty |
| Missing CI sanitizers | `CONCERNS` | `CMakeLists.txt` omitting `-Werror` or `ASan`/`UBSan`/`TSan` lanes | Enable strict warnings and dedicated CI sanitizer options |
