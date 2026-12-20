# ADR-NNN: Compiler Pipeline, Compute Graph, VM & State-Machine Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Scope**: IR Hierarchy | Optimization Engine | VM / JIT / AOT | State Machines

## Context & Decision Drivers

- Primary execution target (interpreter / JIT / AOT / Wasm / GPU): `<fill>`
- Hostile or untrusted input exposure (step/gas/memory caps needed?): `<fill>`
- Numeric semantics requirement (strict IEEE-754 vs. opted-in fast-math): `<fill>`
- Phase-ordering complexity (fixed passes vs. e-graphs / aegraphs): `<fill>`

## Considered Options

1. `<Execution: Stack VM vs. Register VM vs. JIT/AOT>`
2. `<Optimization: Fixed Passes vs. Bounded E-Graph vs. Acyclic E-Graph>`
3. `<Async/Suspend: Stackless State Machine vs. Runtime Fibers>`

## Decision & Trade-Offs

- **Chosen Architecture**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Every optimization and lowering pass MUST pass an explicit IR verifier before emitting downstream IR or bytecode.
- **REQ-02 (Where)**: WHERE e-graph saturation or recursive lowering is used, the compiler MUST enforce explicit node, iteration, and wall-clock caps.
- **REQ-03 (Ubiquitous)**: Algebraic floating-point rewrites MUST preserve strict IEEE-754 semantics unless fast-math is explicitly opted in per scope.
- **REQ-04 (Event-Driven)**: WHEN executing untrusted bytecode, the VM MUST enforce hard instruction-step, stack-depth, and allocation limits.

## Sign-Off Gate

- [ ] User confirmed IR tiers, verifier points, and optimization engine.
- [ ] User confirmed VM model (`stack` vs. `register` vs. AOT) and safety budgets.
- [ ] Ready to hand off to implementation.
