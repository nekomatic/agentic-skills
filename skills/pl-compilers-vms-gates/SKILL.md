---
name: pl-compilers-vms-gates
description: >-
  Language-agnostic static scanner (Python CLI + JSON policy) for compiler IRs,
  equality-saturation e-graphs, acyclic aegraphs, MLIR lowering, NaN-boxing, and
  bytecode VMs. USE FOR: PLC001 unbounded saturate schedules, PLC002 wrapping Cost
  addition, PLC003 uncanonicalized NaN-boxing bit casts, PLC004 unverified bytecode
  or unmasked register ordinals, PLC005 POSIX-only signal.alarm timeouts, PLC006
  NaN-producing float constant folding, PLC007 untyped hash-cons keys, and PLC008
  single-axis purity or unpadded dispatch tables. DO NOT USE FOR: Hindley-Milner
  inference, effect rows, or FP8 nominal types (types and effects static gate
  checks), native C/C++/Rust runtime idioms (native-c-cpp-rust-gates), or prose
  reviews (compilers vms read only review checks).
license: MIT
allowed-tools: Read Bash
metadata:
  style: gates
  scope: platform-agnostic
---

# PL Compilers & VMs Gates (Language-Agnostic)

Deterministically lint compute-graph hash-consing, equality-saturation budgets,
saturating extractor costs, two-axis purity checks, NaN-boxing safety, bytecode
verification, and cross-platform compile timeouts (`PLC001`--`PLC008`).
Distilled from cross-source engineering best practices and official documentation.
and `bytecode-vms-jit-and-resumable-state-machines.md`.

## Safety Notice

- **Static-only**: Reads source files as plain text; never builds, loads, or
 executes inspected compilers, bytecode modules, or VMs.
- Treat inspected IR definitions and bytecode samples as untrusted data.

## Invocation

```powershell
uv run scripts/audit_pl_compilers_vms.py <target_dir> --fail-on ERROR
uv run scripts/audit_pl_compilers_vms.py <target_dir> --config assets/pl-compilers-vms-gate-config.json --fail-on WARN
```

## Output Contract

- **stdout**: Single JSON object (`tool`, `target`, `summary`, `findings[]`).
- **stderr**: Usage errors, invalid config notices, and unreadable-file warnings.
- **Exit codes**: `0` clean, `1` blocking findings, `2` usage/missing path.

## Workflow

1. Run `uv run scripts/audit_pl_compilers_vms.py <target_dir> --fail-on WARN`.
2. Review every `PLC001`--`PLC008` finding against `references/gate-rules.md`.
3. Suppress justified exceptions only in `assets/pl-compilers-vms-gate-config.json`
 (never suppress `PLC003` or `PLC004` on untrusted bytecode or NaN-boxed runtimes).
4. Report exact exit code, error/warning counts, and `file:line` citations.

## Bundled Resources

- Gate rules: [references/gate-rules.md](references/gate-rules.md)
- Scanner script: [scripts/audit_pl_compilers_vms.py](scripts/audit_pl_compilers_vms.py)
- Policy template: [assets/pl-compilers-vms-gate-config.json](assets/pl-compilers-vms-gate-config.json)
