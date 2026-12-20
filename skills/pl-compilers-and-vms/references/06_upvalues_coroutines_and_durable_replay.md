# 06. Upvalues, Coroutines, Stress-GC & Durable Replay

## Contents

- [1. Open/Closed Upvalues & Relocation Safety](#1-openclosed-upvalues--relocation-safety)
- [2. Per-Fiber Frames, Eager Release & Stress-GC](#2-per-fiber-frames-eager-release--stress-gc)
- [3. Resumable Execution Selection Matrix](#3-resumable-execution-selection-matrix)
- [4. Durable Workflow Replay Determinism](#4-durable-workflow-replay-determinism)
- [5. Checklist](#5-checklist)

## 1. Open/Closed Upvalues & Relocation Safety

For closures capturing mutable stack locals:

- Keep uncaptured locals directly on the frame stack (zero heap cost).
- **Open state**: point directly at the live stack slot and keep open upvalues
  in a list sorted by stack-slot address so sibling closures share state.
- **Close on exit**: on scope pop or `RETURN`, copy `*location` into the heap
  `closed` field and redirect `location = &upvalue->closed`.
- **Moving-stack hazard**: never retain raw C pointers into fiber stacks that
  can grow or reallocate. Store relocation-safe `(frame_id, slot_index)`
  handles or rewrite every open upvalue pointer on stack move.

## 2. Per-Fiber Frames, Eager Release & Stress-GC

- Store VM `CallFrame { closure, ip, slots }` entries off the host C stack in
  per-fiber growable buffers (never a single process-global `FRAMES_MAX 64`
  array).
- Run a static scope-resolution pass before execution to compute O(1) lexical
  slots and catch self-init/shadowing errors early.
- **Eagerly release/zero ref-counted object registers before yields** so
  suspended tasks do not pin large heap buffers while idle.
- Maintain a CI `DEBUG_STRESS_GC` mode that forces GC on every allocation to
  turn missing-root bugs into deterministic CI failures.

## 3. Resumable Execution Selection Matrix

| Strategy | Footprint | Coloring | Multi-Shot | Crash-Proof | Best Fit |
| --- | --- | --- | --- | --- | --- |
| Stackless `async` state machine | Very small | Yes | No | No | High-QPS I/O services |
| Stackful fibers / green threads | Medium (KB--MB) | No | No | No | Deep stacks, controlled FFI |
| Delimited continuations / selective CPS | Medium | No | Yes | No | Search, DSL handlers, compilers |
| Event-sourced durable workflow | High (history I/O) | Partial | Replay | **Yes** | Multi-hour/month sagas |

Never switch fibers or capture continuations inside hard real-time audio
callbacks.

## 4. Durable Workflow Replay Determinism

Event-sourced orchestrators replay history across CPU models, SIMD widths, and
runtime upgrades. Isolate floating-point math, wall clocks, randomness, and I/O
inside recorded **Activities**. Evaluate replay branch conditions strictly with
bit-exact integers or fixed-point units (`long scoreMicros`) so FMA/SIMD/`x87`/
`libm` drift can never flip a replayed branch.

## 5. Checklist

- `[+]` Deduplicated open/closed upvalues; safe across moving fiber stacks.
- `[+]` Per-fiber growable frame stacks + eager ref release before yields.
- `[+]` `DEBUG_STRESS_GC` enabled in CI; zero float branches in durable replay.
