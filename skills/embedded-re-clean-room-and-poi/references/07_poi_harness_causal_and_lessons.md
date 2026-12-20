# 07. Harness Selection, Causal Tracing & Past Failure Lessons

## Contents

- [Part A: Harness Selection Guide](#part-a-harness-selection-guide)
- [Part B: Causal Tracing & Snapshot-Diff Checkpoints](#part-b-causal-tracing--snapshot-diff-checkpoints)
- [Part C: Lessons Learned & Guardrails](#part-c-lessons-learned--guardrails)

---

## Part A: Harness Selection Guide


## Decision matrix

| Question / Scope | Choose Harness | Project / Class |
|---|---|---|
| Dual-CPU firmware interaction, POI progression, DPRAM/RD-24/IF-401/DP-178 integration, door lifecycle, snapshot diffs | **`DualCpuDiagnosticSession`** (in xUnit tests) | `emu-v2/common/FlexicartEmu.V2.Debugger.Tests` (`DualCpuSystemState` + `DualCpuDiagnosticSession`) |
| Debugger ViewModel parity (`OperatorConsoleViewModel`, `TopRibbonViewModel`, `KinematicsMonitorViewModel`, `Chassis2DMonitorViewModel`, `SnapshotInspectorViewModel`), headless CLI scenario runs, offscreen PNG captures | **`DiagnosticLauncher`** (`DiagnosticDebuggerHost`) | `emu-v2/tooling/FlexicartEmu.V2.Tooling.DiagnosticLauncher` (`dump-cartography`, `trace-poi`, `scenario`, `capture-ui`) |
| Interactive WPF debugging or manual UI inspection | **`FlexicartEmu.V2.Debugger`** | `emu-v2/common/FlexicartEmu.V2.Debugger` (`IDualCpuSessionHost`) |
| Board-local CPU/TMP68301 behavior, single-board NetArchTest rules, CPU dependency isolation | **`CPU107.Architecture.Tests` / `CPU118.Architecture.Tests`** | `emu-v2/cpu-107/*` & `emu-v2/cpu-118/*` |
| JIT vs cycle-stepped TMP68301 equivalence | **`TMP68301.Jit.Tests`** | `emu-v2/common/FlexicartEmu.V2.TMP68301.Jit.Tests` |
| UI `ND1` / 7-segment display rendering unit specs | **`UIConsole.Tests`** | `emu-v2/common/FlexicartEmu.V2.UIConsole.Tests` |

## Dual-CPU verification (`Debugger.Tests` & `DualCpuDiagnosticSession`)

Use `DualCpuDiagnosticSession` inside `FlexicartEmu.V2.Debugger.Tests` whenever testing authentic hardware scenarios (`S-00..S-11`, `H-01..H-17`):
- Boots `FlexicartDualCpuSystem` with `CPU-107` v3.11 (`0x7F19`) and `CPU-118` v1.52 (`0x4674`) in `16.0 MHz` lockstep.
- Uses `WithDefaultFirmwares` and `LoadDefaultPoiCatalogs` (walking parent directories automatically from any bin depth).
- Uses `Shouldly` assertions (`ShouldBe`, `ShouldContain`, `ShouldBeEmpty`)--never `FluentAssertions`.
- Zero magic hex addresses in test assertions: import `MemoryMapCPU107`, `MemoryMapCPU118`, `MemoryMapShared` constants and `MemorySliceDescriptor`s.

## Headless ViewModel & CLI automation (`DiagnosticLauncher`)

Run `dotnet run --project emu-v2/tooling/FlexicartEmu.V2.Tooling.DiagnosticLauncher` for repeatable CLI inspections and `.temp/` artifacts without opening a WPF window:

| Subcommand | Purpose | Output |
|---|---|---|
| `dump-cartography [--perspective all\|107\|118\|shared] [--out <path>]` | Emits unified `MemoryMap` slice catalog + Category A/B/C topology gaps | `.temp/diagnostics/` Markdown/JSON |
| `trace-poi --poi <ID[,ID...]> [--max-cycles N] [--stimulus btn:cycle,...] [--json <path>]` | Boots `IDualCpuSessionHost`, tracks POIs & ViewModels, diffs snapshots, reports undescribed mutations | Console summary + JSON report |
| `scenario --name <scenario> [--max-cycles N] [--json <path>]` | Runs named end-to-end dual-CPU operator horizons (`H01-poweron-post`.. `H09-door-open-park`) via `OperatorConsoleViewModel` commands | Console summary + JSON report |
| `capture-ui [--panel all\|ribbon\|operator\|chassis\|kinematics\|snapshot] [--output <dir>]` | Renders real WPF UserControls bound to live dual-CPU ViewModels to PNG | `.temp/diagnostics/*.png` |

## Board-local & architecture suites (`Architecture.Tests`)

- Keep zero cross-dependencies between `emu-v2/cpu-107/` and `emu-v2/cpu-118/`.
- Run both `Architecture.Tests` suites after any modification to `FlexicartEmu.V2.Contracts`, `Bus`, `Memory`, `Devices`, or `Emulator`.
- Do **not** introduce new `SetCpu107State` / synthetic state shortcuts in `Architecture.Tests` investigations.

## Retired / ignored harnesses

- **Ignore `FlexicartEmu.V2.CPU107.Cli` and `FlexicartEmu.V2.CPU118.Cli`**: Legacy single-CPU console runners predating `ARCH-EMU-V2-CONSOLIDATED-001`. Do not add new scenarios to them or cite their output as evidence for dual-CPU behavior.
- **UI XAML Views (`FlexicartEmu.V2.Debugger/Views/**`)**: Read-only during emulator alignment investigations. Never modify `.xaml` or `.xaml.cs` files; log any View<->ViewModel gaps in `emulator-ledgers/investigations/<slug>/debugger-ui-wiring-findings.md`.

---

## Part B: Causal Tracing & Snapshot-Diff Checkpoints


## Bookmark-to-bookmark chains

Never run blindly for 200M cycles and assert only the final state. Break every scenario into causal hops:

1. **Cold reset** -> `CPU107_BOOT_HARDWARE_INIT` / `CPU118_BOOT_HARDWARE_INIT` (`AMAR0`/`AMAR1` chip-select remap completed)
2. **Self-test completion** -> `CPU118_MBOX_COLD_BOOT_HANDSHAKE` (`0x00D00000` <-> `0x00B00000` sync)
3. **Pre-operator idle** -> `CPU118_MBOX_REQUEST_INITIAL_BLINK` -> `CPU107` commits DP-178 `"INITIAL "` blinking + `ND1 ~0`
4. **Operator key relay** -> `PressOperatorInitial` -> `CPU107` `0x00B00596 = 1` -> `CPU118` solid `"INITIAL "` (`0x00D00412 = 0x0002`)
5. **Sub-stage hops** -> Use `ProgressToAnyBreakpoint` when racing `CPU-107` and `CPU-118` milestones or multi-branch outcomes (`Error` vs `Success`).

When a routine jumps dynamically or branches inside a state machine (`LAB_08AD` States `0..5` vs `LAB_0696` Stages `0..7`):
- Register breakpoints for **all candidate targets** in `ProgressToAnyBreakpoint(targets, out var hit)`.
- Inspect `hit.CpuId`, `hit.BookmarkName`, `hit.Address`, and `hit.MasterCycle` to establish true causal order between `CPU-107` and `CPU-118`.

## Automatic `DeepInspectionSnapshot` checkpoints

Pass `captureSnapshot: true` on each causal hop so `FlexicartDebuggerController` stores page-deduplicated snapshots (16 KB `0x4000` FNV-1a hashed pages):

```csharp
session.ProgressToBookmark("CPU118_MBOX_COLD_BOOT_HANDSHAKE", maxCycles: 10_000_000, captureSnapshot: true);
var bootDiff = session.DiffLastTwoSnapshots(EmulatorMemoryPerspective.AllPerspectives);
```

This reveals in a single diff:
- Exact CPU-107 and CPU-118 register changes (`D0..D7`, `A0..A7`, `PC`, `SR`, `USP`, `SSP`)
- TMP68301 timer/IRQ latch transitions (`IMR`, `IISR`, `TCSR`)
- `KinematicsAndIf401` axis positions, speeds, 8254 counters, and optical sensors
- `Devices` snapshots (`Dp178`, `DoorLifecycle`, `Rd24`, `If373`, `Ck39`)
- Modified memory slices across all 3 perspectives (`Cpu107AddressSpace`, `Cpu118AddressSpace`, `SharedDeviceRelative`)

## Interpreting `UnmappedBusAccessRecord` & `UndescribedMemoryMutationRun`

Check both collections at **every** Loop 1/2 hop:

1. **`UnmappedAccesses` (`diff.UnmappedAccesses`)**:
 - Every item gives `(CpuId, ProgramCounter, Address, IsWrite, SizeBytes, Value, MasterCycle)`.
 - Look up `ProgramCounter` via `poi_extractor.py query --address 0x<PC>` or inspect `.x68` source.
 - Determine whether firmware genuinely accessed an unmapped hardware decode slot (add to `MemoryMap*` -> **D-MAP**) or whether `MemoryService` / `AddressBus` misrouted a valid device window (**D-EMU**).
2. **`UndescribedMutations` (`diff.UndescribedMutations`)**:
 - **Category A (`UndescribedBackingGap`)**: Firmware modified backed SRAM/DPRAM bytes inside a gap between named `MemoryMap` leaf slices (`NearestLowerSymbol.. NearestUpperSymbol` tells you where to inspect).
 - **Category B (`UnmappedUpperSram256K`)**: Firmware accessed upper 256 KB SRAM beyond currently mapped chip size.
 - **Category C (`UnmappedBusHole`)**: Bus read/write landed in an unmapped bus hole.
 - Triage and promote persistent hardware/firmware variables via `dual-CPU memory cartography` (**D-MAP**).

## Polling-loop throttling & `IsSpinLoopDetected`

Firmware executive loops (`Task_MainExecutive`, `Mailbox_PollPacket70`) spin across idle cycles waiting for timer or DPRAM flags:
- `DualCpuDiagnosticSession` tracks the last 16 PCs per CPU (`_recentPcRing107`, `_recentPcRing118`). If the same PC repeats >= 8 times in 16 slots, `IsSpinLoopDetectedCpu107` / `IsSpinLoopDetectedCpu118` turns `true` (`SpinLoopPcCpu107`, `SpinLoopCycleCountCpu107`).
- A **tight self-branch spin** (`BRA.S *` with interrupts masked) never progresses--treat as `D-REACH` immediately.
- A **timer-driven idle loop** (`Task_MainExecutive`) *does* progress once `Timer0`/`Timer1`/`CK-39` interrupts fire. Use `Cpu118Board` / `Cpu107Board` POI throttling (`16,000,000` cycles = 1 virtual second) in logs rather than flooding `.temp/` traces.

## Trace artifact export in `.temp/`

Store all JSON diffs, cartography dumps, iteration YAML records, and offscreen PNG renders strictly under:
- `emulator/.temp/investigations/<yyyymmdd>-<slug>/` (`charter.md`, `hypotheses.yaml`, `iterations/`, `traces/`, `ledger.md`)
- `emulator/.temp/diagnostics/` (CLI outputs from `DiagnosticLauncher trace-poi`, `scenario`, `capture-ui`, `dump-cartography`)

---

## Part C: Lessons Learned & Guardrails


## Why `R-NO-SYNTHETIC-STATE` is mandatory

Prior single-CPU investigations (`Dp178PowerUpLifecycleInvestigationTests`, early V1 harnesses) poked synthetic values directly into `CPU-107` SRAM (`0x0002A698`, `0x000278F0`) or faked `CPU-118` DPRAM status bytes (`0x00B00000`, `0x00D005B6`) to jump past slow POST timers or unresponsive peer firmware:
- **Failure mode**: Masking missing clock interrupts (e.g., 25 Hz CK-39 genlock or 500 Hz servo timer), silencing unmapped bus errors, and producing tests that pass while real interactive emulation hangs at `"POWER ON"` or `"09"`.
- **Rule**: No hypothesis earns `CONFIRMED` or `CONFIRMED_AFTER_ALIGNMENT` if it pokes firmware internal variables. Start from cold power-on, drive explicit switch/button/door stimuli, and fix the emulator when authentic firmware stalls.

## Asymmetric perspective bus collisions (`0x00C0xxxx`, `0x00B00062`)

`CPU-107` and `CPU-118` reuse identical numerical bus addresses for completely different physical chips:
- `0x00C00000..0x00C01FFF`: `CPU-107` addresses **DP-178 Front Panel**, while `CPU-118` addresses **IF-401 Actuators & 8254 CTCs**.
- `0x00B00000..0x00B00FFF`: `CPU-107` addresses **IC-14 DPRAM**, while `CPU-118` addresses **RD-24 Barcode Laser Scanner** (which `CPU-107` sees at `0x00A1C000`).

Observed failures when `MemoryBusRequestEvent.Perspective` checks were omitted:
1. `CPU-118` writing IF-401 traverse velocity (`0x00C00001`) or sub-arm velocity (`0x00C00201`) corrupted `Dp178FrontPanelResponder`.
2. `CPU-118` programming IF-401 Traverse 8254 Counter 0 (`0x00C01201`) with bit 7 set falsely triggered `DoorLifecycleDevice` solenoid unlatching mid-homing.
3. `CPU-107` writing DPRAM handshake bytes (`0x00B00062`) collided with `Rd24BarcodeResponder` scan triggers (`0x00B00062`), while `CPU-118`'s bridge failed to publish `MemoryAccessLane` write events for genuine RD-24 triggers (`0x00C01407` / `0x00B00062`).
- **Rule**: Every shared responder on `MemoryAccessLane` must filter `req.Perspective`, and every test assertion must specify `Cpu107Mem*` vs `Cpu118Mem*` vs `Shared*`.

## Physical door lifecycle without dummy proxies

Splitting door state across `OperatorDevice.SetCabinetDoor` (writing `0x00027831` onto the shared bus), `DualCpuSessionHost._doorDevice` (bound to `_dummyKinematics`), and a second scoped `DoorLifecycleDevice` in `FlexicartDualCpuSystem` caused:
- Door changes before `TurnOn` (`Stopped`) failing to propagate to the live session.
- `TurnOff` losing door open/closed persistence.
- `DoorLifecycleDevice` spuriously overriding DPRAM (`0x00B005B6`) instead of letting `CPU-118` read `0x00C01E01`/`0x00C01801` sensors.
- **Rule**: `DoorLifecycleDevice` is a **single permanent application singleton** (no `DummyDoorDevice`), `IsDoorOpen` persists across `Stopped`/`Running`/`Paused`/`TurnOff`, and only `OperatorCloseDoorAction` (`CloseDoor`) can close an open door.

## Firmware file & catalog resolution depth bug

`DualCpuSystemState.WithDefaultFirmwares` previously hardcoded 5 `..` hops (`..\..\..\..\..`), which silently failed when `FlexicartEmu.V2.Debugger.Tests` ran from `emu-v2/common/FlexicartEmu.V2.Debugger.Tests/<build-out>/Debug/net10.0-windows/` (6 levels deep). With zeroed ROM/SRAM, the CPU executed `ORI.B #0, D0` (`0x0000`) sequentially from `0x00000000` past `0x00000408`, creating a phantom hit on mirrored address `0x00200408` and returning zero real SRAM mutations!
- **Rule**: Always verify ROM loaded (`ReadCpu107Slice` ROM vector != `0x00000000`) and resolve `original-firmware-binaries/`, `firmware-clean/`, and `firmware-mod/` assets via recursive parent-directory search (`DualCpuFirmwareLocator.LocateRepoRoot`).

## Local SRAM vs shared-bus slice routing

Previously, `DualCpuDiagnosticSession.ExpectCpu107` and `ExpectCpu118` queried `_system.SharedMemory` unconditionally, so passing `CPU-107` / `CPU-118` local SRAM descriptors (`< 0x00080000`) read empty fallback buffers or shared memory instead of `Board.ReadLocalMemory`. Always use `ReadCpu107Slice` / `ReadCpu118Slice` and verify `UnmappedAccesses` is empty.
