# CMake Configuration, Warnings, Visibility & ABI Hygiene

Distilled from cross-source engineering best practices and official documentation.

## 1. Warning-as-Error Baseline

Every native target **SHOULD** compile cleanly under strict warnings in CI so
narrowing bugs, missing returns, sign mismatches, and uninitialized reads fail
early rather than silently corrupting production memory.

- **Clang / GCC**: `-Wall -Wextra -Werror -Wconversion -Wsign-conversion -Wshadow -Wpedantic`
  (add `-Wlifetime` or Clang-Tidy checks where supported).
- **MSVC**: `/W4 /WX` (plus `/permissive-` and `/analyze` in CI lanes).
- Avoid suppressing warnings globally across a target. Scope any justified
  suppression to a single line with an inline rationale.

## 2. Configurable Sanitizer Options

Expose explicit CMake boolean options (default `OFF` for release builds, `ON` in
dedicated CI matrix jobs) rather than hard-coding sanitizer flags:

```cmake
option(PROJECT_ENABLE_ASAN "Enable AddressSanitizer" OFF)
option(PROJECT_ENABLE_UBSAN "Enable UndefinedBehaviorSanitizer" OFF)
option(PROJECT_ENABLE_TSAN "Enable ThreadSanitizer" OFF)
```

- **Mutually exclusive note**: `TSan` cannot be combined with `ASan` in the same
  binary; validate that incompatible combinations fail loudly at configure time
  with `message(FATAL_ERROR ...)`.
- Pair `ASan` and `UBSan` together in one CI lane (`-fsanitize=address,undefined
  -fno-omit-frame-pointer`), and run `TSan` in a separate lane
  (`-fsanitize=thread -fno-omit-frame-pointer`).
- Add `-fno-sanitize-recover=all` in CI so `UBSan` exits non-zero on the first
  undefined behavior event.

## 3. Exception Policy & Visibility Controls

- **Libraries exposed across ABI boundaries or built with `-fno-exceptions`**:
  - Prefer `absl::StatusOr` or C++23 `std::expected` internally and integer
    status codes across `extern "C"` boundaries.
  - Catch any third-party C++ exceptions strictly inside the `extern "C"` shim
    if exceptions are enabled; letting an exception unwind across C frames is UB.
- **Hidden default visibility**:
  - Set `C_VISIBILITY_PRESET hidden` and `CXX_VISIBILITY_PRESET hidden` with
    `VISIBILITY_INLINES_HIDDEN ON`.
  - Export only intentional public ABI symbols via an explicit export macro
    (`__attribute__((visibility("default")))` / `__declspec(dllexport)`).

## 4. ABI Versioning & Artifact Hygiene

- Set `VERSION` and `SOVERSION` on shared libraries (`soname` / semver) so
  breaking ABI changes bump the major version cleanly.
- Keep public C headers strictly C11-compatible (wrapped with
  `#ifdef __cplusplus extern "C" { #endif` guards) and avoid exposing STL or
  Abseil types in cross-compiler ABI headers.
- Run `abi-compliance-checker` or exported-symbol diff checks before cutting
  releases, and keep previous verified artifacts available for rollback.

## 5. Checklist

- [ ] `CMakeLists.txt` enables `-Wall -Wextra -Werror` (or `/W4 /WX`) and `-Wconversion`.
- [ ] Configurable `ASan`, `UBSan`, and `TSan` CMake options exist and reject `ASan`+`TSan`.
- [ ] `-fno-sanitize-recover=all` is active in CI sanitizer builds.
- [ ] Default symbol visibility is `hidden` with explicit export macros.
- [ ] Shared library `VERSION` and `SOVERSION` reflect ABI compatibility.
