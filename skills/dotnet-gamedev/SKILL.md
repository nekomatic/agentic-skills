---
name: dotnet-gamedev
description: >-
  Architect and optimize .NET 8 to .NET 10 game loops, rendering, input handling,
  asset loading, and zero-allocation runtime systems in MonoGame and Unity. USE
  FOR: MonoGame Game lifecycle, ContentManager, SpriteBatch texture sorting,
  fixed-timestep accumulators, Unity MonoBehaviour lifecycles, ScriptableObject
  data assets, ObjectPool, Addressables patterns, GC-free Span loops, and Burst
  job guidelines. DO NOT USE FOR: ASP.NET Core web backends, document/image
  pipelines, native P/Invoke libraries, SaaS webhooks, or standalone read-only
  PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12/13/14) for MonoGame; Unity C# runtime patterns (check target Unity scripting baseline)."
metadata:
  style: tech
---

# .NET Game Development: MonoGame & Unity Runtime Patterns (.NET 8--10)

This thematic skill consolidates core game-loop architecture, rendering and
content pipelines, asset-budget management, and GC-free hot-path patterns for
**MonoGame** (`MIT`) and **Unity** (`C#` scripting).

## Version & Runtime Boundary

- **MonoGame**: Target `net8.0`, `net9.0`, or `net10.0` (where supported by
  your MonoGame package line); exclude post-`.NET 10` previews.
- **Unity**: Unity ships its own C# scripting runtime and BCL profile; verify
  whether modern APIs (`Span<T>`, `ObjectPool<T>`, `Burst`, `Addressables`) are
  available in the project's pinned Unity LTS version before adopting them.
- **License notice**: `MonoGame` is `MIT`. `Unity` is proprietary (check seat
  and revenue licensing terms separately).

## How to Use This Skill

1. Confirm the engine (`MonoGame` code-first framework vs `Unity` editor
   engine), target frame budget (e.g., `16.6 ms` at `60 FPS`), and target
   platforms (desktop, console, mobile).
2. Read the **Mental Model** invariants below before touching `Update`,
   `FixedUpdate`, or `Draw` loops.
3. Open only the single matching reference file from the **Capability Index**.
4. Inspect the matching skeleton under [examples/README.md](examples/README.md).
5. Walk the **Pre-Flight Checklist** before finishing any runtime or asset
   change.

## Mental Model -- Six Invariants

1. **Separate fixed simulation from variable rendering.** Drive physics and
   deterministic movement from a fixed timestep (`IsFixedTimeStep = true` or
   explicit accumulator in MonoGame; `FixedUpdate` in Unity). Keep `Draw`
   purely read-only over simulation state.
2. **Zero heap allocations on hot frames.** Pre-allocate entity buffers,
   scratch arrays, and projectile pools during load/warmup. Eliminate LINQ,
   boxing, string concatenation, and `new` calls inside `Update` /
   `FixedUpdate` / `Draw`.
3. **Cache lookups once at initialization.** Cache `GetComponent<T>()` in Unity
   `Awake()` and cache textures, fonts, `SpriteBatch`, and input states in
   MonoGame `LoadContent()` -- never resolve by string name per frame.
4. **Batch draw calls and manage asset memory explicitly.** Sort MonoGame
   `SpriteBatch` draws by texture within minimal `Begin`/`End` pairs. Release
   Unity `Addressables` handles and cancel async tokens in `OnDisable` /
   `OnDestroy`.
5. **Clamp frame delta times to prevent spirals of death.** Cap incoming frame
   elapsed time (e.g., `<= 0.1s`) before feeding a fixed-timestep accumulator
   so debugger pauses or OS stalls never trigger runaway physics catch-up ticks.
6. **Keep core simulation engine-agnostic.** Put state machines, scoring,
   pathfinding, and collision math inside plain C# types (`readonly record struct`
   / `internal sealed`) so they unit-test cleanly without launching an engine
   window or Play Mode.

## Capability Index

- [01_monogame_loop_content_and_spritebatch.md](references/01_monogame_loop_content_and_spritebatch.md):
  MonoGame `Game` lifecycle, fixed-timestep accumulator with delta clamp,
  `ContentManager` `.xnb` pipeline, `SpriteBatch` texture sorting, input edge
  detection, and AABB collision.
- [02_unity_lifecycle_pooling_and_addressables.md](references/02_unity_lifecycle_pooling_and_addressables.md):
  Unity `MonoBehaviour` lifecycle, `GetComponent` caching, `ScriptableObject`
  assets, `UnityEngine.Pool.ObjectPool<T>`, `Addressables` load/release pairs,
  `CancellationTokenSource` teardown, and Burst/GC-free guidelines.
- [03_shared_fixed_timestep_and_asset_budgets.md](references/03_shared_fixed_timestep_and_asset_budgets.md):
  Cross-engine fixed-timestep interpolation math, memory/draw-call frame
  budgets, zero-alloc `Span<T>` loops, and anti-pattern diffs.

## Common Task Playbooks

| Task | References to Open | Matching Example |
| --- | --- | --- |
| Build a fixed-timestep MonoGame loop & `SpriteBatch` | `01`, `03` | `examples/monogame_fixed_timestep/` |
| Pre-allocate pooled entities and avoid GC spikes | `02`, `03` | `examples/unity_zeroalloc_loop/` |
| Structure Unity `ScriptableObject` data & async loads | `02` | `examples/unity_zeroalloc_loop/` |
| Set frame/asset budgets across desktop & mobile | `03` | -- |

## Pre-Flight Checklist

- [ ] Fixed simulation runs in a clamped accumulator / `FixedUpdate`; `Draw` performs zero state mutation.
- [ ] Zero per-frame LINQ, closure allocations, string interpolation, or `GetComponent<T>()`/`GameObject.Find()` calls in `Update`/`FixedUpdate`/`Draw`.
- [ ] Short-lived entities (projectiles, particles, popups) use pre-warmed object pools instead of per-frame `new`/`Instantiate`/`Destroy`.
- [ ] MonoGame `SpriteBatch` batches draws with `SpriteSortMode.Texture` and minimal `Begin`/`End` blocks.
- [ ] Input edge detection compares previous and current frame snapshots.
- [ ] All Unity async operations bind to a `CancellationTokenSource` cancelled and disposed in `OnDisable`/`OnDestroy`.
- [ ] Every `Addressables.LoadAssetAsync` handle has a matching `Addressables.Release`.
- [ ] Assets stay within target platform texture memory and draw-call budgets.
- [ ] Core simulation types are plain C# (`internal sealed`, `readonly record struct`) with zero unflagged `null!`/`default!`/`!.`.
- [ ] Performance claims are backed by profiler captures (Unity Profiler / frame-time telemetry).

## Engine & Loop Comparison

| Aspect | MonoGame | Unity |
| --- | --- | --- |
| Workflow | Code-first framework (no editor) | Full visual editor + Inspector |
| Fixed simulation | `IsFixedTimeStep = true` / accumulator | `FixedUpdate()` |
| Asset pipeline | Content Pipeline (`MGCB` -> `.xnb`) | `Addressables` / AssetDatabase |
| Pooling | Pre-allocated struct arrays / `Queue` | `UnityEngine.Pool.ObjectPool` |
| License | `MIT` | Proprietary (check seat/revenue terms) |

## Target Frame Budgets

| Target | Frame Budget | Steady-State Allocation Goal |
| --- | --- | --- |
| `60 FPS` desktop | `16.6 ms` | `0 B` per frame on gameplay loop |
| `60 FPS` mobile | `16.6 ms` | `0 B` per frame; `< 100` draw calls |
| `120 FPS` display | `8.3 ms` | Strict fixed-step physics + interpolation |

## Symptom-to-Fix Diagnostics

| Symptom | Likely Root Cause | Remediation |
| --- | --- | --- |
| Periodic frame stutter | Per-frame `new`/LINQ/`Instantiate` GC spikes | Use struct pools, `ObjectPool`, and zero-alloc loops |
| Physics speeds up on 120Hz | Movement/forces inside `Update` | Move simulation to `FixedUpdate` / fixed accumulator |
| Physics freezes after breakpoint | Unclamped frame delta spiral of death | Clamp incoming `dt <= 0.1s` before accumulator loop |
| `MissingReferenceException` on unload | Async op finished after destroy | Cancel & dispose `CancellationTokenSource` in `OnDisable` |
| Growing RAM across scenes | Unreleased `Addressables` / `Content` | Release every handle; call `Content.Unload()` on transitions |

## Examples Index

See [examples/README.md](examples/README.md) for two standalone, original
MIT-licensed skeletons:

- `examples/monogame_fixed_timestep/` -- Clamped fixed-timestep accumulator,
  previous/current input snapshot diffing, and texture-sorted `SpriteBatch`
  rendering without `null!`.
- `examples/unity_zeroalloc_loop/` -- Engine-agnostic zero-alloc simulation
  step using `Span<T>`, fixed-size pool array, and cancellation-safe lifecycle
  wiring pattern.

## Conventions

- Use `[+]` for recommended patterns, `[ ]` for trade-offs, and `[-]` for
  anti-patterns.
- Keep simulation types engine-independent so core rules unit-test outside a
  GPU window or Play Mode runner.
- Examples are focused source subsets, not full buildable game projects.
