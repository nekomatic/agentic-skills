# C & C++20/23 Core Gate Rules

Provenance: `libuv` (`MIT`), `abseil-cpp` (`Apache-2.0`), and rule IDs only
from `isocpp/CppCoreGuidelines` (zero verbatim copy; `CC-BY-4.0` `libuv` docs
excluded).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `CCP001` | `ERROR` | `free(` / `delete ` immediately following `uv_close(` | Use-after-free while `libuv` finishes closing the handle on a subsequent loop tick | Free handle memory strictly inside `close_cb` |
| `CCP002` | `ERROR` | `status_or.value()` without preceding `.ok()` check | Terminates under `-fno-exceptions` or triggers UB on error statuses | Check `if (!result.ok())` before calling `.value()` |
| `CCP003` | `ERROR` | Naked `new`/`delete` outside smart-pointer factories | Leaks heap allocations across early returns or exceptions | Use `std::make_unique`/`std::unique_ptr` and RAII (`R.1`/`R.11`/`R.20`/`R.21`) |
| `CCP004` | `ERROR` | Returning `std::string_view` or `absl::Span` bound to local storage | Creates dangling non-owning view pointers into destroyed stack frames | Return owning value or annotate `ABSL_ATTRIBUTE_LIFETIME_BOUND` |
| `CCP005` | `ERROR` | Signed-integer left-shift UB (`int16_t`/`int32_t`/`int64_t` cast shifted left) | Optimizing compilers assume signed overflow never happens and elide checks | Cast to unsigned width before shifting and guard shift counts |
| `CCP006` | `WARN` | `uv_async_send(` lacking paired queue/mutex context | Multiple `uv_async_send` calls coalesce; missing queues drop wake payloads | Pair `uv_async_send` with a synchronized queue and drain until empty |
| `CCP007` | `WARN` | Raw C-style narrowing cast `(int)`/`(int16_t)` or manual `.lock();` | Hides truncation/sign loss (`ES.46`/`ES.47`) and risks forgotten unlocks | Use explicit checked `static_cast` and scoped RAII locks |
| `CCP008` | `WARN` | `CMakeLists.txt` missing ASan/UBSan/TSan options or `-Werror` | Ships latent UB, data races, and uninitialized reads undetected | Enable `-Wall -Wextra -Werror` and sanitizer CI builds |

## Configuration Options

`assets/c-cpp-core-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
