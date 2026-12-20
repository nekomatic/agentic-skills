# C `libuv`: Event Loops, Two-Phase Teardown & Wake Coalescing

Distilled from cross-source engineering best practices and official documentation.
Zero verbatim copy from `CC-BY-4.0` `libuv` documentation; minimal original
examples only.

## 1. Two-Phase `uv_close` to `close_cb` Teardown

Calling `uv_close((uv_handle_t*)handle, on_close)` **does NOT immediately stop
pending kernel operations or finish teardown**. It only marks the handle
`UV_HANDLE_CLOSING` and schedules completion on a subsequent event-loop tick.

- Keep both the `uv_handle_t` storage and anything referenced by `handle->data`
  valid and untouched until `on_close(uv_handle_t* h)` executes on the
  event-loop thread.
- Check `uv_is_closing((const uv_handle_t*)handle)` before calling `uv_close`
  to prevent double-close assertions or undefined state transitions.
- Free payload memory and the handle struct **exclusively inside `on_close`**.
- **Fatal defect (`[-]`)**: calling `free(handle)` right after `uv_close`
  causes deterministic use-after-free when the loop finishes closing the handle.

```c
static void on_handle_closed(uv_handle_t* handle) {
    free(handle->data);
    free(handle);
}

static void close_handle_safely(uv_handle_t* handle) {
    if (handle != NULL && !uv_is_closing(handle)) {
        uv_close(handle, on_handle_closed);
    }
}
```

## 2. Clean Loop Shutdown Sequence

1. Stop accepting new work (close listeners, cancel timers, signal workers to exit).
2. Walk remaining active handles with `uv_walk(loop, close_walk_cb, NULL)` and
   call `close_handle_safely` on each open handle.
3. Run `uv_run(loop, UV_RUN_DEFAULT)` (or drain pending ticks) until every
   `close_cb` has fired.
4. Only after `uv_loop_close(loop)` returns `0` (not `UV_EBUSY`) may you free
   loop-owned memory or destroy loop-scoped mutexes.

## 3. Coalescing `uv_async_send` Cross-Thread Wakeups

`uv_async_send` is the thread-safe signal for waking a `libuv` event loop from
another thread, **but multiple calls before the loop polls coalesce into a
single callback** via an atomic pending flag.

- Never assume a 1:1 count between `uv_async_send` calls and async callbacks.
- Push work payloads into a separate **bounded mutex-guarded or lock-free queue**.
- Call `uv_async_send(&owner->async)` **after** releasing the queue lock (or
  after publishing the item atomically).
- Inside the `uv_async_cb` callback on the loop thread, **drain the queue in a
  loop until empty** (or swap out the whole batch under the mutex and process
  outside the lock to minimize contention).

```c
/* Worker thread: enqueue first, then wake loop. */
static int enqueue_work(loop_owner_t* owner, void* item) {
    uv_mutex_lock(&owner->queue_mutex);
    int pushed = queue_push(&owner->queue, item);
    uv_mutex_unlock(&owner->queue_mutex);
    if (pushed != 0) {
        return UV_ENOBUFS;
    }
    return uv_async_send(&owner->async);
}
```

*Note*: Keep the callback lock-free with respect to user processing by swapping
head/tail or moving items into a local batch before invoking handlers.

## 4. Thread-Affinity Rules

- Only `uv_async_send` (plus explicit mutex/semaphore primitives) is safe to
  call from non-loop threads.
- All other `uv_*` handle operations (`uv_close`, `uv_write`, `uv_timer_start`,
  `uv_read_start`) **MUST** execute strictly on the event-loop thread.
- Protect shared shutdown flags so worker threads cannot call `uv_async_send`
  on an async handle after `uv_close` has started.

## 5. Checklist

- [ ] `uv_is_closing` checked before every `uv_close`.
- [ ] `handle->data` and handle struct freed exclusively inside `close_cb`.
- [ ] `uv_loop_close` return value checked for `UV_EBUSY`.
- [ ] `uv_async_send` paired with a bounded synchronized queue drained until empty.
- [ ] Non-loop threads never touch handles directly other than `uv_async_send`.
