# Core Style, Ownership Rule IDs & Linkage Defaults

Distilled from cross-source engineering best practices and official documentation.
Rule IDs from `isocpp/CppCoreGuidelines` are referenced by ID only with zero
verbatim copy.

## 1. Normative Rules (RFC 2119)

1. **`libuv` teardown (C)**: Code **MUST** free `uv_handle_t` and `handle->data`
   memory strictly inside the `uv_close` `close_cb` callback -- **NEVER**
   immediately after calling `uv_close`.
2. **`libuv` cross-thread wakes (C)**: Code **MUST** pair coalescing
   `uv_async_send` with a separate synchronized queue. Use caller-owned
   `uv_alloc_cb` arenas and check negative `UV_ERRNO_MAP` return values.
3. **C++ error & lock hygiene**: Fallible functions **SHOULD** return
   `absl::StatusOr` (`ABSL_MUST_USE_RESULT`) or `std::expected` (`[[nodiscard]]`)
   and callers **MUST** check `.ok()` / `.has_value()` before reading the value.
   Critical sections **MUST** use RAII locks (`absl::MutexLock`,
   `absl::ReaderMutexLock`, `absl::WriterMutexLock`, or `std::lock_guard`) and
   predicate-based `absl::Condition`.
4. **C++ ownership rule IDs**: Apply `I.11`, `R.1`, `R.3`, `R.11`, `R.20`,
   `R.21`, `R.30`, `ES.46`, and `ES.47` (details in Section 3).
5. **Zero-copy views**: Prefer `absl::Span`, `std::span`, `std::string_view`,
   and `absl::ClippedSubstr` with lifetime-bound annotations; **MUST NOT** return
   views pointing into destroyed stack locals or temporaries.
6. **Numerics & linkage**: Eliminate signed-overflow and narrowing-cast UB,
   preserve quiet-NaN semantics across FFI, and default to `const` / `constexpr`
   and internal linkage (`static` in C, anonymous namespace in C++).

## 2. Positive Replacement Table

| Use This (Preferred Idiom) | Instead Of (Unsafe Form) |
| --- | --- |
| Free `uv_handle_t` strictly inside `close_cb` | `uv_close(h, cb); free(h);` (use-after-free) |
| `uv_async_send` + separate synchronized queue | Assuming 1:1 wake-to-callback delivery |
| Caller-owned `uv_alloc_cb` + `UV_ERRNO_MAP` checks | Per-packet `malloc` / ignored negative errno |
| `absl::StatusOr` / `std::expected` + `.ok()` check | Unchecked `.value()` / silent sentinel integers |
| RAII `absl::MutexLock` / `std::unique_ptr` (`R.1`/`R.11`) | Naked `new`/`delete` / manual `.lock()` & `.unlock()` |
| Lifetime-bound `Span` / `string_view` / `ClippedSubstr` | Dangling view / heap-copy substring |
| Unsigned wraparound / checked `static_cast` | Signed-overflow UB / C-style `(int16_t)x` cast |
| `static` (C) / anonymous namespace (C++) | Accidental exported global symbol pollution |

## 3. `CppCoreGuidelines` Principle IDs (IDs Only)

- **`I.11`**: Never transfer ownership via a raw pointer (`T*`).
- **`R.1`**: Manage resources strictly through RAII handles (scope-bound lifetime).
- **`R.3`**: Raw pointers (`T*`) are non-owning observers only.
- **`R.11`**: Avoid naked `new` and `delete` in application code; use factory helpers (`std::make_unique`, `std::make_shared`).
- **`R.20`**: Use `std::unique_ptr` to represent sole ownership.
- **`R.21`**: Use `std::shared_ptr` only when ownership is genuinely shared across independent lifetimes.
- **`R.30`**: Pass smart pointers as parameters only when the callee explicitly participates in ownership transfer or sharing; otherwise pass `T&` or non-owning `T*`.
- **`ES.46`**: Avoid lossy implicit narrowing conversions; use checked explicit casts.
- **`ES.47`**: Use `nullptr` instead of `0` or `NULL` in C++.

## 4. Linkage, Immutability & Formatting Defaults

- **C11/C17**: Mark module-internal functions and file-scope tables `static`.
  Prefix exported ABI symbols consistently (for example, `mylib_loop_create`),
  qualify read-only pointer parameters `const`, and expose opaque structs in
  public headers so ABI layout stays decoupled.
- **C++20/23**: Place internal helpers inside anonymous `namespace { ... }`
  blocks, default variables and methods to `const` / `constexpr`, mark exported
  headers explicitly when compiling with `-fvisibility=hidden`, and keep
  public headers minimal and warning-clean under `-Wall -Wextra -Werror`.

## 5. Quick Style Checklist

- [ ] `uv_handle_t` freed strictly inside `uv_close` `close_cb`.
- [ ] `uv_async_send` paired with separate queue; `UV_ERRNO_MAP` handled.
- [ ] `absl::StatusOr` / `std::expected` checked via `.ok()` / `.has_value()` before value access; RAII locks used everywhere.
- [ ] Zero naked `new`/`delete`, zero manual `.lock()` / `.unlock()`, zero dangling views.
- [ ] UB-free casts, quiet-NaN safety, `const`/`constexpr`, and internal-linkage defaults enforced.
