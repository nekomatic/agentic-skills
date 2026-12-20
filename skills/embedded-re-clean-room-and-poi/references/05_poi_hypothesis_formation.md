# Hypothesis Formation (Loop 0)

## Contents
- [Hypothesis sources](#hypothesis-sources)
- [Core questions (MQ-lite)](#core-questions-mq-lite)
- [Reducing a claim to perspective-explicit predictions](#reducing-a-claim-to-perspective-explicit-predictions)
- [Queue validation checklist](#queue-validation-checklist)
- [Ordering](#ordering)
- [Worked dual-CPU example](#worked-dual-cpu-example)

## Hypothesis sources

Record the source of every hypothesis in `source.kind` and `source.ref`.

| `kind` | Examples | Typical weight |
|---|---|---|
| `firmware` | Code reading via `poi_extractor.py context`, cumulative listing, `firmware-mod/cpu-107-mod` / `cpu-118-mod` (and read-only `firmware-port/cpu-107-port` / `cpu-118-port`) | Highest: firmware is the truth |
| `manual` | `emu-v2/manu-docs`, Sony service manuals (cite manual, section, page) | High; may describe intended rather than edge-case behaviour |
| `operator` | Observed real hardware behaviour, timings, panel display notes | High for externally visible hardware sequence |
| `prior` | Earlier ledgers, closed hypotheses, plan documents | Medium; re-verify under dual-CPU lockstep, never inherit blindly |
| `emulator` | Emulator trace/bug (`UndescribedMemoryMutationRun`, `UnmappedBusAccessRecord`, wrong ViewModel state) | Starting point only; never evidence of firmware behaviour |

## Core questions (MQ-lite)

Answer these four questions for every routine or behaviour before writing a hypothesis. Each answer must cite a POI ID, marker, or `.x68` source line.

| # | Question | Typical POI / inspection evidence |
|---|---|---|
| MQ-1 **Trigger** | What causes this code to run? (reset, ISR vector, DPRAM mailbox, hardware timer, caller) | `isr_entry`, caller `bookmark`, mailbox dispatch POI |
| MQ-2 **External inputs** | Which hardware/shared inputs does it read, and from which CPU perspective? (DIP/test switch, `CPU-107` vs `CPU-118` DPRAM window, IF-401 mux sensors, RD-24, DP-178) | `capture: ["Cpu118Mem8(0x00C01A01)"]`, `memory_watch` |
| MQ-3 **Mutations** | What state does it write (local SRAM, DPRAM mailbox, `ND1` latch, DP-178 CRAM, actuators, ViewModels), and what `UndescribedMemoryMutationRun` ranges appear? | `SnapshotDiff`, `DiscoverUndescribedMutations`, `memory_watch` |
| MQ-4 **Reachability** | Under which runtime conditions is the path reached vs skipped? | `branch_decision` at the guarding `Bcc` |

**Optional context questions (`CQ-*`):** add for cross-CPU ordering (`CPU-118` writes `0x00D00412` before `CPU-107` reads `0x00B00412`), timing windows (500 Hz servo tick, 25 Hz CK-39 genlock, watchdog strobe), EndCode paths, or ISR re-entrancy.

Avoid generic templated answers across hypotheses (see [07_poi_harness_causal_and_lessons.md](07_poi_harness_causal_and_lessons.md)).

## Reducing a claim to perspective-explicit predictions

A claim is testable only as a machine-checkable list of predictions:

```yaml
predictions:
  - poi_id: CPU118_MBOX_REQUEST_INITIAL_BLINK
    marker: Request_Initial_Blink_Commit
    observable: "Cpu118Mem16(0x00D00412)"     # Explicit perspective: Cpu107Mem* | Cpu118Mem* | SharedDpram* | Register | ViewModel | Device
    expected: "== 0x0080 after_instruction"
    timing: before_instruction
  - poi_id: CPU107_PANEL_COMMIT_VFD
    marker: Vfd_Commit_Exit
    observable: "Cpu107Mem16(0x00B00412)"
    expected: "== 0x0080 and OperatorConsoleViewModel.RawDisplayText == 'INITIAL ' and IsDisplayBlinking == true"
    timing: after_instruction
```

Rules:
1. **Perspective prefix mandatory for shared bus / memory**: Never write ambiguous `Mem16(0x00D00412)`. Always specify `Cpu107Mem8|16|32(...)`, `Cpu118Mem8|16|32(...)`, `SharedDpram8|16|32(...)`, `SharedCommonRam...`, `SharedFrontPanel...`, `SharedBarcode...`, or `MemoryMapCPU107.*` / `MemoryMapCPU118.*` slice name.
2. **One observable per prediction**: Split compound claims into separate predictions.
3. **Machine-checkable `expected`**: Exact equality, range, boolean, `reached`, `not_reached`, `taken`, `not_taken`, ViewModel property value, or `UndescribedMutations == empty` / classified `D-MAP`.
4. **Intermediate + negative control (`R-PROGRESS`)**: Every hypothesis must include at least one intermediate POI/marker prediction between trigger and outcome AND at least one negative control (e.g., without `[INITIAL]` key press, carriage stays parked and `INITIAL ` never stops blinking).
5. **Authentic state (`R-NO-SYNTHETIC-STATE`)**: Never plan `SetCpu107State` / `SetCpu118State` to fake firmware flags, skip POST timers, or force DPRAM responses.
6. **Gap handling**: If no POI/marker covers the check, mark the hypothesis blocked on **D-OBS** (`POI catalog authoring`); do not use raw uncatalogued addresses.

## Queue validation checklist

Reject and repair the queue before Loop 1 if any check fails:

- [ ] Every `poi_id` exists in the catalog (`python tools/pipeline/poi_extractor.py query --target <cpu> --search <id>` or `show <id>`).
- [ ] Every `marker` exists under that `poi_id` in the catalog.
- [ ] Every shared-memory observable declares an explicit perspective (`Cpu107Mem*`, `Cpu118Mem*`, or `Shared*`).
- [ ] `preconditions` specify `chassis_preset` (`Betacam_2Vtr_6Bin`), initial axis coordinates, cassettes, door state, DIP/test switches, and explicit operator stimuli (zero synthetic pokes).
- [ ] Every hypothesis has >= 1 intermediate prediction and >= 1 negative control.
- [ ] `depends_on` forms an acyclic DAG.

## Ordering

Order by `depends_on`, then lifecycle sequence:
`power-on reset -> boot/CS remap -> POST -> DPRAM cold-boot sync -> ND1 ~0 + blinking INITIAL -> [INITIAL] key -> solid INITIAL -> Sub-Arm/Traverse/Elevator homing -> shutter calibration -> VTR probes -> diagonal/barcode sweep -> solid IN USE -> [DOOR OPEN] key -> top-right park -> solenoid PL1 open -> manual CloseDoor`.

## Worked dual-CPU example

Charter question: "Does unmodified `CPU-118` request blinking `"INITIAL "` organically after cold boot, and does `CPU-107` commit blinking `"INITIAL "` to DP-178 and `OperatorConsoleViewModel` without pressing `[INITIAL]`?"

| Step | Output |
|---|---|
| MQ-1 | Trigger: `CPU-118` cold-boot handshake completes (`CPU118_MBOX_COLD_BOOT_HANDSHAKE`) -> background check sees axis-initialized flag (`0x00010741 == 0`) |
| MQ-2 | Inputs: `Cpu118Mem8(0x00010741)` (local SRAM), DPRAM readiness strobe |
| MQ-3 | Mutations: `Cpu118Mem16(0x00D00412) = 0x0080`, `Cpu118Mem16(0x00D00404) = 0x0001` -> mirrored to `Cpu107Mem16(0x00B00412)`; `CPU-107` writes `"INITIAL "` + `SYN` (`0x16`) to DP-178 (`0x00C00204..0x00C00213`) |
| MQ-4 | Reachability: Skipped only if axis datum flag (`0x00010741`) is already non-zero |
| CQ-Sync | Mirror coherency (`IsDpramMirrorInSync == true`) and no `CPU-107`/`CPU-118` perspective collision on `0x00C00204` (`DP-178` vs `IF-401`) |
| Predictions | Intermediate: `CPU118_MBOX_COLD_BOOT_HANDSHAKE` reached & both `ND1` enter `~0`; Outcome: `OperatorConsoleViewModel.RawDisplayText == "INITIAL "` with `IsDisplayBlinking == true`; Negative control: without `PushInitialCommand`, `Kinematics` axes stay motionless (`D-EMU` if auto-triggered) |
