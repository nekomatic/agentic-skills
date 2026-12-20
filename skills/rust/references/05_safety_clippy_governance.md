# 05. Tiered Clippy Governance & `[lints.clippy]`

## Contents

- [1. Tiered Lint Policy](#1-tiered-lint-policy)
- [2. Recommended `Cargo.toml` Baseline](#2-recommended-cargotoml-baseline)
- [3. Why Global `clippy::restriction` Is Forbidden](#3-why-global-clippyrestriction-is-forbidden)
- [4. Scoped Suppressions (`#[expect]`)](#4-scoped-suppressions-expect)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Tiered Lint Policy

Configure Clippy in tiers so every warning carries real signal:

- **`clippy::correctness`** -> **`deny`**: catches outright bugs and invalid
  logic. Zero exemptions without explicit review.
- **`clippy::suspicious`**, **`style`**, **`complexity`**, **`perf`** ->
  **`warn`** (or `deny` in CI with `-- -D warnings`): prevents subtle defects
  and avoidable allocations.
- **`clippy::pedantic`** -> opt in incrementally per crate once baseline noise
  is cleared.
- **`clippy::nursery`** -> opt in selectively for lints that have proven
  stable in your codebase.
- **`clippy::restriction`** -> **cherry-pick individual lints only**:
  - `unwrap_used` = `deny` (or `warn` while migrating)
  - `expect_used` = `deny` (or `warn` while migrating)
  - `as_conversions` = `warn`
  - `cast_possible_truncation` = `warn`
  - `cast_sign_loss` = `warn`
  - `float_cmp` = `warn`
  - `mem_forget` = `deny`
  - `await_holding_lock` = `deny`
  - `await_holding_refcell_ref` = `deny`
  - `indexing_slicing` = `warn` (when handling untrusted indices)

## 2. Recommended `Cargo.toml` Baseline

```toml
[lints.clippy]
correctness = { level = "deny", priority = -1 }
suspicious = { level = "warn", priority = -1 }
perf = { level = "warn", priority = -1 }
style = { level = "warn", priority = -1 }
complexity = { level = "warn", priority = -1 }
await_holding_lock = "deny"
await_holding_refcell_ref = "deny"
unwrap_used = "deny"
expect_used = "deny"
mem_forget = "deny"
as_conversions = "warn"
cast_possible_truncation = "warn"
cast_sign_loss = "warn"
float_cmp = "warn"
```

Setting `priority = -1` on group levels ensures individual lint overrides
always take precedence over the group cleanly. In multi-crate workspaces,
define `[workspace.lints.clippy]` at the root and inherit with
`[lints]\nworkspace = true` inside each member crate.

## 3. Why Global `clippy::restriction` Is Forbidden

The `clippy::restriction` group is a catalog of optional, opinionated lints
that **intentionally contradict one another** (for example, lints enforcing
opposite styles for implicit vs explicit returns or exhaustive imports).
Enabling `#![deny(clippy::restriction)]` or `#![warn(clippy::restriction)]`
globally creates massive churn, trains teams to scatter blind `#[allow(...)]`
annotations, and buries genuine correctness defects.

## 4. Scoped Suppressions (`#[expect]`)

- On Rust `1.81+`, prefer **`#[expect(clippy::lint_name, reason = "...")]`**
  over `#[allow(...)]` so the compiler automatically flags stale suppressions
  once the underlying code is fixed.
- Attach suppressions to the narrowest possible expression or function, never
  at crate root (`#![allow(...)]`).
- Allow `unwrap_used`/`expect_used` only inside `#[cfg(test)]` modules if your
  test suite prefers panicking assertions (or return `Result` from tests too).

## 5. Anti-Patterns

- `[-]` `#![deny(clippy::restriction)]` or `#![warn(clippy::restriction)]` at
  crate root.
- `[-]` Missing `[lints.clippy]` (or `workspace = true`) in `Cargo.toml`.
- `[-]` Blanket `#![allow(clippy::all)]` or unreasoned `#[allow(...)]`.

## 6. Checklist

- `[+]` `[lints.clippy]` (or workspace lint inheritance) configured in
  `Cargo.toml`.
- `[+]` `clippy::correctness`, `await_holding_lock`, and
  `await_holding_refcell_ref` set to `deny`.
- `[+]` `clippy::restriction` lints cherry-picked individually (never globally).
- `[+]` Rare suppressions use narrow `#[expect(..., reason = "...")]`.
