# Architecture: Pre-Code Socratic Intake, Decision Matrix & ADR

Use this workflow **before** scaffolding CMake targets, `libuv` loops, C ABI
headers, or C++20/23 wrappers so ownership, teardown, error handling, and
sanitizer gates are decided explicitly up front.

## 1. Hard Intake Gate

- Do **not** scaffold targets or export public ABI headers until Questions 1--5
  below are answered and the 1-page ADR is approved.
- Keep intake read-only and advisory: no file mutations or premature builds
  while resolving ABI and lifetime trade-offs.

## 2. Five Socratic Intake Questions

1. **ABI & Language (`C11/C17` vs `C++20/23`)**: Does a thin `extern "C"` ABI
   suffice for cross-language / FFI hosts, or do existing same-toolchain
   dependencies require C++20/23 (`RAII`, `absl::StatusOr`, `absl::Span`)?
2. **Ownership & Teardown**: How is two-phase **`uv_close` -> `close_cb`**
   teardown enforced in C, and are raw owning pointers banned in C++
   (`std::unique_ptr`, `ABSL_ATTRIBUTE_LIFETIME_BOUND`)?
3. **Error Contract**: Negative `UV_ERRNO_MAP` codes (C), `absl::StatusOr`
   (`ABSL_MUST_USE_RESULT`), or C++23 `std::expected` (`[[nodiscard]]`) with
   checked `.ok()` / `.has_value()` access?
4. **Numeric & SIMD UB Hygiene**: Which math paths require unsigned wraparound,
   overflow builtins, or widening+clamp (zero signed-overflow UB), and how are
   quiet NaNs preserved on narrowing conversions (`f32 -> bf16`)?
5. **Sanitizers & Visibility**: Will CI enforce `ASan` + `UBSan` + `TSan`,
   `-Wall -Wextra -Werror -Wconversion`, and hidden default visibility
   (`static` / anonymous namespace) with narrow exported symbols?

## 3. C / C++20/23 Decision Matrix

| Decision | Recommended Default | Alternative | When Alternative Wins |
| --- | --- | --- | --- |
| **ABI Surface** | Thin C ABI (`extern "C"`) | Direct C++ ABI | Same-compiler, same-stdlib monorepo only |
| **C Loop Teardown** | Free strictly inside `uv_close` `close_cb` | None | Synchronous free is always use-after-free |
| **C++ Errors** | `absl::StatusOr` / `std::expected` + checked access | Exceptions | Only when `-fno-exceptions` is NOT enabled and exceptions stop before `extern "C"` |
| **C++ Buffers** | `absl::Span` / `std::span` / `std::string_view` w/ lifetime bounds | Owned `std::vector` / `std::string` | Crossing thread, callback, or async lifetime boundaries |
| **C++ DI** | Plain constructor injection (small graphs) | `boost-ext/di` (`BSL-1.0`) | Large swappable graphs with acceptable template compile time |
| **CI Gates** | `ASan` + `UBSan` + `TSan` + `-Werror -Wconversion` | Release-only builds | Never acceptable for native production code |

## 4. Stop-Until-Confirmed & Output Contract

1. Flag unsafe plans immediately (post-`uv_close` `free`, unchecked `.value()`,
   dangling `string_view`, naked `new`/`delete`, signed-overflow checks, global
   `-ffast-math`).
2. Draft the 1-page ADR using the skill's `assets/adr-template.md` template.
3. Wait for explicit confirmation (`APPROVED`) before creating build files or
   exporting public ABI headers.
