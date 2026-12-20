# C `libuv`: Caller-Owned `uv_alloc_cb` Arenas & `UV_ERRNO_MAP`

Distilled from cross-source engineering best practices and official documentation.
Zero verbatim copy from `CC-BY-4.0` `libuv` documentation.

## 1. Caller-Owned `uv_alloc_cb` Buffer Strategy

Before reading bytes from a stream or UDP socket, `libuv` invokes your
`uv_alloc_cb(uv_handle_t* handle, size_t suggested_size, uv_buf_t* buf)`. You
own buffer allocation, sizing, lifetime, and recycling.

- **Preferred**: supply buffers from a caller-owned **slab pool, ring buffer, or
  fixed per-connection arena** to avoid per-packet `malloc`/`free` churn and
  heap fragmentation under load.
- Always cap allocated capacity to a bounded maximum rather than blindly
  trusting huge `suggested_size` values.
- If allocation fails (or the pool is exhausted), return `buf->base = NULL;
  buf->len = 0;` so `libuv` surfaces `UV_ENOBUFS` cleanly instead of writing
  through a null pointer.

## 2. Recycling Rules in `uv_read_cb`

`uv_read_cb(uv_stream_t* stream, ssize_t nread, const uv_buf_t* buf)` is
responsible for releasing or returning `buf->base` on **every path**:

- **`nread > 0`**: Process `[buf->base, buf->base + (size_t)nread)`, then
  release/recycle `buf->base`.
- **`nread == 0`**: Equivalent to `EAGAIN`/`EWOULDBLOCK` (no data ready). Still
  recycle `buf->base` if `buf->base != NULL`!
- **`nread < 0`** (including `UV_EOF` and transport errors): Still recycle
  `buf->base` if `buf->base != NULL`, handle `UV_EOF` distinctly from fatal I/O
  errors, and initiate safe two-phase close via `uv_close`.

Skipping recycle on `nread == 0` or `nread == UV_EOF` is one of the most common
slow memory leaks in `libuv` servers.

## 3. Uniform Error Decoding (`UV_ERRNO_MAP`)

`libuv` normalizes POSIX and Windows error codes into negative `UV_ERRNO_MAP`
constants (`rc < 0`).

- Check the return code of **every** `uv_*` initialization, start, write, bind,
  listen, send, and close call.
- Decode failures uniformly with `uv_err_name(rc)` (stable symbolic name such as
  `"UV_EADDRINUSE"`) and `uv_strerror(rc)` (human-readable message).
- Never compare raw OS `errno` or `GetLastError()` directly against `libuv`
  return values.

```c
static void log_uv_error(const char* op, int rc) {
    if (rc < 0) {
        fprintf(stderr, "%s failed: %s (%s)\n",
                op, uv_err_name(rc), uv_strerror(rc));
    }
}
```

## 4. `uv_write` Request Lifetime

- `uv_write_t` requests and their backing `uv_buf_t` payload buffers must remain
  alive until `uv_write_cb(uv_write_t* req, int status)` runs.
- Do not allocate `uv_write_t` or its payload buffer on a function's stack frame
  if the function returns before the write callback executes.
- Check `status < 0` inside `uv_write_cb` and log or propagate via
  `uv_err_name(status)` before freeing the request and buffer.

## 5. Checklist

- [ ] `uv_alloc_cb` draws from a bounded caller-owned slab/ring/arena pool.
- [ ] Pool exhaustion returns `base = NULL, len = 0` cleanly.
- [ ] `uv_read_cb` recycles `buf->base` on `nread > 0`, `nread == 0`, `UV_EOF`, and errors.
- [ ] Every `uv_*` return code `< 0` is checked and decoded via `uv_err_name` / `uv_strerror`.
- [ ] `uv_write_t` and payload buffers stay valid until `uv_write_cb` completes.
