# Examples

Minimal clean-room skeletons showing lock-free real-time DSP primitives across
C++17/20 and Rust. These files are focused reference sketches rather than
buildable VST3/CLAP/LV2 plugin projects.

| Folder | Pairs with reference |
| --- | --- |
| `cpp_rt_dsp/` | `references/01_filters_and_nonlinearities.md` and `references/03_simd_denormals_and_fixed_point.md` |
| `rust_rt_dsp/` | `references/01_filters_and_nonlinearities.md`, `references/03_simd_denormals_and_fixed_point.md`, and `references/04_plugin_frameworks_eurorack_and_dsls.md` |

Verify zero allocation, zero locking, and RAII denormal protection before
integrating these patterns into a host audio callback.
