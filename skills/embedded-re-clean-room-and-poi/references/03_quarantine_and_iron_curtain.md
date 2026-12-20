# 03. Information-Barrier Quarantine & Iron Curtain Filter

## Contents

- [1. Strict Filesystem Sandbox Rules](#1-strict-filesystem-sandbox-rules)
- [2. The Iron Curtain Filter (Banned Artifacts)](#2-the-iron-curtain-filter-banned-artifacts)
- [3. Three-Stage Extraction Workflow](#3-three-stage-extraction-workflow)

## 1. Strict Filesystem Sandbox Rules

- **Allowed Source / Reference Paths**: Strictly **read-only**. Never modify,
  annotate, or format them.
- **Transient Scratchpad (`./.temp/`)**: Store all Ghidra exports, call graphs,
  xrefs, scripts, and intermediate notes exclusively here.
- **Target Specification Path**: Write only sanitized, Clean-Room-safe text.
- **No unauthorized discovery**: Never scan, grep, or list outside the session
  allowlist.

## 2. The Iron Curtain Filter (Banned Artifacts)

Every Clean-Room specification **must contain zero** instances of:

- **CPU registers & flags**: `D0-D7`, `A0-A7`, `PC`, `SSP`, `USP`, `SR`, `CCR`,
  status flags (`C, Z, N, V, X`).
- **Assembly mnemonics & labels**: `MOVE`, `LEA`, `MOVEM`, `DBRA`, `BTST`,
  `TAS`, `JSR`, `TRAP`, `RTE`, source labels, `.ASM`/`.INC` filenames, line
  numbers, or Ghidra auto-symbols (`FUN_000104a0`, `DAT_00080012`, `LAB_*`).
- **Low-level idioms**: Shift-and-add tricks, jump-table pointer arithmetic
  (`ASL.W #2, Dn`), or bit-twiddling hacks. Express them as math formulas,
  `switch`/`match` decision tables, or state machines.

## 3. Three-Stage Extraction Workflow

1. **Symbol & Control-Flow Discovery (`./.temp/01_symbols_and_cfg.md`)**: Map
   exception vectors (`0x000000`--`0x0003FF`), entry points, ISRs, call trees,
   and `DAT_*` symbols to domain names inside `./.temp/`.
2. **State & Algorithm Lifting (`./.temp/02_lifted_logic.md`)**: Convert loops
   and flag polling into state machines, decision tables, typed structs/enums/
   ring buffers preserving exact integer width, signedness, and wrap/saturation.
3. **Clean Specification Synthesis (Target Spec Path)**: Combine lifted domain
   logic with HAL/IPC contracts and run a final regex check verifying zero
   register names, mnemonics, or `FUN_`/`DAT_` labels remain.
