# C & C++20/23 Native Engineering (Subject C)

- **Domain**: `c-cpp-native` (Subject C -- **Active**, platform-specific Stage 4 skill: `skills/c-cpp/`)
- **Target Scope**: Production C11/C17 (w/ `libuv`) and Modern C++20/23 (w/ Abseil + RAII/lifetime ownership rules); contrasted against C# `.NET <= 10`
- **Side**: Systems / Runtime / Native Library / Async Network Daemon / FFI Boundary
- **Justification Rubric**: [`../../methodology.md`](../../methodology.md) (5-Pillar Rubric: Correctness/Concurrency, Security/Threat, Performance/Memory, Maintainability/Portability, Operational/Licensing/Cost)
- **Primary Evidence**: `INV-020/03` (`P01`--`P08`, `P15`--`P16`)
- **Upstream Subject B & A Links**: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md), [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
- **Paired Rust Companion**: [`rust-native.md`](../../rust/core/rust-native.md)
- **License Hygiene**: MIT (`libuv/libuv` code; `libuv` docs `CC-BY-4.0` -- original synthesis only), Apache-2.0 (`abseil/abseil-cpp`). **`isocpp/CppCoreGuidelines` carries a custom Standard C++ Foundation license** ("personal or internal business use only"): **rule IDs/line references ONLY, ZERO verbatim prose or code copied.** All snippets below are minimal, original illustrations.

---

## 1. Context & When to Apply

Apply this document when building or auditing native C11/C17 (`libuv`) or Modern C++20/23 libraries, high-throughput native daemons, audio DSP engines (Subject E), or ABI boundaries consumed from `.NET`/JVM/Python hosts.

Core invariants:
- **Zero-copy view safety**: C `(ptr, len)` and C++ `std::span`/`absl::Span`/`std::string_view` avoid copies, requiring explicit `ABSL_ATTRIBUTE_VIEW`/`ABSL_ATTRIBUTE_LIFETIME_BOUND` checks so views never outlive their backing owner.
- **Immutability & visibility defaults**: Prefer `const`/`constexpr` by default, keeping internal symbols `static` (C) or in anonymous namespaces / internal linkage (C++), exporting only narrow C ABI surfaces.
- **Two-phase async teardown**: `libuv` marks handles closing with `uv_close` and completes deallocation strictly inside `close_cb`.

*(Note: `absl/container` was excluded from the sparse checkout in `INV-020/03`, so `InlinedVector`/`flat_hash_map` are not cited by source line here.)*

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Anti-Pattern | 5-Pillar Justification Summary | Primary Evidence |
| --- | :---: | --- | --- | --- |
| `BP-01` | `[+]` | Two-phase `uv_close` -> `close_cb` & coalescing `uv_async_send` | Eliminates UAF during loop teardown; atomic wake coalescing pairs cleanly with separate queues | `INV-020/03` `P01`, `P02` |
| `BP-02` | `[+]` | Caller-owned `uv_alloc_cb` & canonical negative `UV_ERRNO_MAP` codes | Enables zero-copy slab/arena reuse without hidden mallocs; normalizes OS error decoding | `INV-020/03` `P03` |
| `BP-03` | `[+]` | `absl::StatusOr<T>` / `std::expected`, RAII `MutexLock` & ownership rules | Prevents dropped errors and manual unlock/delete leaks (`I.11`, `R.1`/`R.3`/`R.11`/`R.20`/`R.21`/`R.30`, `ES.46`/`47`) | `INV-020/03` `P05`, `P07` |
| `BP-04` | `[+]` | Lifetime-annotated zero-copy views (`Span`, `string_view`, `ClippedSubstr`) | Avoids copies and out-of-range throws while enabling compiler lifetime diagnostics | `INV-020/03` `P06` |
| `BP-05` | `[+]` | UB-free native numerics, quiet-NaN preservation, explicit casts & sanitizers | Eliminates signed-overflow UB; CI enforces `-Wall -Wextra -Werror` and ASan/UBSan/TSan | `INV-020/03` `P15`, `P16` |
| `CP-01` | `[ ]` | C (`libuv`) vs. C++20/23 (Abseil) ABI & runtime selection | Balances tiny stable C ABI vs. zero-GC C++ RAII/templates | `INV-020/03` Sec 2 |
| `CP-02` | `[ ]` | Narrow raw-pointer / FFI boundary encapsulation | Required for OS/ABI/SIMD edges; keep raw pointer math inside tiny bounds-checked wrappers | `INV-020/03` Sec 2, 4 |
| `AP-01` | `[-]` | Freeing `uv_handle_t` immediately after `uv_close()` | Deterministic use-after-free while `libuv` finishes closing the handle on the next tick | `INV-020/03` `P04` |
| `AP-02` | `[-]` | Unchecked `StatusOr::value()`, dangling views & naked `new`/`delete` | Terminates under `-fno-exceptions`, reads freed stack memory, and leaks on early returns | `INV-020/03` `P08` |
| `AP-03` | `[-]` | Unchecked signed integer overflow or shipping C/C++ CI without sanitizers | Optimizing compilers delete overflow bounds checks and miss UAF/races until production | `INV-020/03` `P15` |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `BP-01` `[+]`: Two-Phase `uv_close` Teardown & Coalescing `uv_async_send`

- **Evidence**: `libuv/libuv @ a60e2b5` (`include/uv.h` L362, L533, L1008; `src/unix/core.c` L161--L164, L305--L316, L379; `src/unix/async.c` L81, L110, L146--L152).
- **Why Best Practice**: `uv_close` marks handles `UV_HANDLE_CLOSING` and defers completion to `close_cb` on a subsequent tick; keeping handle memory alive until `close_cb` prevents use-after-free. `uv_async_send` coalesces atomic wake flags cleanly when paired with an external mutex/lock-free queue.
- **Why Not Alternatives**: Freeing immediately after `uv_close` corrupts active loop lists; assuming 1:1 `uv_async_send` -> callback delivery silently drops work payloads.
- **Original Minimal Snippet (C)**:

```c
static void on_handle_closed(uv_handle_t* handle) {
    free(handle->data);
    free(handle);
}

static void close_safely(uv_handle_t* handle) {
    if (!uv_is_closing(handle)) {
        uv_close(handle, on_handle_closed);
    }
}
```

### `BP-02` `[+]`: Caller-Owned `uv_alloc_cb` & Negative Errno Map

- **Evidence**: `libuv/libuv @ a60e2b5` (`include/uv.h` L103--L222, L352, L454--L457).
- **Why Best Practice**: Supplying pooled slabs or ring arenas in `uv_alloc_cb` avoids per-read `malloc`/`free` churn; decoding negative `UV_ERRNO_MAP` status codes via `uv_err_name`/`uv_strerror` normalizes OS errors uniformly.
- **Why Not Alternatives**: Hidden per-packet heap allocations hurt tail latency.

### `BP-03` `[+]`: `absl::StatusOr<T>`, Scoped `MutexLock` RAII & Ownership Principles

- **Evidence**: `abseil/abseil-cpp @ 0421b82` (`absl/status/statusor.h` L136, L165--L187, L247--L278; `absl/synchronization/mutex.h` L32--L52, L86, L167); `isocpp/CppCoreGuidelines @ 5baf9fe` (rule IDs only: `I.11` L1232, `R.1` L9429/L9461, `R.3` L9431/L9565, `R.11` L9439/L9782, `R.20` L9447/L9915, `R.21` L9448/L9939, `R.30` L9452/L10054, `ES.46` L10300/L12014, `ES.47` L10301/L12066).
- **Why Best Practice**: `absl::StatusOr<T>` (`ABSL_MUST_USE_RESULT`) prevents silent error ignoring even under `-fno-exceptions`, and RAII `MutexLock`/`unique_ptr` prevents forgotten unlocks and leak-on-early-return bugs.
- **Why Not Alternatives**: Sentinel integers or manual `new`/`delete` leak across error paths.
- **Original Minimal Snippet (C++20)**:

```cpp
#include "absl/status/statusor.h"

namespace {
absl::StatusOr<int> ParsePort(int raw_port) {
    if (raw_port < 1 || raw_port > 65535) {
        return absl::InvalidArgumentError("port out of range");
    }
    return raw_port;
}
} // namespace
```

### `BP-04` `[+]`: Lifetime-Annotated Zero-Copy Views (`Span`, `string_view`)

- **Evidence**: `abseil/abseil-cpp @ 0421b82` (`absl/types/span.h` L28--L38, L182, L466; `absl/strings/string_view.h` L20--L53).
- **Why Best Practice**: `absl::Span<T>` (`ABSL_ATTRIBUTE_VIEW`) and `std::string_view` (`ClippedSubstr`, `ABSL_ATTRIBUTE_LIFETIME_BOUND`) slice read-only memory without copies and let Clang lifetime diagnostics flag dangling returns.
- **Why Not Alternatives**: Passing `const std::string&` forces heap allocation on literals or sliced substrings.

### `BP-05` `[+]`: UB-Free Native Numerics, Cast Safety & CI Sanitizers

- **Evidence**: `INV-020/03` `P15`, `P16`; Subject B [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md).
- **Why Best Practice**: Perform wrapping fixed-point arithmetic through unsigned casts (eliminating signed-overflow UB), preserve quiet-NaN bits on narrowing, and compile CI tests under `-Wall -Wextra -Werror` + **ASan + UBSan + TSan**.
- **Why Not Alternatives**: Unsanitized C/C++ builds allow optimizing compilers to elide signed-overflow bounds checks silently.

### `CP-01` `[ ]`: C (`libuv`) vs. C++20/23 (Abseil) Selection

- **Apply Only When**: Use **C + `libuv`** for minimal C ABI shims or tiny event-loop embeds; use **C++20/23 + Abseil** for large C++ DSP/engine ecosystems needing zero GC and RAII.
- **Do NOT Apply When**: Writing new untrusted network parsers in raw C when safe Rust is viable (`rust-native.md`).
- **Why Conditional**: ABI minimalism vs. compile-time ownership guarantees trade off directly.

### `CP-02` `[ ]`: Narrow FFI / Raw-Pointer Boundary Encapsulation

- **Apply Only When**: Wrapping OS syscalls, SIMD intrinsics, or C ABI callbacks inside a tiny audited wrapper checking `ptr != nullptr && len >= 0`.
- **Do NOT Apply When**: Spreading raw pointer arithmetic through domain logic.
- **Why Conditional**: ABI/SIMD edges require raw pointers, while uncontained pointer math invites memory corruption.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `AP-01` `[-]`: Immediate Post-`uv_close` Handle Deallocation

- **What It Looks Like**: Calling `uv_close(handle, NULL); free(handle);` synchronously.
- **Why It Is a Bad Practice**: Verified in `libuv/libuv @ a60e2b5` (`src/unix/core.c` L161--L164, L308; `INV-020/03` `P04`). `libuv` accesses the handle on the next loop tick during `uv__finish_close`, causing deterministic UAF corruption.
- **Replace With**: Pass a `close_cb` and free handle/associated data exclusively inside `close_cb` (`BP-01`).

### `AP-02` `[-]`: Unchecked `StatusOr::value()`, Dangling Views & Naked `new`/`delete`

- **What It Looks Like**: Calling `*status_or` without checking `ok()`, returning `std::string_view` to a local `std::string`, or manual `new`/`delete` across early-return paths.
- **Why It Is a Bad Practice**: Verified in `abseil/abseil-cpp @ 0421b82` (`absl/status/statusor.h` L175--L182, `string_view.h` L44--L46; `INV-020/03` `P08`).
- **Replace With**: Check `ok()` / `std::expected`, annotate `ABSL_ATTRIBUTE_LIFETIME_BOUND`, and manage resources via RAII (`BP-03`/`BP-04`).

### `AP-03` `[-]`: Ignored Signed-Overflow/Narrowing UB & Missing Sanitizer CI

- **What It Looks Like**: Signed-integer overflow relying on two's complement or CI running only `-O2` unit tests without ASan/UBSan/TSan.
- **Why It Is a Bad Practice**: `INV-020/03` `P15`. Optimizing compilers assume signed overflow never occurs and eliminate overflow guards.
- **Replace With**: Unsigned modular math or explicit pre-checks + ASan/UBSan/TSan CI builds (`BP-05`).

---

## 5. Production Hardening & Review Checklist

- [ ] `libuv` handles stay allocated until `close_cb` runs; `uv_async_send` wakeups drain a separate synchronized queue.
- [ ] Zero-copy views (`Span`, `string_view`) never outlive backing storage.
- [ ] Error-returning C++ APIs use `[[nodiscard]]` / `absl::StatusOr<T>` and check `ok()` before dereferencing.
- [ ] Synchronization uses scoped RAII locks (`MutexLock`) with zero naked `new`/`delete`.
- [ ] CI test suites run Clang-Tidy, `-Wall -Wextra -Werror`, and ASan + UBSan + TSan.
- [ ] Native numeric code eliminates signed-overflow UB and uses internal linkage (`static` / anonymous namespace) by default.

---

## 6. Source Citations

- Rubric: [`../../methodology.md`](../../methodology.md)
- Subject C Research: `INV-020/03` (`03-c-cpp-and-rust-native-idioms.md`) (`P01`--`P08`, `P15`--`P16`)
- Upstream Subject B Docs:
  - [`../../hardware/arithmetic/numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md)
  - [`../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
- Upstream Subject A Docs:
  - [`../../pl/compilers-types-vms/type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md)
  - [`../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
