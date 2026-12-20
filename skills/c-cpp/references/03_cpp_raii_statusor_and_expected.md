# Modern C++20/23: `absl::StatusOr`, `std::expected` & RAII Locks

Distilled from cross-source engineering best practices and official documentation.

## 1. Explicit Error Values (`absl::StatusOr` & `std::expected`)

Prefer explicit value-or-error return types over exceptions across ABI
boundaries, hot error paths, `-fno-exceptions` builds, or magic sentinel
integers (`-1`, `nullptr` with hidden `errno`).

- **`absl::StatusOr<T>`** (`abseil-cpp`, `Apache-2.0`): carries
  `ABSL_MUST_USE_RESULT` so callers cannot silently discard failures, and works
  cleanly under `-fno-exceptions`.
- **C++23 `std::expected<T, E>`**: standard-library alternative when Abseil is
  not a dependency; pair with `[[nodiscard]]`.
- **Hard invariant**: Always check `.ok()` (or `.has_value()`) before calling
  `.value()` or dereferencing (`*result`). Calling `.value()` on an error status
  aborts immediately under `-fno-exceptions` or throws `absl::BadStatusOrAccess`
  when exceptions are enabled.

```cpp
#include <string_view>

#include "absl/status/status.h"
#include "absl/status/statusor.h"
#include "absl/strings/numbers.h"

namespace {

absl::StatusOr<int> ParsePort(std::string_view text) {
    int port = 0;
    if (!absl::SimpleAtoi(text, &port) || port < 1 || port > 65535) {
        return absl::InvalidArgumentError("port must be in 1..65535");
    }
    return port;
}

absl::StatusOr<int> ResolvePortOrDefault(std::string_view text) {
    absl::StatusOr<int> parsed = ParsePort(text);
    if (!parsed.ok()) {
        return parsed.status();
    }
    return parsed.value();
}

}  // namespace
```

## 2. Error Propagation Across `extern "C"` Boundaries

Never let a C++ exception unwind across an `extern "C"` boundary (undefined
behavior). Map `absl::Status` / `std::expected` errors cleanly onto explicit C
status enum values or negative error codes, and write optional diagnostic text
into a caller-provided bounded buffer.

## 3. RAII Locking with `absl::Mutex` & `absl::Condition`

Pair `absl::Mutex` with scoped RAII guards so locks release deterministically
on every return path or exception:

- **`absl::MutexLock`**: exclusive write/general lock.
- **`absl::ReaderMutexLock`**: shared read-only lock when reads dominate.
- **`absl::WriterMutexLock`**: exclusive writer lock paired with reader locks.
- **`absl::Condition`**: pass an explicit predicate callback directly to
  `LockWhen` / `Await` instead of hand-writing `while (!ready) cv.wait(...)`
  boilerplate, preventing spurious-wakeup bugs.
- **No manual `.lock()` / `.unlock()`**: scoped guards prevent deadlock leaks
  across early returns.
- Annotate guarded member variables with `ABSL_GUARDED_BY(mu_)` so Clang
  thread-safety analysis (`-Wthread-safety`) flags unprotected accesses at
  compile time.

```cpp
class BoundedQueue {
 public:
    void Push(int item) {
        absl::MutexLock lock(&mu_);
        items_.push_back(item);
    }

    int PopBlocking() {
        auto not_empty = [this]() ABSL_EXCLUSIVE_LOCKS_REQUIRED(mu_) {
            return !items_.empty();
        };
        absl::MutexLock lock(&mu_, absl::Condition(&not_empty));
        const int value = items_.front();
        items_.erase(items_.begin());
        return value;
    }

 private:
    absl::Mutex mu_;
    std::vector<int> items_ ABSL_GUARDED_BY(mu_);
};
```

*(Production queues should prefer `std::deque` or a ring buffer over
`std::vector::erase(begin())` for O(1) pops.)*

## 4. Checklist

- [ ] Fallible APIs return `absl::StatusOr` (`ABSL_MUST_USE_RESULT`) or `std::expected` (`[[nodiscard]]`).
- [ ] Every `.value()` / dereference is immediately guarded by `.ok()` / `.has_value()`.
- [ ] Zero exceptions unwind past `extern "C"` boundaries.
- [ ] All mutex acquisitions use scoped RAII guards (`MutexLock` / `ReaderMutexLock` / `WriterMutexLock`).
- [ ] Wait loops use `absl::Condition` predicates and `ABSL_GUARDED_BY` annotations where available.
