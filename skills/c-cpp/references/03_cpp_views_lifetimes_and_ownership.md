# Modern C++20/23: Zero-Copy Views, Lifetime Bounds & Ownership

Distilled from cross-source engineering best practices and official documentation.
Rule IDs reference `isocpp/CppCoreGuidelines` by ID only with zero verbatim copy.

## 1. Zero-Copy Views (`std::span`, `absl::Span`, `std::string_view`)

Pass non-owning contiguous sequences by view to avoid defensive copies while
keeping interfaces container-agnostic:

- **`std::span<const T>` / `absl::Span<const T>`**: contiguous element slices
  carrying `(pointer, length)` without owning heap storage.
- **`std::string_view`**: read-only character slice carrying `(pointer, length)`.
- **`absl::ClippedSubstr(view, pos, n)`**: clamps offsets and lengths safely to
  the view bounds without throwing `std::out_of_range`.

## 2. Lifetime-Bound Annotations & Dangling-View Traps

Non-owning views are safe only while their backing storage stays alive.

- Annotate view-returning member functions and helpers with
  **`ABSL_ATTRIBUTE_LIFETIME_BOUND`** and view types with
  **`ABSL_ATTRIBUTE_VIEW`** so Clang warns immediately when callers bind a view
  to a destroyed temporary.
- **Never** return a `std::string_view`, `std::span`, or `absl::Span` that
  references a local stack variable, `std::string` temporary, or container
  element that may reallocate or be destroyed when the function exits.
- Across async callbacks or worker-thread queues, copy into an owning
  `std::string` / `std::vector` (or share immutable `std::shared_ptr<const T>`)
  unless an explicit lifetime arena outlives every consumer.

## 3. Non-NUL-Terminated `std::string_view` Trap

`std::string_view::data()` is **not guaranteed to be NUL-terminated** (for
example, after calling `remove_suffix` or slicing a larger buffer).

- **Never** pass `sv.data()` to C APIs expecting a NUL-terminated string
  (`strcmp`, `fopen`, `stat`, `atoi`).
- Either convert to `std::string` before calling the C API, or call length-aware
  APIs (`memcmp`, `fwrite`, `absl::SimpleAtoi`).

## 4. Ownership & Composition Roots

Apply `CppCoreGuidelines` ownership rule IDs consistently:

- **`I.11` & `R.3`**: Raw pointers (`T*`) are strictly non-owning observers.
- **`R.1` & `R.11`**: Manage every resource with RAII; ban naked owning `new`
  and `delete` in application code (use `std::make_unique` / `std::make_shared`).
- **`R.20`**: Default to **`std::unique_ptr`** for exclusive heap ownership.
- **`R.21`**: Reserve **`std::shared_ptr`** for genuinely co-owned lifetimes;
  break cycles with `std::weak_ptr` (prefer immutable shared payloads).
- **`R.30`**: Accept smart pointers as function parameters only when the callee
  modifies ownership; otherwise accept `const T&`, `T&`, or non-owning `T*`.
- **`ES.47`**: Always use `nullptr`, never `0` or `NULL`.

### Composition Root & LIFO Destruction

- Construct and wire dependencies once at the composition root (`main` or module
  entrypoint). Never pass a DI container or injector down into domain services
  (service-locator anti-pattern).
- Destroy resources in reverse (LIFO) construction order: loops and worker
  threads must join and stop before the registries, pools, and mutexes they
  reference are destroyed.

## 5. Checklist

- [ ] Contiguous read-only parameters accept `std::span` / `absl::Span` / `std::string_view`.
- [ ] Clamped slicing (`absl::ClippedSubstr`) replaces unchecked substring offsets where inputs vary.
- [ ] View-returning accessors carry `ABSL_ATTRIBUTE_LIFETIME_BOUND` / `ABSL_ATTRIBUTE_VIEW`.
- [ ] Zero views returned from local stack storage or temporaries; zero `sv.data()` passed to NUL-terminated C APIs.
- [ ] Sole ownership uses `std::unique_ptr` (`R.20`) with zero naked `new`/`delete` (`R.11`) and LIFO teardown order.
