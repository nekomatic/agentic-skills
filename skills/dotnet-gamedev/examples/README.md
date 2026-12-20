# Examples

Original MIT-licensed game-loop and zero-allocation runtime skeletons for
MonoGame and Unity. These folders are focused source subsets (not buildable
solutions) and contain zero binaries or build outputs.

| Folder | Pairs With Reference | Key Patterns |
| --- | --- | --- |
| `monogame_fixed_timestep/` | `01`, `03` | Clamped fixed-timestep accumulator, input edge detection, texture-sorted `SpriteBatch`, zero `null!` |
| `unity_zeroalloc_loop/` | `02`, `03` | Engine-agnostic struct array pool, zero-allocation `Span<T>` update loop, fixed-step helper |

All examples use `internal sealed` defaults, zero `null!`/`default!`/`!.`
suppressions, and clean value-type layouts.
