# Examples

Curated, minimal native skeletons demonstrating how the patterns from
`references/` line up in real C11, Modern C++20/23, and CMake source files.
These examples are static-reference skeletons -- inspect them alongside their
paired reference before adapting them to a buildable project with installed
dependencies (`libuv`, `abseil-cpp`).

| Folder | Paired references | Key patterns shown |
| --- | --- | --- |
| `libuv_event_loop/` | `references/02_c_libuv_event_loops_and_teardown.md`, `references/02_c_libuv_arenas_buffers_and_errors.md`, `references/01_core_cmake_and_build_hygiene.md` | Two-phase `uv_close` -> `close_cb`, `uv_is_closing` guard, coalescing `uv_async_send` paired with bounded mutex-guarded queue, `UV_ERRNO_MAP` error decoding, sanitizer-ready `CMakeLists.txt` |
| `cpp20_statusor_raii/` | `references/03_cpp_raii_statusor_and_expected.md`, `references/03_cpp_views_lifetimes_and_ownership.md`, `references/01_core_style_and_linkage.md` | `std::unique_ptr` sole ownership, `absl::StatusOr` with immediate `.ok()` guard (plus `std::expected` note), non-dangling `std::span` / `std::string_view`, `absl::MutexLock`, checked `static_cast`, sanitizer-ready `CMakeLists.txt` |
| `safe_fixed_point_cmake/` | `references/05_safety_sanitizers_ub_and_numerics.md`, `references/01_core_cmake_and_build_hygiene.md` | Unsigned-shift hygiene, shift-width guards, saturating Q15 math, quiet-NaN-preserving `f32 -> bf16` via `std::memcpy`, `-Wall -Wextra -Werror` and `ASan`/`UBSan`/`TSan` CMake options |

Read each example top-to-bottom alongside its paired reference. The reference
explains *why*; the example shows *how the pieces wire together*.

Namespace and symbol prefixes (`example_*`, `example::`) are placeholders for
clarity; rename them to match your library's ABI prefix when copying.
