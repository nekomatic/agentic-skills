# Dialect: m68k (CPU-107, CPU-118)

| Item | CPU-107 | CPU-118 |
|---|---|---|
| Reference Tree (Read-Only, 0 POIs) | `firmware-clean/cpu-107-clean/` | `firmware-clean/cpu-118-clean/` |
| Modified Tree (Primary POI Track) | `firmware-mod/cpu-107-mod/` | `firmware-mod/cpu-118-mod/` |
| Role | Master system controller | Mechanism controller (servo, kinematics, ND1 display) |
| CPU | Toshiba TMP68301 (68000 core), 24-bit address bus | same |
| Sources | `src/main.x68` + `src/**/*.x68` (`boot/`, `core/`, `commands/`, `dispatch/`, `subsystems/`, `lib/`, `inc/`) | `src/main.x68` + `src/**/*.x68` (`boot/`, `core/`, `mailbox/`, `motion/`, `lib/`, `inc/`) |
| Assembler | `vasmm68k_mot` in Docker via WSL, driven by `scripts/build.ps1` | same |
| Checksum gate (baseline vs `original-firmware-binaries/`) | `7F19` | `4674` |
| Versioning (custom mod) | `M3.11.xx` (max 8 chars) | `M1.52.xx` (max 8 chars) |
| POI ID prefix | `CPU107_` / `MOD_CPU107_` | `CPU118_` / `MOD_CPU118_` |
| Catalog | `build/cpu-107-points-of-interest.{json,yaml,txt}` | `build/cpu-118-points-of-interest.{json,yaml,txt}` & `build/cpu-118_V1.52_default/points_of_interest.*` |
| Cumulative listing | `build/**/cpu-107-cumulative.x68` | `build/**/cpu-118-cumulative.x68` |

## Placement rules

- Comment character is `;`. Every line of the block, including `BEGIN`/`END`, starts with `;`.
- Place the block directly above the label (or first instruction) that `rom_address` names. Blank lines between the block and the label are allowed; code is not.
- `rom_address` is the full 24-bit CPU address in 8 hex digits: `0x0022104A`, not `0x2104A`.
- For mid-routine anchors (no label), place the block directly above the instruction and set `rom_address` from the trailing address comment or cumulative listing.
- Never place a POI in an un-included `.x68` file; check `python tools/pipeline/poi_extractor.py validate` output for `[WARN]... NOT INCLUDEd by src/main.x68`.

## Example (CPU-118, from `src/mailbox/dpram_slave.x68`)

```m68k
; POINT_OF_INTEREST CPU118_MBOX_POLL_PACKET70 BEGIN
; description: "CPU-118 Periodic Mailbox Packet Poll & Intake Handler"
; category: "ipc"
; subsystem: "mailbox"
; rom_address: 0x00221202
; symbol: "Func_Mbox_PollPacket70"
; tags:
;   - "ipc"
;   - "mailbox"
;   - "packet-intake"
; markers:
;   - type: "bookmark"
;     name: "PollPacket70_Entry"
;     note: "Polls odd byte 1(A1) at $00D00201 for command intake"
; END CPU118_MBOX_POLL_PACKET70
```

Both flow (`["a", "b"]`) and block (`- "a"`) YAML lists are supported by `poi_extractor.py`.

## Emulator mapping (Consolidated Dual-CPU)

| Consumer | Purpose | Entry point |
|---|---|---|
| Investigation DSL | Loads both `CPU-107` and `CPU-118` `.json` catalogs (POIs + marker sub-anchors) | `DualCpuSystemState.LoadDefaultPoiCatalogs` / `LoadModPoiCatalogs` (`LoadCpu107PoiBookmarks`, `LoadCpu118PoiBookmarks`, `DualCpuPoiCatalogLoader`) |
| Board runtime log | Passive cycle-throttled POI logging (`16_000_000` cycle cooldown on poll loops) | `Cpu107Board.KnownPointsOfInterest`, `Cpu118Board.KnownPointsOfInterest` |
| Debugger IDE & Headless Host | Source line bi-directional mapping, SHA-256 bookmark re-anchoring, UI Breakpoints panel | `FirmwareSourceMapService`, `BreakpointsPanelViewModel`, `DiagnosticLauncher trace-poi` |

See csharp-diagnostic-dsl.md (`../../poi-guided-emulator-tracing/references/csharp-diagnostic-dsl.md`) for C# usage rules (`R-NO-SYNTHETIC-STATE`, perspective-explicit observables).
