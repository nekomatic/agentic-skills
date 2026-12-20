# 03. `asyncio.TaskGroup`, Non-Blocking Guards & Free-Threading

## Contents

- [1. Structured Concurrency (`asyncio.TaskGroup`)](#1-structured-concurrency-asynciotaskgroup)
- [2. `RUF006` Dangling Tasks & Strong References](#2-ruf006-dangling-tasks--strong-references)
- [3. `ASYNC2xx` Non-Blocking Event-Loop Rules](#3-async2xx-non-blocking-event-loop-rules)
- [4. `PERF203` Loop `try`/`except` Hoisting Trade-Offs](#4-perf203-loop-tryexcept-hoisting-trade-offs)
- [5. GIL, `ProcessPoolExecutor` & PEP 703 Free-Threading](#5-gil-processpoolexecutor--pep-703-free-threading)
- [6. Checklist](#6-checklist)

## 1. Structured Concurrency (`asyncio.TaskGroup`)

Prefer **`async with asyncio.TaskGroup() as group:`** (available in Python
`3.11+` and baseline in `3.12+`) over detached `create_task` fan-out:

- Every spawned child task is guaranteed to finish or be cancelled before the
  `async with` block exits.
- If any child raises an exception, sibling tasks are cancelled cleanly and
  failures surface together inside an `ExceptionGroup`.
- Task lifetimes stay lexically scoped to the caller, eliminating orphan work
  after request timeouts or shutdown.

```python
import asyncio
from collections.abc import Awaitable, Callable


class BatchRunner[T]:
    async def fetch_all(
        self,
        items: list[str],
        handler: Callable[[str], Awaitable[T]],
    ) -> list[T]:
        async with asyncio.TaskGroup() as group:
            tasks = [group.create_task(handler(item)) for item in items]
        return [task.result() for task in tasks]
```

Handle `CancelledError` cleanly: never swallow cancellation inside generic
`except Exception:` clauses (on Python `3.12+`, `CancelledError` derives from
`BaseException`), and release resources inside `finally` or async context
managers.

## 2. `RUF006` Dangling Tasks & Strong References

The `asyncio` event loop retains only a **weak reference** to tasks created
with `asyncio.create_task(...)`. Fire-and-forget calls can be garbage-collected
mid-flight and silently vanish.

Enable Ruff **`RUF006`**. Whenever a detached background task genuinely
outlives a single `TaskGroup` scope, store its handle in a strong set and
discard it on completion:

```python
import asyncio
from typing import Any

_BACKGROUND_TASKS: set[asyncio.Task[Any]] = set()


def spawn_tracked(coro: Any) -> asyncio.Task[Any]:
    task = asyncio.create_task(coro)
    _BACKGROUND_TASKS.add(task)
    task.add_done_callback(_BACKGROUND_TASKS.discard)
    return task
```

## 3. `ASYNC2xx` Non-Blocking Event-Loop Rules

A single synchronous blocking call inside `async def` stalls every concurrent
request sharing that event-loop thread. Enable `ASYNC` rules at `ERROR`:

| Ruff Rule | Blocking Call in `async def` | Safe Async Replacement |
| --- | --- | --- |
| `ASYNC210` | Sync HTTP (`requests.*`, `urllib`) | `httpx.AsyncClient` or `aiohttp` |
| `ASYNC220`/`221`/`222` | `subprocess.run`, `os.wait` | `asyncio.create_subprocess_exec` |
| `ASYNC230` | Sync `open(...)` on large files | `asyncio.to_thread(...)` or async file I/O |
| `ASYNC251` | `time.sleep(...)` | `await asyncio.sleep(...)` |

Offload unavoidable synchronous libraries (CPU parsing, local disk reads,
legacy SDK calls) with `await asyncio.to_thread(fn, *args)`.

## 4. `PERF203` Loop `try`/`except` Hoisting Trade-Offs

Python `3.11+` introduced zero-cost `try` blocks when no exception is raised,
substantially lowering steady-state overhead. Only hoist `try`/`except` outside
a tight loop (`PERF203`) when:

- The batch should abort on the first failure, **or**
- Profiling proves exception frame setup dominates hot-loop CPU.

Keep `try`/`except` inside the loop whenever per-item error isolation is
required (such as dead-letter queuing or partial batch reporting).

## 5. GIL, `ProcessPoolExecutor` & PEP 703 Free-Threading

- **Default GIL CPython (`3.12+`)**: Use `asyncio` for I/O-bound fan-out and
  `ProcessPoolExecutor` or GIL-releasing native extensions (`numpy`,
  `pydantic-core`, Rust/C kernels) for CPU-bound work. Remember IPC pickling
  overhead dominates for tiny tasks.
- **PEP 703 free-threaded CPython (`3.13t+`)**: Removes the GIL, exposing true
  data races on shared mutable dicts, lists, counters, and global caches. Adopt
  `3.13t+` **only** after verifying every third-party C extension is explicitly
  thread-safe and protecting shared mutable state with immutable snapshots or
  `threading.Lock`.

## 6. Checklist

- `[+]` `asyncio.TaskGroup` used for structured fan-out/fan-in.
- `[+]` `RUF006` enabled; zero bare fire-and-forget `asyncio.create_task` calls.
- `[+]` `ASYNC210`/`220`/`221`/`222`/`230`/`251` clean inside `async def`.
- `[+]` `PERF203` applied selectively without sacrificing per-item error isolation.
- `[+]` CPU-bound work offloaded to native code / `ProcessPoolExecutor` (or audited `3.13t+`).
