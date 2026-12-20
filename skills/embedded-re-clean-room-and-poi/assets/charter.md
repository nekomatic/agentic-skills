# Investigation Charter: <Short Descriptive Title>

- **Date / Slug**: `<yyyymmdd>-<slug>`
- **Investigation Location (transient)**: `emulator/.temp/investigations/<yyyymmdd>-<slug>/`
- **Promotion Target (durable)**: `emulator-ledgers/investigations/<slug>/ledger.md`

## 1. Core Question & Scope
<State precisely what hardware/firmware behavior is under investigation and which operator or manual notes motivate it.>

## 2. Firmware Truth & Targets
- **Ultimate Ground Truth (`original-firmware-binaries/`)**: CPU-107 (`cpu-107-3.11-7F19-normal.bin`, `0x7F19`) & CPU-118 (`cpu-118-1.52-4674-normal.bin`, `0x4674`)
- **Primary POI Track (`firmware-mod/`)**: `firmware-mod/cpu-107-mod` (41 POIs) & `firmware-mod/cpu-118-mod` (49 POIs) -- Step 1 default build (`config/default.json`) verified 100.000% bit-exact (`FC: no differences encountered`) against `original-firmware-binaries/`
- **Read-Only Reference (`firmware-clean/` & `firmware-port/`)**: `firmware-clean/` is strictly read-only (0 POIs; requires staged `.temp/` build verification vs `original-firmware-binaries/` before any cross-check); `firmware-port/` (`cpu-107-port/`, `cpu-118-port/`) is strictly read-only for agents (staged `.temp/` compile check + 3-level soundness audit)

## 3. Initial Hardware Parity Contract (`R-PARITY`)
- **Chassis Preset**: `BetacamChassisPreset.Betacam_2Vtr_6Bin` (`2` bottom Betacam VTRs + `6` top Betacam `4U` bin units)
- **Initial Carriage Position**: `WithOperatorBottomLeftInitialPosition` (or explicit `(elevatorSteps, traverseSteps, subArmSteps)`)
- **Loaded Cassettes**: e.g., `(0x1001, "BC-TAPE-001")`, `(0x1004, "BC-TAPE-004")`, `(0x1012, "BC-TAPE-012")`
- **Door Initial State**: Closed & latched (`WithCabinetDoorClosed(true)`) on persistent `DoorLifecycleDevice` (no dummy proxy)
- **DIP / Rotary / Test Switches**: `CPU-107` S4=`0xFF`, S5=`0xFF`, S6=`0x00`, S7=`false`; `CPU-118` S3=`0xFE`, S4=`false`
- **No Synthetic State (`R-NO-SYNTHETIC-STATE`)**: Zero `SetCpu107State` / `SetCpu118State` RAM/DPRAM pokes.

## 4. Harnesses & Verification Matrix
- **DSL / Automated Suite**: `FlexicartEmu.V2.Debugger.Tests` (`DualCpuSystemState` + `DualCpuDiagnosticSession`)
- **ViewModel / Headless UI Parity**: `FlexicartEmu.V2.Tooling.DiagnosticLauncher` (`DiagnosticDebuggerHost`) driving `OperatorConsoleViewModel`, `TopRibbonViewModel`, `KinematicsMonitorViewModel`, `Chassis2DMonitorViewModel`, `SnapshotInspectorViewModel`
- **UI Read-Only Contract**: Never modify `.xaml` / `.xaml.cs` files under `FlexicartEmu.V2.Debugger/`; document UI wiring gaps only in `debugger-ui-wiring-findings.md`.

## 5. Budgets & Exit Criteria
- Max iterations per hypothesis: `6` (mandatory `step-back` after `3` consecutive iterations in the same divergence class).
- Every hypothesis requires `R-ZERO-EDIT-EXIT`, xUnit + Shouldly test coverage, `SnapshotDiff` `UnmappedAccesses == 0`, and Loop 3 cumulative pass before ledger promotion.
