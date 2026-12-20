# Shared Fixed-Timestep Simulation & Asset Budgets

## Contents

- [1. Clamped Fixed-Timestep Accumulator](#1-clamped-fixed-timestep-accumulator)
- [2. Frame-Time & Asset Budgets](#2-frame-time--asset-budgets)
- [3. Bad-to-Good Hardening Diffs](#3-bad-to-good-hardening-diffs)

## 1. Clamped Fixed-Timestep Accumulator

A fixed-timestep accumulator decouples deterministic simulation updates from
display refresh rate (`60 Hz`, `120 Hz`, `144 Hz`):

```csharp
namespace Example.GameCore;

internal sealed class FixedTimestepClock(double fixedStepSeconds = 1.0 / 60.0, double maxFrameDeltaSeconds = 0.1)
{
    private double _accumulator;

    internal double InterpolationAlpha => Math.Clamp(_accumulator / fixedStepSeconds, 0.0, 1.0);

    internal int Advance(double rawFrameDeltaSeconds)
    {
        double clamped = Math.Clamp(rawFrameDeltaSeconds, 0.0, maxFrameDeltaSeconds);
        _accumulator += clamped;

        int steps = 0;
        while (_accumulator >= fixedStepSeconds)
        {
            _accumulator -= fixedStepSeconds;
            steps++;
        }

        return steps;
    }
}
```

Render interpolated transforms using `alpha = InterpolationAlpha` between
`previousState` and `currentState` to eliminate visual micro-stutter.

## 2. Frame-Time & Asset Budgets

| Target | Frame Budget | Guideline Targets |
| --- | --- | --- |
| `60 FPS` desktop | `16.6 ms` | `< 2 ms` GC/alloc (target `0 B` steady state), texture atlases |
| `60 FPS` mobile | `16.6 ms` | `< 100` draw calls, compressed GPU textures (ASTC/ETC2) |
| `120 FPS` display | `8.3 ms` | Strict fixed-step physics + interpolated rendering |

## 3. Bad-to-Good Hardening Diffs

```diff
- // [-] Unclamped variable physics step & per-frame GetComponent allocation
- void Update()
- {
-     var rb = GetComponent<Rigidbody>();
-     rb.MovePosition(rb.position + dir * speed * Time.deltaTime);
- }
+ // [+] Cached in Awake(), deterministic physics in FixedUpdate()
+ void Awake() => _rb = GetComponent<Rigidbody>();
+ void FixedUpdate() => _rb.MovePosition(_rb.position + _dir * (speed * Time.fixedDeltaTime));
```

```diff
- // [-] Per-frame LINQ allocation inside hot update loop
- var active = _entities.Where(e => e.IsActive).ToList();
+ // [+] Zero-allocation indexed loop over contiguous struct array
+ for (int i = 0; i < _count; i++)
+ {
+     if (_entities[i].IsActive) StepEntity(ref _entities[i], dt);
+ }
```
