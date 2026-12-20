# C11/C17 & C++20/23 Core Audit Rubric

## Severity Definitions

- **BLOCK**: Memory corruption, use-after-free, dangling view, undefined behavior, or unchecked error abort.
- **CONCERNS**: Missing coalescing queue, missing sanitizer CI, ignored negative `UV_ERRNO_MAP`, or unsafe narrowing cast.
- **INFO**: Style, immutability, or internal-linkage suggestions (`const`/`constexpr`, `static`, anonymous namespace).

## Audit Rules

1. **`BLOCK` -- Post-`uv_close` Use-After-Free**: Verify `uv_is_closing` guards `uv_close` and both `free(handle)` and `free(handle->data)` execute strictly inside `close_cb` on a later loop tick.
2. **`BLOCK` -- Unchecked `StatusOr` / `std::expected` or Dangling View**: Verify `.ok()` / `.has_value()` precedes `.value()` or dereference, view getters carry lifetime bounds, and views never reference local temporaries or pass `string_view::data()` where NUL termination is required.
3. **`BLOCK` -- Naked Ownership or Manual Lock**: Replace raw owning `new`/`delete` and manual `.lock()`/`.unlock()` calls with `std::unique_ptr` / `std::make_unique` and scoped RAII guards (`absl::MutexLock`, `std::lock_guard`).
4. **`BLOCK` -- Numeric UB / Quiet-NaN Loss**: Flag signed-integer overflow checks vulnerable to UB optimization, signed left shifts, unguarded shift counts `>= bit_width`, strict-aliasing casts, global `-ffast-math` on IEEE-754 logic, and `f32 -> bf16` narrowing that drops quiet NaNs.
5. **`CONCERNS` -- Coalescing `uv_async_send` Loss**: Flag designs assuming 1:1 `uv_async_send` to callback delivery without a bounded synchronized queue drained until empty.
6. **`CONCERNS` -- Unchecked `libuv` Buffers / Errors**: Verify `uv_alloc_cb` uses bounded pools, `uv_read_cb` recycles buffers on `nread <= 0` (`UV_EOF` and errors), and negative `UV_ERRNO_MAP` codes are decoded via `uv_err_name`/`uv_strerror`.
7. **`CONCERNS` -- Missing Sanitizer / Warning CI**: Verify `CMakeLists.txt` enables `-Wall -Wextra -Werror` (or `/W4 /WX`) and separate `ASan`+`UBSan` and `TSan` build options.
8. **`INFO` -- Linkage & Visibility Defaults**: Suggest `static` (C), anonymous namespaces (C++), `const`/`constexpr`, and hidden default symbol visibility for internal helpers.
