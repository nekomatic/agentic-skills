# ADR-NNN: <C / C++20/23 Component Title>

- **Status**: Proposed | Approved
- **Language / ABI**: `<C11/C17 | C++20/23 | Thin C ABI>`
- **Exception Policy**: `<None (-fno-exceptions) | Exceptions Enabled (boundary-caught)>`
- **Sanitizers**: `<ASan / UBSan / TSan>`

## Context

<Problem statement, callers, FFI boundaries, latency/memory bounds, and target OS/compiler toolchains.>

## Decision

- **ABI & linkage**: <Thin `extern "C"` boundary or same-toolchain C++ ABI; `static` / anonymous-namespace defaults.>
- **Ownership & teardown**: <Two-phase `uv_close` -> `close_cb` in C; RAII `std::unique_ptr` / `absl::MutexLock` in C++.>
- **Error contract**: <Negative `UV_ERRNO_MAP` codes / `absl::StatusOr` / `std::expected` with checked access.>
- **Views & lifetime bounds**: <`std::span` / `absl::Span` / `std::string_view` with lifetime bounds or owning copies across threads.>
- **Numeric & UB guards**: <Unsigned wraparound / overflow builtins / guarded shifts / quiet-NaN preservation / no global `-ffast-math`.>
- **CI gates**: <`-Wall -Wextra -Werror -Wconversion`, `ASan` + `UBSan` + `TSan`, optional `libFuzzer`.>

## Consequences

- **Positive**: <Deterministic teardown, zero-copy safety, predictable failure handling.>
- **Trade-offs**: <Extra boilerplate for explicit error checking, queue plumbing, and sanitizer CI runtime.>

## EARS Acceptance Clauses

- WHEN closing a `libuv` handle, THE SYSTEM SHALL check `uv_is_closing` and free handle memory strictly inside `close_cb`.
- WHEN waking a `libuv` loop from another thread via `uv_async_send`, THE SYSTEM SHALL enqueue work into a synchronized queue and drain it until empty in the async callback.
- WHEN returning an `absl::StatusOr` or `std::expected`, THE CALLER SHALL check `.ok()` or `.has_value()` before accessing the contained value.
- WHEN narrowing integer or floating-point values, THE SYSTEM SHALL validate bounds with unsigned/checked arithmetic and preserve quiet-NaN semantics.
- WHEN building test targets in CI, THE BUILD SHALL enforce `-Wall -Wextra -Werror` and execute under `ASan`, `UBSan`, and `TSan`.
