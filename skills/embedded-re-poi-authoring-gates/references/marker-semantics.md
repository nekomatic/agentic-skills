# Marker Semantics and Naming

## Contents
- [Block-level fields](#block-level-fields)
- [Marker types](#marker-types)
- [Marker fields](#marker-fields)
- [`capture` syntax](#capture-syntax)
- [Naming conventions](#naming-conventions)
- [Choosing a marker for an observable](#choosing-a-marker-for-an-observable)

## Block-level fields

| Field | Required | Validated by extractor | Meaning |
|---|---|---|---|
| `POI_ID` (`BEGIN`/`END` lines) | yes | uniqueness across tree | Canonical key used by catalogs, C#, and `Debugger` |
| `description` | yes | presence | Concise description of what executes at this location |
| `category` | yes | presence | e.g. `boot`, `scheduler`, `dispatch`, `interrupt`, `ipc`, `ui`, `motion`, `diagnostics` |
| `subsystem` | yes | presence | e.g. `boot`, `core`, `commands`, `dpram`, `mailbox`, `panel`, `nvram`, `kinematics` |
| `rom_address` | strongly recommended | `0x` hex syntax; `[WARN]` if missing | Full CPU address of the first instruction after the block |
| `symbol` | recommended | -- | Label immediately following the block (auto-inferred if omitted) |
| `tags` | optional | -- | List of tags for `query --tag` / `list --tag` |
| `markers` | optional | `type`, `name`, hex address syntax | Sub-anchors (registered alongside `POI_ID` by `DualCpuPoiCatalogLoader`) |

## Marker types

All three `poi_extractor.py` scripts validate against the exact same `VALID_MARKER_TYPES`:

| `type` | Anchor address | Meaning | Consumed in C# (`DualCpuDiagnosticSession`) |
|---|---|---|---|
| `bookmark` | marker `rom_address` or parent `rom_address` | Execution reached target instruction. | `ProgressToBookmark("<POI_ID_or_marker>")` |
| `breakpoint` | same | Mandatory stop-and-assert anchor. | `ProgressToBookmark("<POI_ID_or_marker>", captureSnapshot: true)` |
| `branch_decision` | `branch_pc` (Bcc/DBcc/JR/JP cc), `target_pc` (taken target) | Records branch taken vs fall-through path. | Pause at `<marker>` (`branch_pc`), call `StepCpu107Instruction`/`StepCpu118Instruction`, compare `NextInstructionAddress == target_pc` |
| `isr_entry` | ISR first instruction | Interrupt service routine entry. | Pause at entry; inspect TMP68301 `IMR`/`IISR` and vector |
| `isr_exit` | `RTE` / `RETI` / `RETN` address | Interrupt service return point. | Pause at exit; diff snapshot before/after ISR |
| `memory_watch` | watched address in `capture` or `note` | Memory/MMIO state watchpoint. | `Debugger.AddWatcher(...)` / `DiscoverUndescribedMutations` / `ReadCpu107Slice` / `ReadCpu118Slice` |

## Marker fields

| Field | Applies to | Validation & notes |
|---|---|---|
| `type` | all | Required; one of the 6 `VALID_MARKER_TYPES` |
| `name` | all | Required; unique within the POI; registered in `DualCpuPoiCatalogLoader` |
| `rom_address` | optional on any marker | `0x` hex; overrides parent POI `rom_address` in `DualCpuPoiCatalogLoader` when pointing inside a routine |
| `branch_pc`, `target_pc` | `branch_decision` | `0x` hex; `DualCpuPoiCatalogLoader` registers marker at `branch_pc` if `rom_address` is absent |
| `timing` | `bookmark`, `breakpoint` | `before_instruction` (default pre-execution check) or `after_instruction` |
| `capture` | any | List of registers or perspective-explicit memory expressions to inspect upon hit |
| `note` / `description` | any | Human explanation (prefer `note` on m68k, `description` on IF-373) |

## `capture` syntax

```text
capture: ["D7", "A0", "Cpu118Mem16(0x00D00412)", "Cpu118Mem8(0x00C01A01)", "Cpu107Mem16(0x00B00412)"]
```

- **m68k registers**: `D0`..`D7`, `A0`..`A7`, `SR`, `PC`, `USP`, `SSP`.
- **Z80/HD64180 registers**: `A`, `F`, `B`, `C`, `D`, `E`, `H`, `L`, `BC`, `DE`, `HL`, `IX`, `IY`, `SP`, `PC`.
- **Memory**: Always use perspective-explicit `Cpu107Mem8|16|32(0x...)` or `Cpu118Mem8|16|32(0x...)` (or `SharedDpram*` / `SharedActuators*`) so `0x00C0xxxx` and `0x00B0xxxx` never collide.

## Naming conventions

- `CPU-107`: `CPU107_<SUBSYSTEM>_<WHAT>` (e.g., `CPU107_ISR_EXTINT1_DPRAM_RX`)
- `CPU-118`: `CPU118_<SUBSYSTEM>_<WHAT>` (e.g., `CPU118_MBOX_POLL_PACKET70`)
- `IF-373`: `POI_IF373_<WHAT>` (e.g., `POI_IF373_COLD_BOOT`)
- Upper snake case, ASCII only; do not embed addresses in new IDs except when matching existing ROM-named symbols.
- Check [catalog-and-drift.md](catalog-and-drift.md#known-drift-baseline) before naming so new POIs reconcile `KnownPointsOfInterest`.

## Choosing a marker for an observable

| Investigation needs to observe... | Author |
|---|---|
| "Code path X was entered" | `bookmark` at X |
| "Value V in register or perspective memory at X" | `bookmark` at X with `capture` |
| "Which branch direction was taken at Bcc X" | `branch_decision` with `branch_pc` and `target_pc` |
| "Interrupt handler runs / finishes" | `isr_entry` + `isr_exit` |
| "Memory / MMIO slice M changes or reaches value" | `memory_watch` naming M + perspective |
| "Mandatory stop-and-snapshot checkpoint" | `breakpoint` |
