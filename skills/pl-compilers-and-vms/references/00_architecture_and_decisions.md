# 00. Compiler, Compute Graph & VM Architecture Intake

## Contents

- [1. Hard Intake Gate](#1-hard-intake-gate)
- [2. Socratic Intake Questions](#2-socratic-intake-questions)
- [3. Trade-Off Matrix](#3-trade-off-matrix)
- [4. Anti-Patterns to Reject Explicitly in ADR](#4-anti-patterns-to-reject-explicitly-in-adr)

## 1. Hard Intake Gate

- Do **not** scaffold IR nodes, rewrite rules, VM dispatch loops, or async
  state-machine lowerings until Questions 1--6 are answered and the 1-page ADR
  (`assets/adr-template.md`) is explicitly approved.
- Flag unbounded e-graph saturation, unsafe fast-math rewrites, and missing IR
  verification between passes before writing code.

## 2. Socratic Intake Questions

1. **Execution Target & Latency Budget**: Do you need a portable **bytecode
   interpreter** (fast startup, simple debuggability), a **template/SSA JIT**,
   or **AOT lowering** to native/WebAssembly/GPU kernels?
2. **IR Hierarchy & Dialects**: What distinct IR tiers prevent premature
   coupling (`AST -> High-level typed IR / compute graph -> Low-level VM
   bytecode or MLIR dialect`), and where does the **IR verifier** run?
3. **Optimization Engine (Fixed Passes vs. E-Graphs / Aegraphs)**: Are fixed
   peephole/CSE/fusion passes sufficient, or do phase-ordering problems justify
   bounded **e-graph equality saturation** or Cranelift-style **acyclic
   e-graphs (`aegraphs`)**?
4. **Numeric & Semantic Preservation**: Which rewrites must preserve IEEE-754
   rounding, `NaN` payloads, `-0.0`, or signed overflow traps (blocking unsafe
   algebraic fast-math rewrites by default)?
5. **VM Architecture (Stack vs. Register)**: Does simplicity and compact
   bytecode favor a **stack VM**, or do fewer dispatches and tighter inner loops
   favor a **register VM**? What is the exact **gas/step/depth limit** against
   hostile inputs?
6. **Resumable State Machines (Async/Generators)**: Will suspend/resume frames
   be stackless compiler-lowered state machines (explicit cancel/drop semantics)
   or runtime-managed fibers/coroutines?

## 3. Trade-Off Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **Stack Bytecode VM** | Embedded DSLs, compact bytecode, fast startup, simple emitter | Extreme compute-bound loops needing minimal dispatch | Higher instruction count per op | Lowest engineering complexity |
| **Register Bytecode VM** | Hot inner loops where dispatch overhead dominates | Tiny one-off rule evaluators | More complex register allocator & wider opcodes | Fewer dispatches, better locality |
| **AOT / Cranelift-Style SSA** | High steady-state throughput & predictable native perf | Environments banning executable code generation | Longer compile times & ABI complexity | Strongest runtime efficiency |
| **Bounded E-Graph (`egg`/`egglog`)** | Phase-ordering sensitive algebraic/graph optimizations | Unbounded rule sets without node/time limits | Exponential e-node blowup | Discovers optimal equivalent forms |
| **Acyclic E-Graph (`aegraph`)** | Fast single-pass compiler optimizations (Cranelift model) | Problems needing cyclic equivalence reasoning | Less expressive than full saturation | Bounded compile-time predictability |
| **MLIR-Style Progressive Dialects** | Targeting heterogeneous backends (CPU, GPU, NPU, Wasm) | Single simple DSL with one target | Heavy upfront dialect boilerplate | Clean separation of concerns |
| **Stackless State Machine** | Predictable memory, zero-cost async/generators, AOT targets | Deep dynamic recursive suspend across opaque C frames | Complex borrow/lifetime lowering | Minimal RAM & clean cancellation |

## 4. Anti-Patterns to Reject Explicitly in ADR

- `[-]` Unbounded equality saturation with no `node_limit`, `iter_limit`, or
  `time_limit`.
- `[-]` Skipping IR verification between lowering and optimization passes.
- `[-]` Applying associative/reordering float rewrites without explicit
  fast-math opt-in.
- `[-]` Executing untrusted bytecode without explicit stack-depth, memory, and
  step/gas budgets.
- `[-]` Copying prose/code verbatim from copyrighted tutorials or
  non-permissive compiler sources.
