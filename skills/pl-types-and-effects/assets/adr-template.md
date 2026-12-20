# ADR-NNN: Type System, Inference & Effect Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Scope**: Type Inference | Nominal vs. Structural | Effects | Polymorphism

## Context & Decision Drivers

- Target language / DSL role (embedded DSL, compiler, IR): `<fill>`
- Annotation budget (minimal vs. explicit signatures): `<fill>`
- Subtyping / higher-rank / effect-tracking needs: `<fill>`
- External untyped / FFI interop boundaries: `<fill>`

## Considered Options

1. `<Inference: Bidirectional vs. Hindley-Milner>`
2. `<Data Identity: Nominal ADTs + Protocols vs. Pure Structural>`
3. `<Effects: Algebraic Effect Rows vs. Typed Result/Error vs. Capabilities>`

## Decision & Trade-Offs

- **Chosen Design**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: The type checker MUST preserve soundness and terminate deterministically (explicit occurs check or iso-recursive type rule).
- **REQ-02 (Ubiquitous)**: All type diagnostics MUST include source span, expected type, and inferred type rather than raw solver variable IDs.
- **REQ-03 (Where)**: WHERE external untyped or FFI data enters the program, the boundary MUST validate and narrow values into nominal domain types before core evaluation.
- **REQ-04 (Ubiquitous)**: Side effects (`IO`, `Error`, `State`, `Async`) MUST follow one declared contract across the core language/IR.

## Sign-Off Gate

- [ ] User confirmed inference algorithm (`HM` vs. bidirectional) and annotation rules.
- [ ] User confirmed nominal-vs-structural boundary and effect representation.
- [ ] Ready to hand off to implementation.
