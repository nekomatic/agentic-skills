#include "loop_owner.h"

#include <stdio.h>
#include <stdlib.h>
#include <uv.h>

struct example_loop_owner {
    uv_loop_t loop;
    uv_async_t* async_handle;
    uv_mutex_t queue_mutex;
    uint64_t* queue_ring;
    size_t capacity;
    size_t head;
    size_t count;
    int closing;
    example_work_cb on_work;
    void* user_ctx;
};

static void log_uv_err(const char* op, int rc) {
    if (rc < 0) {
        fprintf(stderr, "%s failed: %s (%s)\n",
                op, uv_err_name(rc), uv_strerror(rc));
    }
}

/* Free handle memory strictly inside close_cb on a later loop tick. */
static void on_async_closed(uv_handle_t* handle) {
    free(handle);
}

static void on_async_wake(uv_async_t* handle) {
    example_loop_owner_t* owner = (example_loop_owner_t*)handle->data;
    if (owner == NULL) {
        return;
    }

    /* Drain the synchronized queue until empty because uv_async_send coalesces. */
    for (;;) {
        uint64_t job_id = 0;
        int has_item = 0;

        uv_mutex_lock(&owner->queue_mutex);
        if (owner->count > 0) {
            job_id = owner->queue_ring[owner->head];
            owner->head = (owner->head + 1u) % owner->capacity;
            owner->count -= 1u;
            has_item = 1;
        }
        uv_mutex_unlock(&owner->queue_mutex);

        if (!has_item) {
            break;
        }
        if (owner->on_work != NULL) {
            owner->on_work(job_id, owner->user_ctx);
        }
    }
}

int example_loop_owner_create(
    example_loop_owner_t** out_owner,
    size_t queue_capacity,
    example_work_cb on_work,
    void* user_ctx) {
    if (out_owner == NULL || queue_capacity == 0u) {
        return UV_EINVAL;
    }

    example_loop_owner_t* owner = (example_loop_owner_t*)calloc(1u, sizeof(*owner));
    if (owner == NULL) {
        return UV_ENOMEM;
    }

    owner->queue_ring = (uint64_t*)calloc(queue_capacity, sizeof(*owner->queue_ring));
    if (owner->queue_ring == NULL) {
        free(owner);
        return UV_ENOMEM;
    }

    owner->async_handle = (uv_async_t*)calloc(1u, sizeof(*owner->async_handle));
    if (owner->async_handle == NULL) {
        free(owner->queue_ring);
        free(owner);
        return UV_ENOMEM;
    }

    owner->capacity = queue_capacity;
    owner->on_work = on_work;
    owner->user_ctx = user_ctx;

    int rc = uv_loop_init(&owner->loop);
    if (rc < 0) {
        log_uv_err("uv_loop_init", rc);
        free(owner->async_handle);
        free(owner->queue_ring);
        free(owner);
        return rc;
    }

    rc = uv_mutex_init(&owner->queue_mutex);
    if (rc < 0) {
        log_uv_err("uv_mutex_init", rc);
        (void)uv_loop_close(&owner->loop);
        free(owner->async_handle);
        free(owner->queue_ring);
        free(owner);
        return rc;
    }

    owner->async_handle->data = owner;
    rc = uv_async_init(&owner->loop, owner->async_handle, on_async_wake);
    if (rc < 0) {
        log_uv_err("uv_async_init", rc);
        uv_mutex_destroy(&owner->queue_mutex);
        (void)uv_loop_close(&owner->loop);
        free(owner->async_handle);
        free(owner->queue_ring);
        free(owner);
        return rc;
    }

    *out_owner = owner;
    return 0;
}

int example_loop_owner_post(example_loop_owner_t* owner, uint64_t job_id) {
    if (owner == NULL) {
        return UV_EINVAL;
    }

    int rc = 0;
    uv_mutex_lock(&owner->queue_mutex);
    if (owner->closing) {
        rc = UV_ECANCELED;
    } else if (owner->count >= owner->capacity) {
        rc = UV_ENOBUFS;
    } else {
        const size_t tail = (owner->head + owner->count) % owner->capacity;
        owner->queue_ring[tail] = job_id;
        owner->count += 1u;
    }
    uv_mutex_unlock(&owner->queue_mutex);

    if (rc < 0) {
        return rc;
    }

    rc = uv_async_send(owner->async_handle);
    if (rc < 0) {
        log_uv_err("uv_async_send", rc);
    }
    return rc;
}

void example_loop_owner_request_close(example_loop_owner_t* owner) {
    if (owner == NULL || owner->async_handle == NULL) {
        return;
    }

    uv_mutex_lock(&owner->queue_mutex);
    owner->closing = 1;
    uv_mutex_unlock(&owner->queue_mutex);

    uv_handle_t* handle = (uv_handle_t*)owner->async_handle;
    if (!uv_is_closing(handle)) {
        /* Two-phase close: handle memory is released in on_async_closed. */
        owner->async_handle = NULL;
        uv_close(handle, on_async_closed);
    }
}

int example_loop_owner_run(example_loop_owner_t* owner) {
    if (owner == NULL) {
        return UV_EINVAL;
    }
    const int rc = uv_run(&owner->loop, UV_RUN_DEFAULT);
    if (rc < 0) {
        log_uv_err("uv_run", rc);
    }
    return rc;
}

void example_loop_owner_destroy(example_loop_owner_t* owner) {
    if (owner == NULL) {
        return;
    }
    const int close_rc = uv_loop_close(&owner->loop);
    if (close_rc < 0) {
        log_uv_err("uv_loop_close", close_rc);
    }
    uv_mutex_destroy(&owner->queue_mutex);
    free(owner->queue_ring);
    free(owner);
}
