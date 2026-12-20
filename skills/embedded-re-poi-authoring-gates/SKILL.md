---
name: embedded-re-poi-authoring-gates
description: >-
  Firmware POI navigation and drift-check script validation. USE FOR: tasks
  requiring Firmware POI navigation and drift-check script validation. DO NOT USE
  FOR: unrelated stacks or general runtime execution outside this domain.
license: "MIT"
compatibility: "Stack-agnostic / multi-platform"
allowed-tools: "read_file, write_file, edit_file, run_command"
metadata:
  scope: "embedded-re"
  source: "migrated-other"
  style: gates
---

# POI Firmware Navigation and Authoring (Producer Skill)

This skill **produces** and **maintains** POI anchors in `firmware-mod/` (and reads POI catalogs from read-only `firmware-port/`). The investigation workflow that **consumes** them (hypotheses, nested loops, `DualCpuDiagnosticSession`, `SnapshotDiffEngine`) lives in poi-guided-emulator-tracing (`../poi-guided-emulator-tracing/SKILL.md`).

## Firmware trees (Three-Track Governance)

All paths are relative to `emulator/`, with centralized factory EPROM ground truth in `original-firmware-binaries/`.

### Ground Truth & Track 1: Reference Factory Firmware (`firmware-clean/`) -- Strictly Read-Only (0 POIs)
- **`original-firmware-binaries/`**: Centralized read-only factory EPROM binaries (`cpu-107-3.11-7F19-normal.bin`, `cpu-118-1.52-4674-normal.bin`, `if-373-3.14-5552-normal.bin`).
- **`firmware-clean/cpu-107-clean/`, `firmware-clean/cpu-118-clean/`, `firmware-clean/clean-if-373/`**: **Strictly read-only reference** (0 POIs; ZERO edits, comments, or POI additions permitted). Second only to `original-firmware-binaries/`. Before referencing `firmware-clean/`, always run the 2-step clean pre-verification gate (stage a copy in `.temp/`, build, and confirm 100.000% bit-exact match + SHA-256 against `original-firmware-binaries/`).

### Track 2: Working Assembly Copy (`firmware-mod/`) -- Primary POI & Feature-Flagged Track
| Tree | Board / CPU | Sources | POI ID prefix | Verification gate | Dialect reference |
|---|---|---|---|---|---|
| `firmware-mod/cpu-107-mod/` | Master system controller, m68k (`TMP68301`) | `src/main.x68` + `src/**/*.x68` | `CPU107_` / `MOD_CPU107_` | Step 1: `7F19` bit-exact default vs `original-firmware-binaries/`; Step 2: `M3.11.xx` emu-verified | [dialect-m68k.md](references/dialect-m68k.md) |
| `firmware-mod/cpu-118-mod/` | Mechanism controller, m68k (`TMP68301`) | `src/main.x68` + `src/**/*.x68` | `CPU118_` / `MOD_CPU118_` | Step 1: `4674` bit-exact default vs `original-firmware-binaries/`; Step 2: `M1.52.xx` emu-verified | [dialect-m68k.md](references/dialect-m68k.md) |
| `firmware-mod/if-373/` | Interface board, Hitachi HD64180 (Z80 superset) | `src/main.z80` + `src/**/*.{z80,iz80}` | `POI_IF373_` | device `5552`, POST `1BC9` vs `original-firmware-binaries/` | [dialect-z80-hd64180.md](references/dialect-z80-hd64180.md) |

### Track 3: C-Ported Firmware Track (`firmware-port/`) -- Strictly Read-Only for Agents (User-Only Edits)
| Tree | Board / CPU | Sources | POI ID prefix | Verification gate | Dialect reference |
|---|---|---|---|---|---|
| `firmware-port/cpu-107-port/` | Master controller ported to C/C99 | `src/c/*.c`, `include/*.h`, `src/asm/*.x68` | `CPU107_` | Agent read-only: staged build in `.temp/` compiles cleanly + 3-level soundness audit; `c_poi_extractor.py validate` & DWARF map | [dialect-c.md](references/dialect-c.md) |
| `firmware-port/cpu-118-port/` | Mechanism controller ported to C/C99 | `src/c/*.c`, `include/*.h`, `src/asm/*.x68` | `CPU118_` | Agent read-only: staged build in `.temp/` compiles cleanly + 3-level soundness audit; `c_poi_extractor.py validate` & DWARF map | [dialect-c.md](references/dialect-c.md) |

The `firmware-mod/` sources and their POI blocks (correlated read-only with `firmware-port/` when needed) are the authoritative anchors for investigation, debugging, source mapping, and emulator alignment.

## Core rules

1. **Zero edits in `firmware-clean/` or `firmware-port/`.** Never modify, annotate, or add POI blocks in `firmware-clean/` (strictly read-only, 0 POIs) or `firmware-port/` (user-only edits; agent read-only). Author all assembly POIs exclusively in `firmware-mod/`.
2. **Mandatory Two-Step Verification on `firmware-mod/`.** When editing `firmware-mod/` (`cpu-107-mod/`, `cpu-118-mod/`), functional changes MUST be gated behind conditional assembly (`IF CONFIG_ENABLE_<FEATURE>` / `ENDC`) driven by `config/*.json`, and default builds (`config/default.json`) MUST retain a 100.000% bit-exact match (0 byte difference) against `original-firmware-binaries/` before custom feature builds (`M3.11.xx` / `M1.52.xx`) are assembled and tested in the emulator.
3. **Deterministic tooling.** Run `python tools/pipeline/poi_extractor.py` from inside `firmware-mod/cpu-107-mod/`, `firmware-mod/cpu-118-mod/`, or `firmware-mod/if-373/`. Each tree defaults to its own target.
4. **Include-graph awareness.** Always verify whether a source file is recursively `INCLUDE`d / `.include`d by `src/main.x68` / `src/main.z80`. Un-included scratch/legacy files are flagged with `[WARN]` by `validate`; do **not** author new active POIs in dead un-included files.
5. **Firmware is the source of truth.** Never modify default factory logic in `firmware-mod/` (`config/default.json` path) or alter `firmware-clean/` to suit the emulator.
6. **IDs are stable.** Never rename an existing POI `id` or marker `name` as a side task. See [POI ID contract](#poi-id-contract).
7. **Transient data confinement.** Logs, drift CSVs, staged verification copies, and scratch reports go only to `emulator/.temp/`.

## Tool commands

Run from inside `firmware-mod/<target>-mod/` (or `firmware-mod/if-373/`):

```bash
python tools/pipeline/poi_extractor.py list [--category <cat>] [--subsystem <sub>] [--tag <tag>] [--json]
python tools/pipeline/poi_extractor.py show <POI_ID_or_Marker> [--json]
python tools/pipeline/poi_extractor.py query [--search <term>] [--address 0x<HEX>] [--tag <tag>] [--category <cat>] [--subsystem <sub>] [--json]
python tools/pipeline/poi_extractor.py context <POI_ID> [--lines 30]
python tools/pipeline/poi_extractor.py discover [--routine <symbol>] [--category isr|shared_mem|branch|all] [--all]
python tools/pipeline/poi_extractor.py validate
python tools/pipeline/poi_extractor.py extract [--build-dir <dir>]
```

(`query`, `list`, `show`, `context`, `validate`, `discover`, and `extract` accept `--target <target>` or positional `<target>` when overriding the tree default.)

Catalogs (regenerate with `extract`, never hand-edit): `build/<target>-points-of-interest.{json,yaml,txt}` and `build/<target>_<ver>_default/points_of_interest.*`.

## POI block schema (ISA-agnostic)

Place the block immediately before the target label or instruction using `;`:

```text
; POINT_OF_INTEREST <POI_ID> BEGIN
; description: "<what happens at this code point>"            # required
; category: "<boot | scheduler | dispatch | interrupt | ipc | ui | motion | diagnostics>"   # required
; subsystem: "<boot | core | commands | dpram | mailbox | panel | nvram | kinematics>"     # required
; rom_address: 0x002164B4                                       # hex, 0x-prefixed
; symbol: "Util_Sub_2164B4"
; tags: ["dp178", "handshake", "display"]
; markers:
;   - type: "bookmark"                                          # required per marker
;     name: "dp178_display_update_entry"                        # required per marker
;     timing: "before_instruction"
;     capture: ["A0", "A2", "D0", "Cpu107Mem16(0x00C00062)"]
;     note: "Entry to DP-178 display update handshake routine"
;   - type: "branch_decision"
;     name: "dp178_ready_wait_branch"
;     branch_pc: 0x00216170
;     target_pc: 0x00216154
;     note: "BNE.S waiting for DP-178 display handshake ready flag"
; END <POI_ID>
```

Valid marker types (1:1 with `poi_extractor.py` `VALID_MARKER_TYPES`): `bookmark`, `breakpoint`, `branch_decision`, `isr_entry`, `isr_exit`, `memory_watch`. Field semantics and `capture` conventions live in [marker-semantics.md](references/marker-semantics.md).

## POI ID contract & dual-CPU C# consumption

- The **POI `id` is the canonical key** for an address; a marker `name` is an optional sub-anchor registered at its explicit `rom_address` or `branch_pc` via `DualCpuPoiCatalogLoader`.
- `DualCpuSystemState.LoadDefaultPoiCatalogs` (and `LoadCpu107PoiBookmarks` / `LoadCpu118PoiBookmarks`) plus `FirmwareSourceMapService` and `BreakpointsPanelViewModel` in `FlexicartEmu.V2.Debugger` consume `firmware-mod/cpu-1xx-mod/build/<target>-points-of-interest.json` directly.
- Any C# breakpoint name, test alias, or `Cpu107Board` / `Cpu118Board.KnownPointsOfInterest` key for an address covered by a POI **must** match the catalog `id` or marker `name`. Never invent new aliases or put raw hex addresses into C# tests.
- Before adding an address in C#, run `poi_extractor.py query --address 0x<HEX>` inside `firmware-mod/<target>-mod/`. If no POI exists, author one in `firmware-mod/` first.

## Authoring workflow

1. Locate the active `src/main.*`-included file in `firmware-mod/<target>-mod/` via `query`, `discover`, or `src/` inspection.
2. Confirm the exact `rom_address` from the trailing instruction comment or cumulative build listing.
3. Write the POI block in `firmware-mod/` using the schema above and the dialect guide (`dialect-m68k.md` / `dialect-z80-hd64180.md`).
4. Run `python tools/pipeline/poi_extractor.py validate` and confirm `[VALIDATION PASSED]` with zero unexpected `[WARN]` include-graph issues.
5. Run `python tools/pipeline/poi_extractor.py extract` to refresh `.json`/`.yaml`/`.txt` catalogs.
6. Run the Step 1 bit-exact default build gate (`scripts/build.ps1`), then run [poi-drift-check.ps1](scripts/poi-drift-check.ps1) if any C# `KnownPointsOfInterest` or breakpoint changed.

## Validation, build, and drift audit gates

1. **Metadata & provenance gate**: `python tools/pipeline/poi_extractor.py validate` must print `[VALIDATION PASSED]` (no duplicate IDs/markers, valid marker types, valid `0x` hex addresses on `rom_address`, `branch_pc`, `target_pc`).
2. **Bit-exact build gate**: Run `pwsh -File scripts/build.ps1` inside `firmware-mod/<target>-mod/` (m68k trees) or `pwsh scripts/build.ps1` (IF-373). Required output:
 - `BIJECTIVE PACKAGING PROVEN: 100.000% BIT-FOR-BIT IDENTICAL!` (against `original-firmware-binaries/`)
 - `FC: no differences encountered`
 - Exact baseline checksum (`7F19`, `4674`, or `5552` / POST `1BC9`).
3. **Board & Debugger drift gate**: Run `pwsh scripts/poi-drift-check.ps1 -Target cpu-107` and `-Target cpu-118` from the project root (defaults to `firmware-mod`) to catch `ALIAS`, `ID_DRIFT`, or `NO_POI` items in `Cpu107Board.KnownPointsOfInterest`, `Cpu118Board.KnownPointsOfInterest`, and `emu-v2/`.
4. **Fail-closed**: A missing toolchain or failed gate blocks progress; stop and report rather than skipping.

## Hand-off contract with investigation

| Direction | Payload |
|---|---|
| Investigation -> Authoring (**D-OBS**) | Marker `type`, target `rom_address`/`branch_pc`, target tree (`cpu-107-mod`/`cpu-118-mod`/`if-373`), observable description, iteration record path |
| Authoring -> Investigation | `poi_id`, marker `name`, `rom_address`/`branch_pc`, `capture` list, `validate` + `scripts/build.ps1` checksum proof |

## References

- [marker-semantics.md](references/marker-semantics.md): marker types, fields, timing, perspective-safe `capture` syntax, naming conventions
- [dialect-m68k.md](references/dialect-m68k.md): `CPU-107` / `CPU-118` specifics & dual-CPU C# catalog loading
- [dialect-c.md](references/dialect-c.md): Read-only C-ported firmware (`firmware-port/cpu-107-port/`, `firmware-port/cpu-118-port/`) POI lookup and zero-byte macro reference
- [dialect-z80-hd64180.md](references/dialect-z80-hd64180.md): `IF-373` specifics
- [catalog-and-drift.md](references/catalog-and-drift.md): catalog layout, address lookup, C# `KnownPointsOfInterest` drift check, known drift baseline
- [scripts/poi-drift-check.ps1](scripts/poi-drift-check.ps1): read-only C# vs POI catalog drift auditor
