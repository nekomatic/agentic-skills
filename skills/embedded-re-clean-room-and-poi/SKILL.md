---
name: embedded-re-clean-room-and-poi
description: >-
  Run strict clean-room/dirty-room firmware re-engineering pipelines,
  Iron-Curtain specification sanitization, and POI-guided dual-CPU emulator
  hypothesis investigations. USE FOR: 3-layer clean-room firmware architecture
  (HAL, IPC/ProtocolCodec, Domain State Machines), [CCR-xxx] gap escalation,
  dirty-room L1-L4 decomposition and 4-stage audit loop, Iron-Curtain
  register/mnemonic/Ghidra redaction, Loop 0-3 POI-guided emulator tracing,
  perspective-explicit SnapshotDiff observables, D-REACH/D-OBS/D-EMU/D-MAP/
  D-HYP/D-TOOL/D-IRR triage, and R-NO-SYNTHETIC-STATE zero-edit exit gates.
  DO NOT USE FOR: M68k disassembly/VASM/TMP68301 register specs, standalone
  devil's-advocate or errata reviews, or POI authoring lint gates.
license: MIT
compatibility: "Stack-agnostic clean-room/dirty-room methodology plus dual-CPU POI diagnostic workflow (C# xUnit/Shouldly, YAML ledgers)"
metadata:
  style: tech
  domain: embedded-re-clean-room-and-poi
---

# Clean-Room / Dirty-Room Quarantine & POI-Guided Investigation

This collective skill combines the **Dirty-Room -> Iron Curtain -> Clean-Room**
firmware specification pipeline with the **Loop 0--3 POI-Guided Dual-CPU
Investigation** consumer workflow. It keeps legal/architectural quarantine
airtight while driving authentic hardware-parity emulator verification.

## Isolation & Source-Truth Boundary

- **Clean Room NEVER touches legacy source.** Inside the Clean Room, read ONLY
  the sanitized Functional & HAL Specification. If any assembly code, CPU
  register name (`D0-D7`, `A0-A7`, `PC`, `SR`), mnemonic, or Ghidra symbol
  (`FUN_*`, `DAT_*`) appears in inputs, **halt immediately** and report a
  quarantine breach.
- **Dirty Room emits behavior only.** Lift raw binaries/Ghidra exports strictly
  inside `./.temp/` scratch storage, run adversarial verification, and pass
  every deliverable through the **Iron Curtain Sanitization Gate**.
- **POI Mandate (`R-FIRMWARE-IS-TRUTH`)**: POI investigations use
  `firmware-mod/` (`cpu-107-mod/`, `cpu-118-mod/`, Step 1 default build
  `100.000%` bit-exact at `0x7F19`/`0x4674`) as the primary anchor track.
  `firmware-clean/` is strictly read-only (0 POIs); `firmware-port/` is
  strictly read-only for agents.
- **No synthetic pokes (`R-NO-SYNTHETIC-STATE`)**: Never call `SetCpu107State`
  / `SetCpu118State` to fake flags, skip POST timers, or spoof DPRAM packets in
  any `CONFIRMED*` test.
- **UI Read-Only Contract**: Never modify `.xaml` or `.xaml.cs` views under
  `FlexicartEmu.V2.Debugger/`.

## How to Use This Skill

1. Confirm your active role: **Dirty-Room Orchestrator**, **Quarantine
   Extractor**, **Clean-Room Architect**, or **POI Investigator** (Modes A/B/C).
2. Read the **single matching** reference from the **Capability Index** below.
3. Instantiate investigation tracking files from the bundled templates under
   `assets/` (`charter.md`, `hypotheses.yaml`, `iteration-record.yaml`,
   `ledger.md`).
4. Inspect minimal Iron-Curtain and POI examples in
   [examples/README.md](examples/README.md).
5. Walk the **Pre-Flight Checklist** before handoff or ledger promotion.

## Mental Model (6 Invariants You Must Hold)

1. **Architectural firewall separates *what* from *how*.** Specs describe
   inputs, outputs, protocols, state machines, exact integer widths/rounding,
   and timing contracts with zero legacy identifiers, registers, or mnemonics.
2. **Never guess a missing spec detail.** Clean-Room architects emit formal
   `[CCR-xxx]` Clarification Requests back to the Dirty Room whenever an
   address, bitmask, or timeout is missing.
3. **One corrective action per Loop 2 iteration.** Never mix a POI edit
   (`D-OBS`), an emulator fix (`D-EMU`), a map fix (`D-MAP`), and a hypothesis
   rewrite (`D-HYP`) in the same iteration.
4. **Perspective prefixes are mandatory on shared memory.** Write
   `Cpu107Mem16(0x00B00412)` or `Cpu118Mem16(0x00D00412)`, never ambiguous
   `Mem16(0x00D00412)` (`0x00C0xxxx` and `0x00B0xxxx` map different chips on
   each CPU).
5. **Zero-edit confirmation closes a hypothesis (`R-ZERO-EDIT-EXIT`).** After
   any fix makes predictions pass, increment `k` and re-run identically with
   zero edits since `k-1`.
6. **Budget stalls trigger step-back.** After `3` consecutive iterations in
   the same divergence class, pause and re-derive from first principles; cap
   total iterations at `6` (`BLOCKED`).

## Capability Index

- [01_clean_room_architecture.md](references/01_clean_room_architecture.md):
  Clean-Room isolation mandate, 3-layer architecture (HAL, IPC/ProtocolCodec
  with stride/endianness adapter & barriers, Domain State Machines), spec
  traceability comments, host-runnable mocks, and `[CCR-xxx]` escalation.
- [02_dirty_room_orchestration.md](references/02_dirty_room_orchestration.md):
  4 logical quarantine zones, L1--L4 decomposition hierarchy, 4-stage loop
  (Extract -> Adversarial Audit -> Errata Resolution -> Iron-Curtain Gate),
  post-handoff CCR handling, and progress tracker table.
- [03_quarantine_and_iron_curtain.md](references/03_quarantine_and_iron_curtain.md):
  Filesystem sandbox rules, Ghidra artifact containment in `./.temp/`, Iron
  Curtain banned list (registers, flags, mnemonics, `FUN_`/`DAT_`, idioms),
  and 3-stage extraction workflow.
- [04_poi_nested_loop_and_modes.md](references/04_poi_nested_loop_and_modes.md):
  POI consumer Modes A/B/C, owned artifacts, Loop 0--3 pseudocode, divergence
  classes (`D-REACH`, `D-OBS`, `D-EMU`, `D-MOD`, `D-MAP`, `D-HYP`, `D-TOOL`,
  `D-IRR`), verdicts, budgets, and all `R-*` rules.
- [05_poi_hypothesis_formation.md](references/05_poi_hypothesis_formation.md):
  Loop 0 hypothesis sources, MQ-lite questions (Trigger/Inputs/Mutations/
  Reachability), perspective-explicit predictions, negative controls, queue
  validation checklist, and worked dual-CPU example.
- [06_poi_csharp_diagnostic_dsl.md](references/06_poi_csharp_diagnostic_dsl.md):
  `DualCpuSystemState` setup (Modes A/B), `DualCpuDiagnosticSession` stepping,
  strongly typed slice readers, `DeepInspectionSnapshot` diffs, operator/door
  stimuli, and `16.0 MHz` cycle horizons.
- [07_poi_harness_causal_and_lessons.md](references/07_poi_harness_causal_and_lessons.md):
  Harness selection matrix (`Debugger.Tests`, `DiagnosticLauncher`,
  `Architecture.Tests`, retired CLIs), bookmark-to-bookmark causal tracing,
  spin-loop detection, and past failure lessons.

## Bundled Templates & Worked Examples

- Investigation templates (`assets/`):
  - [assets/charter.md](assets/charter.md)
  - [assets/hypotheses.yaml](assets/hypotheses.yaml)
  - [assets/iteration-record.yaml](assets/iteration-record.yaml)
  - [assets/ledger.md](assets/ledger.md)
- Worked examples: [examples/README.md](examples/README.md)
  - `examples/clean_room_ipc/mailbox_handshake_spec.md`: Iron-Curtain-clean
    mailbox handshake specification (zero registers/mnemonics/tool labels).
  - `examples/poi_investigation/sample_hypothesis_excerpt.yaml`: Minimal
    perspective-explicit dual-CPU POI hypothesis record.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Clean-Room deliverables pass Iron Curtain scan: zero CPU registers,
  status flags, assembly mnemonics, `FUN_`/`DAT_` auto-symbols, or legacy
  file/line coordinates.
- [ ] Dirty-Room scratch files, Ghidra exports, and raw traces stay inside
  `./.temp/`.
- [ ] Unspecified details escalated via `[CCR-xxx]` rather than guessed.
- [ ] POI investigations validate every `poi_id`/`marker` against catalog,
  use perspective-explicit observables, and include >= 1 intermediate check
  plus >= 1 negative control.
- [ ] Zero synthetic RAM/DPRAM pokes (`R-NO-SYNTHETIC-STATE`) and UI views
  untouched (`git diff -- "*.xaml" "*.xaml.cs"` empty).
- [ ] Every closed hypothesis passes `R-ZERO-EDIT-EXIT`, `SnapshotDiff`
  (`UnmappedAccesses == 0` / triaged), and Loop 3 cumulative regression run.

## Divergence Class Quick Router

| Class | Meaning | Single Allowed Corrective Action |
| --- | --- | --- |
| `D-REACH` | Target POI missed / spin / halt | Adjust stimulus or fixture only (zero RAM pokes) |
| `D-OBS` | Missing marker or capture | Author POI in `firmware-mod/` + validate + bit-exact build |
| `D-EMU` | Emulator disagrees with firmware | Fix C# emulator code (never `.xaml`/`.xaml.cs`) |
| `D-MOD` | Mode B custom build mismatch | Fix behind feature flag; keep Step 1 default bit-exact |
| `D-MAP` | Unmapped access or Category A/B/C gap | Promote `MemoryMap*` slice + sync `.x68` equates |
| `D-HYP` | Firmware contradicts claim | Revise claim & predictions; re-run clean |
| `D-TOOL` | Harness / snapshot / CLI bug | Fix tooling; re-run unchanged hypothesis |
| `D-IRR` | Irrecoverably false claim | Stop; write tripartite `DISPROVEN` proof |

## Conventions Used Across This Skill

- **`[CCR-xxx]`**: Clean-Room Clarification Request escalated to Dirty Room.
- **`[ERR-xxx]` / `[OMIT-xxx]`**: Confirmed defect / unmapped code item.
- **`D-*`**: Divergence class (`D-REACH`, `D-OBS`, `D-EMU`, `D-MOD`, `D-MAP`,
  `D-HYP`, `D-TOOL`, `D-IRR`).
