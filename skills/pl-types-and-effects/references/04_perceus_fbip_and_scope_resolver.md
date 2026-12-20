# 04. Perceus RC, `fip`/`fbip` Contracts & Static Scope Resolution

## Contents

- [1. Static Scope-Resolution Pass](#1-static-scope-resolution-pass)
- [2. Perceus Precise Reference Counting](#2-perceus-precise-reference-counting)
- [3. `fip` & `fbip` Reuse Contracts](#3-fip--fbip-reuse-contracts)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. Static Scope-Resolution Pass

Run a dedicated lexical binding pass **between parsing and type checking or
bytecode emission**:

1. **Declare then define** every local binding in its lexical scope.
2. Record exact `(scope_depth, slot_index)` coordinates for O(1) variable
   lookup and deterministic closure capture.
3. Reject illegal programs statically:
   - Reading a local variable inside its own initializer.
   - Duplicate local declarations in the same block scope.
   - Top-level `return`, or `return` with a value inside a constructor.
   - `this`/`self` outside a method body.
   - Cyclic class/interface inheritance.

## 2. Perceus Precise Reference Counting

Perceus inserts precise `dup` and `drop` operations at last-use sites:

- Separate **borrowed** vs. **owned** parameters so read-only traversals skip
  reference-count traffic on borrows.
- Emit constructor **reuse tokens** when dropping a destructed cell; if its
  reference count equals `1` at runtime, repurpose the memory in place instead
  of freeing and re-allocating.

## 3. `fip` & `fbip` Reuse Contracts

Annotating critical transforms turns in-place execution into a compiler-checked
contract instead of relying on optimizer luck:

| Annotation | Guarantee | Typical Fit |
| --- | --- | --- |
| `fip` | Functional In-Place: zero heap allocation and zero net free | Tree rewrites, AST lowering, real-time paths |
| `fbip` | Functional But In-Place: no new heap growth beyond balanced free | Bounded buffers, incremental transforms |

Boundary conditions:

- Works best for **acyclic immutable** data structures and algebraic trees.
- General object graphs with **mutable cycles** require a cycle collector or a
  backup tracing GC.
- Allocating closures or unannotated allocating helpers inside a `fip` function
  must be rejected with actionable diagnostics.

## 4. Anti-Patterns & Checklist

- `[-]` Resolving variable shadowing dynamically by string hash lookup at
  runtime.
- `[-]` Claiming `fip`/`fbip` zero-allocation behavior without static reuse
  verification.
- `[-]` Applying pure RC without a cycle-collection strategy on mutable OO
  graphs.
- `[+]` Dedicated lexical resolver running once before checking/execution.
- `[+]` Explicit `Own` vs. `Borrow` calling conventions on hot paths.
- `[+]` Documented acyclicity invariant or backup cycle collector.
