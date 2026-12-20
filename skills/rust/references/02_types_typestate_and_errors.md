# 02. Typestate Modeling & Explicit Error Handling

## Contents

- [1. Typestate State Machines](#1-typestate-state-machines)
- [2. Exhaustive `enum` Modeling vs Flag Explosions](#2-exhaustive-enum-modeling-vs-flag-explosions)
- [3. `Result`, `Option`, `thiserror` & `anyhow`](#3-result-option-thiserror--anyhow)
- [4. Production Panic Hygiene](#4-production-panic-hygiene)
- [5. Anti-Patterns](#5-anti-patterns)
- [6. Checklist](#6-checklist)

## 1. Typestate State Machines

Encode protocol, builder, and resource lifecycles (such as
`Unverified` -> `Authenticated` -> `Closed`, or `Draft` -> `Validated` ->
`Committed`) as zero-sized marker types parameterized via `PhantomData<State>`.
Each transition consumes `self` by value and returns the next state type, so
calling an authenticated operation on an unverified handle fails at **compile
time** with zero runtime cost.

```rust
use core::marker::PhantomData;

pub struct Unverified;
pub struct Authenticated;

pub struct Session<State> {
    id: u64,
    _state: PhantomData<State>,
}

impl Session<Unverified> {
    pub(crate) fn new(id: u64) -> Self {
        Self { id, _state: PhantomData }
    }

    pub(crate) fn verify(self, token_ok: bool) -> Result<Session<Authenticated>, AuthError> {
        if token_ok {
            Ok(Session { id: self.id, _state: PhantomData })
        } else {
            Err(AuthError::InvalidToken)
        }
    }
}

impl Session<Authenticated> {
    pub(crate) fn session_id(&self) -> u64 {
        self.id
    }
}
```

Use **typestate** when transitions are known statically at compile time. Use an
**exhaustive `enum`** when state transitions are driven dynamically by runtime
wire messages, database rows, or user input.

## 2. Exhaustive `enum` Modeling vs Flag Explosions

Avoid independent boolean flags (`is_open`, `is_closed`, `is_failed`) that
allow contradictory combinations such as `is_open && is_closed`. Replace them
with a single `enum` carrying only the data valid in each state:

```rust
pub(crate) enum ConnectionState {
    Disconnected,
    Connecting { attempt: u32 },
    Active { session_id: u64 },
    Failed { code: u16 },
}
```

Avoid wildcard `_ =>` catch-all arms on internal enums so adding a new variant
forces the compiler to flag every affected `match` site.

## 3. `Result`, `Option`, `thiserror` & `anyhow`

- **Libraries & domain modules (`thiserror`)**: Define typed `#[derive(Debug,
  thiserror::Error)]` enums describing every caller-recoverable failure. Keep
  error variants specific enough to map cleanly to HTTP status codes, gRPC
  codes, or retry policies without string matching.
- **Application binaries & CLI roots (`anyhow`)**: Wrap domain errors with
  `.with_context(|| ...)` at process entry points and top-level handlers so
  operators receive actionable causal chains while internal layers stay typed.
- **Explicit conversions**: Implement `From<Inner>` or map with `.map_err(...)`
  so `?` reads linearly without swallowing context.
- **Missing values**: Use `Option<T>` for genuine absence and convert to typed
  errors via `.ok_or(DomainError::MissingField)` or `.ok_or_else(...)` at
  validation edges.

## 4. Production Panic Hygiene

- Zero bare `.unwrap()` in non-test production code. Enable
  `clippy::unwrap_used` and `clippy::expect_used` in `[lints.clippy]`.
- Reserve `panic!`/`unreachable!` strictly for proven internal invariants that
  cannot be violated by external input, configuration, network frames, or disk
  contents.
- Keep `#[cfg(test)]` unit tests returning `Result<(), Box<dyn Error>>` (or
  the domain error type) so even test helpers model clean propagation.

## 5. Anti-Patterns

- `[-]` Boolean state flags (`is_started`, `is_stopped`, `has_error`) allowing
  impossible runtime combinations.
- `[-]` Bare `.unwrap()` or `.expect()` on untrusted payloads, env vars, or I/O.
- `[-]` Returning opaque `Box<dyn Error>` or formatted `String` errors from
  reusable library crates where callers must branch on failure kind.
- `[-]` Catch-all `_ =>` arms on internal enums that silently drop new states.

## 6. Checklist

- `[+]` Static lifecycle invariants enforced via typestate marker types.
- `[+]` Dynamic runtime states modeled as exhaustive `enum`s with payload data.
- `[+]` Library/domain layers expose typed `thiserror` enums; app roots add
  context via `anyhow`.
- `[+]` Zero bare `.unwrap()` / `.expect()` on production fallible paths.
