#ifndef EXAMPLE_LOOP_OWNER_H
#define EXAMPLE_LOOP_OWNER_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef struct example_loop_owner example_loop_owner_t;
typedef void (*example_work_cb)(uint64_t job_id, void* user_ctx);

/* Creates a loop owner with a bounded synchronized work queue.
 * Returns 0 on success or a negative UV_ERRNO_MAP code on failure. */
int example_loop_owner_create(
    example_loop_owner_t** out_owner,
    size_t queue_capacity,
    example_work_cb on_work,
    void* user_ctx);

/* Thread-safe: enqueues a job ID and wakes the event loop.
 * Returns 0 on success, UV_ENOBUFS if full, or UV_ECANCELED if closing. */
int example_loop_owner_post(example_loop_owner_t* owner, uint64_t job_id);

/* Runs the event loop until shutdown finishes and all handles close. */
int example_loop_owner_run(example_loop_owner_t* owner);

/* Requests two-phase shutdown of the async handle from the loop thread. */
void example_loop_owner_request_close(example_loop_owner_t* owner);

/* Releases loop owner after example_loop_owner_run has returned. */
void example_loop_owner_destroy(example_loop_owner_t* owner);

#ifdef __cplusplus
}
#endif

#endif /* EXAMPLE_LOOP_OWNER_H */
