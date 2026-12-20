---
name: c-cpp
description: >-
  Build, debug, and harden native C11/C17 and Modern C++20/23 systems libraries,
  event-loop daemons, and C ABI boundaries using libuv, Abseil, boost-ext/di,
  DuckDB native C++, and CMake. USE FOR: two-phase uv_close and close_cb teardown,
  coalescing uv_async_send queues, caller-owned uv_alloc_cb arenas, UV_ERRNO_MAP,
  absl::StatusOr and std::expected, RAII MutexLock, lifetime-bounded std::span
  and std::string_view, ClippedSubstr, boost-ext/di compile-time DI, DuckDB
  Appender and PreparedStatement, ASan/UBSan/TSan CI, -Werror CMake setup,
  UB-free fixed-point and quiet-NaN numeric safety, ABI ADRs, and gated delivery.
  DO NOT USE FOR: Rust/Tokio systems code, .NET P/Invoke host wrappers, JVM or
  Python services, standalone read-only audits, or automated gate scanner runs.
license: MIT
compatibility: >-
  C11/C17 (libuv) and Modern C++20/23 (Abseil, boost-ext/di BSL-1.0, DuckDB
  native) with CMake and Clang/GCC/MSVC toolchains.
metadata:
  style: tech
---

# Native C11/C17 & Modern C++20/23 Systems Engineering

This skill carries the practical native systems knowledge needed to design, write,
debug, and harden **C11/C17** and **Modern C++20/23** libraries, event-loop daemons,
embedded analytical engines, and thin C ABI boundaries. The baseline covers
`libuv` (`MIT`), `abseil-cpp` (`Apache-2.0`), header-only `boost-ext/di`
(`BSL-1.0`), `DuckDB` native C++ (`MIT`), `CMake`, and rule IDs only from
`isocpp/CppCoreGuidelines` (zero verbatim copy from `CppCoreGuidelines` or
`CC-BY-4.0` `libuv` documentation).

## How to use this skill

1. Establish the target language standard (`C11/C17` vs `C++20/23`), ABI boundary
   (thin `extern "C"` vs same-toolchain C++), exception policy (`-fno-exceptions`
   vs exceptions), sanitizer lanes, and numeric precision rules from the project
   before editing.
2. Pick the single most specific reference from the **Capability index** below
   and read it before changing code. Add companion references only when a task
   crosses boundaries (for example, event-loop teardown plus CMake sanitizer setup).
3. For end-to-end file shapes -- how headers, implementations, error checks,
   RAII guards, and `CMakeLists.txt` options line up -- inspect the matching
   folder under `examples/`.
4. For architectural choices before coding, use the Socratic intake questions in
   [06_architecture_decisions_and_adr.md](references/06_architecture_decisions_and_adr.md)
   and draft [assets/adr-template.md](assets/adr-template.md).
5. Before declaring any C/C++ task done, walk the **Pre-flight checklist** below.

Do not invent library error constants, ABI signatures, or compiler flags. Treat
compiler diagnostics (`-Wall -Wextra -Werror -Wconversion`) and runtime
sanitizers (`ASan`, `UBSan`, `TSan`) as the authoritative verification surfaces
in external CI builds.

## Mental model -- five invariants you must hold

These five invariants explain almost every catastrophic native defect (use-after-free,
silent data loss, abort under `-fno-exceptions`, dangling view, or elided bounds check).

1. **Teardown in `libuv` is strictly two-phase.** Calling `uv_close(handle, close_cb)`
   only marks the handle `UV_HANDLE_CLOSING`; kernel work finishes on a subsequent
   loop tick. Keep handle memory and `handle->data` alive until `close_cb` runs,
   and free them exclusively inside `close_cb`. Synchronous `free` after `uv_close`
   is deterministic use-after-free.
2. **`uv_async_send` coalesces wakeups.** Multiple sends from worker threads before
   the loop polls collapse into a single callback via an atomic pending flag.
   Always push payloads into a separate mutex-guarded or lock-free queue, call
   `uv_async_send`, and drain until empty inside the async callback.
3. **Errors and ownership are explicit types, never naked pointers or guesses.**
   In C, decode negative `UV_ERRNO_MAP` return codes with `uv_err_name` /
   `uv_strerror`. In C++20/23, return `absl::StatusOr` (`ABSL_MUST_USE_RESULT`)
   or `std::expected` (`[[nodiscard]]`), check `.ok()` / `.has_value()` before
   value access, wrap locks in RAII (`absl::MutexLock`, `std::lock_guard`), and
   ban naked owning `new`/`delete` (`I.11`, `R.1`, `R.11`, `R.20`, `R.21`, `R.30`).
4. **Non-owning views never outlive their backing storage.** `std::span`,
   `absl::Span`, and `std::string_view` carry no ownership and `std::string_view`
   is not guaranteed NUL-terminated. Annotate view-returning getters with
   `ABSL_ATTRIBUTE_LIFETIME_BOUND` / `ABSL_ATTRIBUTE_VIEW`, clamp slices with
   `absl::ClippedSubstr`, and return owning types across async or thread boundaries.
5. **Signed overflow and unchecked narrowing are silent UB.** Compilers assume
   signed integer overflow never happens and may delete post-overflow checks. Use
   unsigned wraparound or overflow builtins, guard shift counts to
   `[0, bit_width - 1]`, replace C-style narrowing casts (`ES.46`) with checked
   `static_cast`, preserve quiet NaNs on narrowing float conversions, avoid global
   `-ffast-math` on IEEE-754 code, and run `ASan`, `UBSan`, and `TSan` in CI.

## Capability index

Use this section as a router. Do not bulk-read every reference; start with the
single reference matching your task.

Reference filenames are prefixed by category: `01_core`, `02_c_libuv`,
`03_cpp`, `04_ecosystem`, `05_safety`, and `06_architecture`.

- [01_core_style_and_linkage.md](references/01_core_style_and_linkage.md): RFC 2119 style rules, positive replacements, `const`/`constexpr`, internal linkage (`static` / anonymous namespace), and `CppCoreGuidelines` ownership/narrowing rule IDs.
- [01_core_cmake_and_build_hygiene.md](references/01_core_cmake_and_build_hygiene.md): CMake target hygiene, `-Wall -Wextra -Werror`, `-Wconversion`, `ASan`/`UBSan`/`TSan` options, visibility flags, and `soname`/semver ABI versioning.
- [02_c_libuv_event_loops_and_teardown.md](references/02_c_libuv_event_loops_and_teardown.md): Two-phase `uv_close` to `close_cb` lifecycle, `uv_is_closing` guards, coalescing `uv_async_send`, synchronized payload queues, and drain loops.
- [02_c_libuv_arenas_buffers_and_errors.md](references/02_c_libuv_arenas_buffers_and_errors.md): Caller-owned `uv_alloc_cb` slab/ring arenas, `uv_read_cb` recycling on `nread < 0` (`UV_EOF`), negative `UV_ERRNO_MAP` checks, and `uv_err_name`/`uv_strerror`.
- [03_cpp_raii_statusor_and_expected.md](references/03_cpp_raii_statusor_and_expected.md): `absl::StatusOr` (`ABSL_MUST_USE_RESULT`), C++23 `std::expected`, checked `.ok()`/`.has_value()` guards, `-fno-exceptions` safety, and RAII `absl::MutexLock` with `absl::Condition`.
- [03_cpp_views_lifetimes_and_ownership.md](references/03_cpp_views_lifetimes_and_ownership.md): `std::span`, `absl::Span`, `std::string_view`, `absl::ClippedSubstr`, `ABSL_ATTRIBUTE_LIFETIME_BOUND`, non-NUL-terminated traps, `unique_ptr` vs `shared_ptr`, composition roots, and LIFO teardown.
- [04_ecosystem_boost_ext_di.md](references/04_ecosystem_boost_ext_di.md): Header-only compile-time `boost-ext/di` (`BSL-1.0`), `make_injector`, explicit lifetime scopes (`singleton`, `unique`, `instance`, `deduce`), and compile-time vs complexity trade-offs.
- [04_ecosystem_duckdb_native.md](references/04_ecosystem_duckdb_native.md): Embedded OLAP with `duckdb::Appender`, `flush_count` and `flush_memory_threshold`, typed bound `PreparedStatement::Execute`, and zero-copy Parquet/Arrow queries.
- [05_safety_sanitizers_ub_and_numerics.md](references/05_safety_sanitizers_ub_and_numerics.md): `ASan`/`UBSan`/`TSan` and `libFuzzer` CI, signed-overflow UB, unsigned wraparound, overflow builtins, shift-width guards, `-ffast-math` discipline, quiet-NaN preservation (`f32 -> bf16`), and `memcpy` bit punning.
- [06_architecture_decisions_and_adr.md](references/06_architecture_decisions_and_adr.md): Socratic ABI/language intake questions, C vs C++20/23 decision matrix, stop-until-confirmed gate, and ADR drafting contract.
- [06_architecture_delivery_pipeline.md](references/06_architecture_delivery_pipeline.md): Six-phase gated delivery pipeline (`Frame -> Ownership & ABI Gate -> Build -> Lifetime & UB Audit -> Hygiene + Sanitizers -> Ship`), `GATE-1/2/3`, 3-cycle retry caps, rollback, and per-phase checklists.

## Common task playbooks

Decision sketches combining references and examples for common native tasks
(adding a `libuv` daemon loop, writing a `-fno-exceptions` C++20/23 module,
embedding DuckDB bulk ingest, wiring compile-time DI, and hardening numeric/CMake
builds) live in [references/common-task-playbooks.md](references/common-task-playbooks.md).

## Pre-flight checklist before declaring work done

Walk this checklist whenever you create or modify C, C++20/23, or `CMakeLists.txt`
files. Report each check with its exact command or static evidence.

- [ ] Target language standard (`C11/C17` or `C++20/23`), ABI boundary (thin `extern "C"` or internal C++), and exception policy are explicit.
- [ ] Every `libuv` handle is checked with `uv_is_closing` before `uv_close` and freed strictly inside `close_cb` (zero synchronous `free` after `uv_close`).
- [ ] Every `uv_async_send` call is paired with a separate synchronized queue drained until empty in the async callback.
- [ ] `uv_alloc_cb` uses bounded caller-owned buffers recycled on every `uv_read_cb` exit path including `nread < 0` (`UV_EOF` / error), and negative `UV_ERRNO_MAP` return codes are checked and logged via `uv_err_name` / `uv_strerror`.
- [ ] Every `absl::StatusOr` or `std::expected` return is marked `[[nodiscard]]` / `ABSL_MUST_USE_RESULT` and checked via `.ok()` / `.has_value()` before value access.
- [ ] Zero naked owning `new`/`delete`, zero manual `.lock()` / `.unlock()` calls, and zero unnecessary `std::shared_ptr` cycles.
- [ ] Zero dangling `std::string_view`, `std::span`, or `absl::Span` returns; view getters carry lifetime bounds and `string_view::data()` is never passed where NUL termination is required.
- [ ] Integer wraparound, shifts, and narrowing conversions avoid signed-overflow UB and raw C-style narrowing casts; shift counts stay within `[0, bit_width - 1]`.
- [ ] Floating-point code avoids global `-ffast-math` across IEEE-754 invariants, preserves quiet NaNs on narrowing conversions, and uses `memcpy` for bit punning.
- [ ] DuckDB ingest uses `duckdb::Appender` with explicit `flush_count` / `flush_memory_threshold` and typed bound `PreparedStatement::Execute` (zero SQL concatenation).
- [ ] Implementation symbols default to `static` (C) or anonymous namespace (C++), with `const`/`constexpr` defaults and narrow public ABI headers.
- [ ] `CMakeLists.txt` enables `-Wall -Wextra -Werror`, `-Wconversion`, and configurable `ASan`, `UBSan`, and `TSan` options for CI (plus fuzzing targets for untrusted parsers).
- [ ] External build verification passed in CI (or explicitly reported as `[ ]` not run in static-only contexts).

## Conventions used across this skill

- Checklist notation: `[+]` pass/done, `[-]` fail/not-done, `[ ]` not yet assessed.
- Normative keywords (`MUST`, `MUST NOT`, `SHALL`, `SHOULD`, `MAY`) follow RFC 2119.
- `CppCoreGuidelines` items are cited by **rule ID only** (`I.11`, `R.1`, `R.3`, `R.11`, `R.20`, `R.21`, `R.30`, `ES.46`, `ES.47`); zero verbatim prose or code is copied.
- `libuv` and `abseil-cpp` concepts use original minimal examples with zero copied `CC-BY-4.0` documentation prose.
- `boost-ext/di` uses the permissive Boost Software License (`BSL-1.0`), distinct from HashiCorp Business Source License.
- `examples/` folders are compact, static-clean skeletons for pattern demonstration; do not claim compilation or sanitizer runtime execution without running an external CMake build.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, the ADR template
structures pre-code decisions, and examples show how the pieces line up:

- `references/` -- capability-indexed deep dives and playbooks. Read the single file matching your task before editing.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS acceptance-clause template for pre-code ABI and ownership decisions.
- `examples/README.md` -- index mapping each example skeleton to its paired reference.
- `examples/libuv_event_loop/` -- C11 `libuv` owner with two-phase `uv_close` -> `close_cb` teardown, synchronized queue paired with `uv_async_send`, error checks, and sanitizer-ready `CMakeLists.txt`.
- `examples/cpp20_statusor_raii/` -- C++20/23 reader using `std::unique_ptr`, `absl::StatusOr` with `.ok()` guards (plus `std::expected` note), non-dangling `std::span`, `absl::MutexLock`, checked `static_cast`, and sanitizer-ready `CMakeLists.txt`.
- `examples/safe_fixed_point_cmake/` -- UB-free unsigned-shift fixed-point arithmetic, quiet-NaN-preserving `f32 -> bf16` narrowing helper using `std::memcpy`, bounds checks, and `-Wall -Wextra -Werror` plus `ASan`/`UBSan`/`TSan` CMake options.
