# Common Task Playbooks

Decision sketches that combine the focused references and `examples/` skeletons
for frequent C11/C17 and Modern C++20/23 engineering tasks.

## 1. Stand Up a `libuv` Event Loop with Cross-Thread Work Queue

1. Confirm ABI and shutdown semantics using [06_architecture_decisions_and_adr.md](06_architecture_decisions_and_adr.md).
2. Read [02_c_libuv_event_loops_and_teardown.md](02_c_libuv_event_loops_and_teardown.md)
   for two-phase `uv_close` -> `close_cb`, `uv_walk` shutdown, and
   `uv_async_send` coalescing rules.
3. Read [02_c_libuv_arenas_buffers_and_errors.md](02_c_libuv_arenas_buffers_and_errors.md)
   if the loop reads sockets/pipes so `uv_alloc_cb` uses bounded pools and every
   `nread < 0` path recycles buffers and decodes `UV_ERRNO_MAP`.
4. Mirror the structure of `examples/libuv_event_loop/`.
5. Verify sanitizer options and `-Werror` using [01_core_cmake_and_build_hygiene.md](01_core_cmake_and_build_hygiene.md).

## 2. Add a `-fno-exceptions` C++20/23 Library Module

1. Read [03_cpp_raii_statusor_and_expected.md](03_cpp_raii_statusor_and_expected.md)
   to model fallible APIs with `absl::StatusOr` (or C++23 `std::expected`) and
   guard shared state with RAII `absl::MutexLock` + `absl::Condition`.
2. Read [03_cpp_views_lifetimes_and_ownership.md](03_cpp_views_lifetimes_and_ownership.md)
   for `std::span`/`absl::Span`/`std::string_view`, `ABSL_ATTRIBUTE_LIFETIME_BOUND`,
   and `std::unique_ptr` ownership rules (`I.11`/`R.1`/`R.11`/`R.20`/`R.21`).
3. Keep implementation helpers in an anonymous namespace per [01_core_style_and_linkage.md](01_core_style_and_linkage.md).
4. Mirror `examples/cpp20_statusor_raii/` and enforce clean CI sanitizer lanes.

## 3. Harden Fixed-Point, Narrowing, or Floating-Point Math

1. Read [05_safety_sanitizers_ub_and_numerics.md](05_safety_sanitizers_ub_and_numerics.md)
   for unsigned wraparound, overflow builtins, shift-width guards,
   `std::memcpy`/`std::bit_cast` bit punning, quiet-NaN preservation on
   `f32 -> bf16`, and `-ffast-math` hazards.
2. Mirror `examples/safe_fixed_point_cmake/` for safe unsigned-shift math and
   CMake sanitizer options (`ASan` + `UBSan` with `-fno-sanitize-recover=all`).

## 4. Embed DuckDB for Bulk OLAP Ingestion & Queries

1. Read [04_ecosystem_duckdb_native.md](04_ecosystem_duckdb_native.md) to configure
   `duckdb::Appender` with both `flush_count` and `flush_memory_threshold`.
2. Wrap all queries with typed bound `PreparedStatement::Execute` (zero string
   concatenation) and check `HasError()` on every prepare, execute, and flush.
3. Combine with [03_cpp_raii_statusor_and_expected.md](03_cpp_raii_statusor_and_expected.md)
   to surface errors as `absl::StatusOr` / `std::expected`.

## 5. Wire Compile-Time Dependency Injection (`boost-ext/di`)

1. Verify object-graph size warrants DI using [04_ecosystem_boost_ext_di.md](04_ecosystem_boost_ext_di.md).
2. Keep `boost::di::make_injector` exclusively inside `main()` / the
   composition root; choose explicit `singleton`/`unique`/`instance` scopes.
3. Confirm compile-time budgets stay healthy in CI and avoid `std::shared_ptr`
   cycles across scopes.

## 6. Ship a Native Library Release

1. Walk the 6-phase checklist in [06_architecture_delivery_pipeline.md](06_architecture_delivery_pipeline.md)
   from `GATE-1` through `GATE-3`.
2. Confirm `VERSION`/`SOVERSION`, hidden default visibility, and thin `extern "C"`
   headers per [01_core_cmake_and_build_hygiene.md](01_core_cmake_and_build_hygiene.md).
3. Run an independent read-only Pass 2 audit and verify green `ASan`/`UBSan`/`TSan`
   lanes before publishing.
