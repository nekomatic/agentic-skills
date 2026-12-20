# Examples

Curated, original Rust (`1.80+`, edition `2021+`) source skeletons that show
how the invariants and patterns from `references/` wire together inside realistic
crates. Each folder is a minimal static reference crate containing a
`Cargo.toml` with tiered `[lints.clippy]` and a `src/lib.rs` implementation.
These files are intended for static reading and adaptation -- do not claim
compilation or runtime execution without building them in an external Rust
toolchain.

| Folder | Pairs with reference |
| --- | --- |
| `typestate_errors/` | `references/01_core_ownership_and_borrowing.md`, `references/02_types_typestate_and_errors.md`, `references/02_types_numerics_and_conversions.md`, and `references/05_safety_clippy_governance.md` |
| `tokio_joinset_cancel/` | `references/03_tokio_channels_joinset_and_blocking.md`, `references/03_tokio_select_and_cancellation.md`, and `references/03_tokio_async_locks.md` |
| `axum_router_state/` | `references/04_ecosystem_axum_and_tower.md` and `references/02_types_typestate_and_errors.md` |

Read each example alongside its paired reference: the reference explains
*why*; the example shows *how the types, lints, and runtime boundaries line up*.
Every example uses `pub(crate)` defaults where internal, zero bare `.unwrap()`
or `.expect()` in production code, zero lossy `as` casts, and clean static gate
compliance.
