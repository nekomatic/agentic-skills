# C# Diagnostic DSL & Perspective Observables (`DualCpuDiagnosticSession`)

## Contents
- [Session setup (`DualCpuSystemState`)](#session-setup-dualcpusystemstate)
- [Execution & breakpoint progression](#execution--breakpoint-progression)
- [Perspective-explicit memory & slice readers](#perspective-explicit-memory--slice-readers)
- [Snapshots, diff reports & undescribed mutations](#snapshots-diff-reports--undescribed-mutations)
- [Operator stimuli & cabinet door controls](#operator-stimuli--cabinet-door-controls)
- [Master-clock cycle horizons (`16.0 MHz`)](#master-clock-cycle-horizons-160-mhz)
- [Sub-marker resolution & `R-NO-SYNTHETIC-STATE`](#sub-marker-resolution--r-no-synthetic-state)

## Session setup (`DualCpuSystemState`)

Namespace: `FlexicartEmu.V2.Emulator.Diagnostics.DualCpu` (DualCpuSystemState.cs (`emu-v2/common/FlexicartEmu.V2.Emulator/Diagnostics/DualCpu/DualCpuSystemState.cs`)).

```csharp
// Mode A: Unmodified Factory Firmware (default)
var state = new DualCpuSystemState()
    .WithDefaultFirmwares()                              // Resolves original-firmware-binaries/ CPU-107 (0x7F19) + CPU-118 (0x4674)
    .LoadDefaultPoiCatalogs()                            // Loads firmware-mod/cpu-107-mod & cpu-118-mod JSON catalogs (parent POIs + markers)
    .WithChassisPreset(BetacamChassisPreset.Betacam_2Vtr_6Bin)
    .WithOperatorBottomLeftInitialPosition()             // Elevator=165_000, Traverse=4_000, SubArm=0
    .WithCabinetDoorClosed(true)                         // Sets persistent DoorLifecycleDevice initial state
    .WithCpu107DipSwitch(4, 0xFF)
    .WithCpu107DipSwitch(5, 0xFF)
    .WithCpu118DipSwitch(0xFE);

// Mode B: Feature-Flagged Modified Firmware (custom verified builds)
var modState = new DualCpuSystemState()
    .WithModFirmwares(
        cpu107Version: "M3.11.01",                       // Looks up firmware-mod/cpu-107-mod/build/cpu-107_M3.11.01_custom/*.bin
        cpu118Version: "M1.52.01")                       // Looks up firmware-mod/cpu-118-mod/build/cpu-118_M1.52.01_custom/*.bin
    .LoadModPoiCatalogs()                                // Loads firmware-mod/cpu-107-mod & cpu-118-mod POI catalogs
    .WithChassisPreset(BetacamChassisPreset.Betacam_2Vtr_6Bin);

using var session = DualCpuDiagnosticSession.Create(state).Start(startPaused: true);
```

## Execution & breakpoint progression

DualCpuDiagnosticSession.cs (`emu-v2/common/FlexicartEmu.V2.Emulator/Diagnostics/DualCpu/DualCpuDiagnosticSession.cs`) steps both CPUs in lockstep at `16.0 MHz` master clock (`StepSingleCycle`):

| DSL Method | Behavior |
|---|---|
| `ProgressCycles(long cycleCount)` | Advances exact master clock cycles with spin-loop PC ring tracking. |
| `ProgressToBookmark(string name, long maxCycles = 50_000_000, bool captureSnapshot = false)` | Runs until registered `CPU-107` or `CPU-118` POI ID / symbol / marker name hits pre-instruction boundary; optionally captures `DeepInspectionSnapshot`. |
| `ProgressToCpu107Breakpoint(string nameOrHex, long maxCycles = 50_000_000)` | Runs specifically to a `CPU-107` bookmark or address. |
| `ProgressToCpu118Breakpoint(string nameOrHex, long maxCycles = 50_000_000)` | Runs specifically to a `CPU-118` bookmark or address. |
| `ProgressToAnyBreakpoint(IEnumerable<string> targets, out DualCpuBreakpointHit hit, long maxCycles = 50_000_000, bool captureSnapshot = false)` | Races multiple `CPU-107`/`CPU-118` POI targets; returns `true` + hit metadata (`DualCpuId`, `BookmarkName`, `Address`, `MasterCycle`) on first pre-instruction match. |
| `StepCpu107Instruction` / `StepCpu118Instruction` | Steps master cycles until the target CPU reaches its next instruction boundary (used at `branch_decision` markers). |
| `ProgressUntilCpu107DisplayValue(string hex, maxCycles)` / `ProgressUntilCpu118DisplayValue(...)` | Polls `ND1` formatted hex (`"~0"`, `"0F"`, etc.). |
| `ProgressUntilFrontPanelDisplayMatches(string text, Dp178DisplayMode? mode, maxCycles)` | Polls `FrontPanel.ActiveText` and `FrontPanel.DisplayMode` (`Blinking` / `Steady`). |

Note on pre-instruction acknowledgment: `ProgressToBookmark` sets `_acknowledgedCpu107BreakpointAddress` / `_acknowledgedCpu118BreakpointAddress` so hitting the exact same PC back-to-back steps past it cleanly on the next call, preventing re-trigger deadlocks.

## Perspective-explicit memory & slice readers

By architecture convention, **never use raw hex literals in test assertions or production reads**. Always pass strongly-typed `MemorySliceDescriptor`s from `MemoryMapCPU107`, `MemoryMapCPU118`, or `MemoryMapShared`:

| Method | Routing rule | Example slice descriptor |
|---|---|---|
| `ReadCpu107Slice(MemorySliceDescriptor slice, int? length = null, int offset = 0)` | `< 0x00080000` -> `Cpu107Board.ReadLocalMemory`; `0x00200000..0x0023FFFF` -> ROM; `>= 0x00FFFC00` -> TMP68301 regs; else -> `SharedMemory107` (`ForCpu107`) | `MemoryMapCPU107.Shared.Dpram.M2SCommandRequestWord.Descriptor` |
| `ReadCpu118Slice(MemorySliceDescriptor slice, int? length = null, int offset = 0)` | `< 0x00080000` -> `Cpu118Board.ReadLocalMemory`; `0x00200000..0x0023FFFF` -> ROM; `>= 0x00FFFC00` -> TMP68301 regs; else -> `SharedMemory118` (`ForCpu118`) | `MemoryMapCPU118.Board.Sram.WorkingRam.Descriptor` |
| `ReadSharedSlice(MemorySliceDescriptor slice, MemoryBusPerspective perspective, int? length = null, int offset = 0)` | Explicit shared-bus perspective read (`MemoryBusPerspective.Cpu107` or `Cpu118`) | `MemoryMapCPU118.Shared.Dpram.Cpu118CommandRequest.Descriptor` |
| `ExpectCpu107(slice, byte[] expected, int offset = 0)` / `ExpectCpu118(...)` | Asserts byte sequence match using board-accurate local or shared perspective | Same descriptors above |

Mapping hypothesis YAML observables to C#:
- `Cpu107Mem8|16|32(...)` -> `ReadCpu107Slice(...)` (or `session.SharedMemory107.ReadByte/Word/Long` with `MemoryMapCPU107.*` constants)
- `Cpu118Mem8|16|32(...)` -> `ReadCpu118Slice(...)` (or `session.SharedMemory118.ReadByte/Word/Long` with `MemoryMapCPU118.*` constants)
- `SharedDpram*` / `SharedBarcode*` / `SharedActuators*` -> `ReadSharedSlice(...)` or `DeepInspectionSnapshot.MemoryStore`

## Snapshots, diff reports & undescribed mutations

Every `DualCpuDiagnosticSession` creates a `FlexicartDebuggerController` (`session.Debugger`) and auto-captures snapshot #1 (`DebuggerPauseReason.PowerOnReset`, `"Power-On Baseline"`) on `.Start`:

```csharp
var snap = session.CaptureSnapshot("After Cold Boot", DebuggerPauseReason.ManualPause);

var diff = session.DiffLastTwoSnapshots(
    perspective: EmulatorMemoryPerspective.AllPerspectives,
    changedOnly: true);

// Inspect mirror coherency & bus safety
diff.IsDpramMirrorInSync.ShouldBeTrue();
diff.IsBarcodeMirrorInSync.ShouldBeTrue();
diff.UnmappedAccesses.ShouldBeEmpty();

// Inspect undescribed Category A (UndescribedBackingGap), B (UnmappedUpperSram256K), C (UnmappedBusHole) runs:
IReadOnlyList<UndescribedMemoryMutationRun> gaps = session.DiscoverUndescribedMutations(
    EmulatorMemoryPerspective.AllPerspectives);
```

`UndescribedMemoryMutationRun` fields:
`(Perspective, BackingRegion, GapCategory, StartAddress, EndAddress, ByteLength, BeforeBytes, AfterBytes, NearestLowerSymbol, NearestUpperSymbol)`.

`UnmappedBusAccessRecord` fields:
`(CpuId, ProgramCounter, Address, IsWrite, SizeBytes, Value, MasterCycle)`.

## Operator stimuli & cabinet door controls

Every physical user action must be explicitly invoked; devices never auto-trigger:

| Action | DSL Call (`DualCpuDiagnosticSession`) | UI ViewModel Equivalent (`FlexicartEmu.V2.Debugger`) |
|---|---|---|
| Press momentary `[INITIAL]` (`200 ms` dwell) | `session.PressOperatorInitial` or `PressFrontPanelButton(Dp178Button.Initial, 200)` | `OperatorConsoleViewModel.PushInitialCommand` |
| Press momentary `[DOOR OPEN]` (`200 ms` dwell) | `session.PressFrontPanelButton(Dp178Button.DoorOpen, 200)` | `OperatorConsoleViewModel.PushDoorOpenCommand` |
| Press momentary `[RECOVER]` | `session.PressOperatorRecover` | `OperatorConsoleViewModel.PushRecoverCommand` |
| Hold / release key manually | `session.HoldFrontPanelButton(...)` / `ReleaseFrontPanelButton(...)` | -- |
| Operator closes cabinet door (`OperatorCloseDoorAction`) | `session.CloseCabinetDoor` | `OperatorConsoleViewModel.CloseDoorCommand` |
| Operator unlatches door (`OperatorUnlatchDoorAction`) | `session.OpenCabinetDoor` | `OperatorConsoleViewModel.UnlatchDoorCommand` |
| Read front-panel text/mode/backlight | `session.FrontPanel.ActiveText`, `.DisplayMode`, `.DoorOpenBacklightMode` | `OperatorConsoleViewModel.RawDisplayText`, `.IsDisplayBlinking`, `.DoorOpenBacklightMode` |
| Expect front-panel state | `session.ExpectFrontPanelText("INITIAL")`, `ExpectFrontPanelDisplayMode(Dp178DisplayMode.Steady)` | Shouldly assertions on `OperatorConsoleViewModel` |

## Master-clock cycle horizons (`16.0 MHz`)

At `16,000,000` master cycles per virtual second:

| Virtual Time | Master Cycles | Typical Investigation Milestones |
|---|---|---|
| `10 ms` | `160,000` | ROM/SRAM POST early steps, chip-select remap (`Boot_Init_200408`) |
| `100 ms` | `1,600,000` | Full `0F -> 08` / `0F -> 01` boot & cold-boot DPRAM handshake |
| `250 ms` | `4,000,000` | Both `ND1` enter `~0` and DP-178 displays blinking `"INITIAL "` |
| `1.0 s` | `16,000,000` | `[INITIAL]` key dwell (`200 ms = 3,200,000` cycles) + solid `"INITIAL "` commit |
| `6.0 s` | `96,000,000` | Traverse right-rail homing (~5.9 s) |
| `22.0 s` | `352,000,000` | Elevator upward or downward full rack sweep (~22 s each) |

Always budget `maxCycles` tightly enough to catch stalled loops quickly during tests, while staying comfortably above measured cycle counts for full-motion stages.

## Sub-marker resolution & `R-NO-SYNTHETIC-STATE`

1. `DualCpuPoiCatalogLoader` registers each POI's `id` and `symbol` at `rom_address`, AND registers each marker `name` at its own `rom_address` or `branch_pc` (falling back to parent `rom_address` only when no marker-specific address is present). Always prefer `poi_id` or marker `name` strings with `ProgressToBookmark(...)`.
2. `DualCpuSystemState.SetCpu107State` / `SetCpu118State` exists only for reproducing pre-existing hardware state during unit isolation or negative testing--**never** use them in any `CONFIRMED*` scenario test to fake DPRAM handshakes (`0x00B00000`), bypass POST timers (`0x0002A698`), or skip initialization flags (`R-NO-SYNTHETIC-STATE`).
