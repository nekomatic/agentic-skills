# Unity Lifecycle, Pooling, `Addressables` & Burst (.NET / C#)

## Contents

- [1. `MonoBehaviour` Lifecycle & Caching](#1-monobehaviour-lifecycle--caching)
- [2. `ScriptableObject` Data & `ObjectPool<T>`](#2-scriptableobject-data--objectpoolt)
- [3. `Addressables` & Cancellation-Safe Async](#3-addressables--cancellation-safe-async)
- [4. GC-Free Loops, `Span<T>` & Burst Guidelines](#4-gc-free-loops-spant--burst-guidelines)

## 1. `MonoBehaviour` Lifecycle & Caching

- Use `[SerializeField] private` fields instead of `public` fields to preserve
  encapsulation while exposing Inspector configuration.
- Cache `GetComponent<T>()` references in `Awake()` (pair with
  `[RequireComponent(typeof(T))]` when mandatory).
- Put physics queries, forces, and velocity writes inside `FixedUpdate()`,
  never `Update()`.
- Ban `GameObject.Find(...)` and `SendMessage(...)` from runtime paths.

## 2. `ScriptableObject` Data & `ObjectPool<T>`

- Move shared immutable balancing stats (weapon damage, cooldowns, spawn
  curves) into `ScriptableObject` assets rather than duplicating values across
  prefabs or mutable statics.
- Replace runtime `Instantiate` / `Destroy` churn with
  `UnityEngine.Pool.ObjectPool<T>` (or a fixed-capacity array pool) that
  toggles active state and resets components cleanly.

## 3. `Addressables` & Cancellation-Safe Async

- Track every `AsyncOperationHandle<T>` returned by
  `Addressables.LoadAssetAsync<T>` and release it explicitly via
  `Addressables.Release(handle)` in `OnDestroy()` / scene unload.
- Create a `CancellationTokenSource` in `OnEnable()`, pass its token to async
  loaders/awaits, and `Cancel()` + `Dispose()` it in `OnDisable()` to stop
  `MissingReferenceException` after scene unloads.

## 4. GC-Free Loops, `Span<T>` & Burst Guidelines

- Avoid LINQ, boxing, `foreach` on non-struct enumerators, and string
  concatenation inside `Update` / `FixedUpdate` / `LateUpdate`.
- Use `Physics.RaycastNonAlloc` / `OverlapSphereNonAlloc` with pre-allocated
  result buffers instead of allocating array overloads.
- For high-count simulation kernels, use **struct-only** unmanaged data layouts
  (`NativeArray<T>`) suitable for Unity Jobs + Burst compiler, and check
  `Span<T>` / `stackalloc` availability against your pinned Unity runtime.
- Profile with the Unity Profiler before optimizing hot loops.
