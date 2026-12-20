# 02. Dirty-Room Process Orchestration & L1--L4 Loop

## Contents

- [1. Mission & Four Logical Storage Zones](#1-mission--four-logical-storage-zones)
- [2. L1--L4 Progressive Decomposition](#2-l1--l4-progressive-decomposition)
- [3. The 4-Stage Dirty-Room Execution Loop](#3-the-4-stage-dirty-room-execution-loop)
- [4. Post-Handoff Clarification Requests & Tracker](#4-post-handoff-clarification-requests--tracker)

## 1. Mission & Four Logical Storage Zones

Dirty-room orchestration starts at raw legacy artifacts and ends when the
sanitized specification passes the **Iron-Curtain Sanitization Gate**:

1. **Authorized Source Inputs (Read-Only)**: Legacy code, binaries, builds.
2. **Authorized Reference Inputs (Read-Only)**: Approved manuals/datasheets.
3. **Transient Scratch Workspace (R/W, internal only)**: Raw symbol maps, CFG
   traces, adversarial proof logs (`./.temp/`). Never leaves the Dirty Room.
4. **Target Specification Deliverable (Write)**: Sanitized, implementation-free
   behavioral specification.

Zero unauthorized discovery outside explicitly granted zones.

## 2. L1--L4 Progressive Decomposition

- **Level 1 (System Topology & Execution Model)**: Entry points, init
  sequences, main loops, ISRs, watchdogs, complete routine/data inventory.
- **Level 2 (External Interfaces & System Boundaries)**: Peripherals, MMIO,
  shared memory, serial/network buses, strappings -- bit width, offset,
  endianness, side effects, chronological ordering.
- **Level 3 (Domain Data Models & Shared State)**: Typed structs, enums,
  bitflags, queues, lookup tables, concurrency invariants.
- **Level 4 (Functional Subsystems & Algorithmic Units)**: One state machine or
  module at a time so zero edge cases or error recoveries are lost.

## 3. The 4-Stage Dirty-Room Execution Loop

1. **Behavioral Extraction (Scratchpad -> Draft Spec)**: Lift low-level control
   flow into state machines, sequence diagrams, decision tables, exact math
   formulas (signedness, width, wrap vs. saturation, rounding), and data
   contract tables.
2. **Adversarial Audit**: Interrogate completeness (unmapped routines),
   boundaries (off-by-one, signed/unsigned, truncation), concurrency/ordering
   (reordering/ISR preemption), and ambiguity (ban vague phrases like
   "validates input"). Log `[ERR]`, challenge tickets, and `[OMIT]`.
3. **Discrepancy Investigation & Errata Resolution**: Prove definitive answers
   in scratch storage, update the behavioral spec, and register confirmed dead
   code in an exclusions list.
4. **Iron-Curtain Sanitization Gate**: Verify zero source identifiers, zero
   CPU registers/flags/mnemonics/tool symbols, and 100% self-contained
   precision before marking **DONE**.

## 4. Post-Handoff Clarification Requests & Tracker

On `[CCR-xxx]`, run a targeted 1--3 investigation strictly inside scratch
storage and pass only the sanitized behavioral answer through the Iron Curtain.

| Subsystem / Unit | L1--L4 | Extracted | Audited (Open ERR / Challenges) | Resolved | Sanitization Gate |
| --- | --- | --- | --- | --- | --- |
| `<Unit Name>` | `<Complete/Pending>` | `<Status>` | `<Count / Count>` | `<Status>` | `<PASSED / FAILED>` |
