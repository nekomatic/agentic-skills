---
name: embedded-re-m68k-firmware
description: >-
  Reverse-engineer, annotate, verify, and map Motorola 68000 / Toshiba TMP68301
  dual-CPU firmware images using IRA, VASM, angr CFGFast, m68k-tools, C-origin
  structural annotations, 5-tier partial binary parity, asymmetric dual-CPU
  memory cartography, and TMP68301 HAL/IPC specs. USE FOR: bit-exact IRA/VASM
  round-trips, flat-ROM CFGFast inventory, m68k-format/lint/parse workflows,
  LINK A6/ISR/switch annotation templates, Tier 1-5 ROM parity ledgers,
  CPU-107/CPU-118 shared-window cartography (IC-14/RD-24/DP-178/IF-401/CK-39),
  and TMP68301 UART/timer/IRQ/UDS-LDS HAL contracts. DO NOT USE FOR: clean-room
  or dirty-room quarantine pipelines, POI hypothesis loops, or non-M68k targets.
license: MIT
compatibility: "Motorola 68000 / Toshiba TMP68301 firmware analysis (IRA 2.09, VASM 2.0f, angr, m68k-tools, uv, npx); static-first guidance"
metadata:
  style: tech
  domain: embedded-re-m68k-firmware
---

# M68000 & TMP68301 Dual-CPU Firmware Engineering

This collective skill consolidates the M68000 disassembly/verification
toolchain, C-origin structural annotation laws, 5-tier partial binary parity
methodology, dual-CPU multi-perspective memory cartography, and Toshiba
TMP68301 HAL/IPC specification standards.

## Read-Only & Bit-Exactness Boundary

- **Authorized firmware trees only**: Edit modular `.x68` sources strictly in
  `firmware-mod/cpu-107-mod/src/` and `firmware-mod/cpu-118-mod/src/`.
  `firmware-clean/` is **strictly read-only** (zero edits or comments);
  `firmware-port/` is **strictly read-only for agents** (user-only edits; stage
  compile checks in `.temp/`).
- **100.000% bit-exact Step 1 default build**: Every annotation or equate edit
  must preserve byte-for-byte parity (`fc.exe /b` -> `FC: no differences
  encountered`; checksums `0x7F19` for `CPU-107` v3.11 and `0x4674` for
  `CPU-118` v1.52) against `original-firmware-binaries/`.
- **Always use `vasmm68k_mot -Fbin -no-opt`**: Never drop `-no-opt`; branch
  sizing optimizations break round-trip byte invariance.
- **No hardcoded `$002xxxxx` ROM hex**: Resolve all ROM addresses via
  `ROM_BASE_ADDR+<Label>` or `ROM_BASE_ADDR+<OffsetConstant>`, and parenthesize
  absolute size suffixes (`(Expr).W` / `(Expr).L`).

## How to Use This Skill

1. Pick the task category from the **Capability Index** below and read only
   that reference file.
2. When writing `.x68` annotations or memory maps, follow the minimal shapes in
   [examples/README.md](examples/README.md).
3. Before closing any firmware edit batch, walk the **Pre-Flight Checklist**.

## Mental Model (6 Invariants You Must Hold)

1. **IRA + VASM `-no-opt` proves lossless round-trip.** Disassemble flat ROMs
   with `ira -BINARY -M68000 -A`, reassemble with `vasmm68k_mot -Fbin -no-opt
   -spaces`, and gate every edit with `fc.exe /b`.
2. **Anchor + Offset stops equate sprawl.** Name contiguous structs and buffers
   with a single base anchor symbol (`Db_BinInventory_Array`,
   `Buf_Dpram_MacroQueue`) and reference fields via `Anchor+Offset`.
3. **CPU-107 and CPU-118 mirror addresses asymmetrically.** `0x00C00000` is
   **DP-178** on `CPU-107` and **IF-401** on `CPU-118`; `0x00B00000` is
   **IC-14 DPRAM** on `CPU-107` and **RD-24** on `CPU-118`. Never assume a raw
   hex address means the same chip across CPUs.
4. **DPRAM mailbox pointer shifts by `+0x0200`.** On `CPU-118`,
   `Ptr_Dpram_Mailbox` (`0x00010052`) holds `0x00D00200`, so `516(A1)` resolves
   to DPRAM offset `0x0404`, not `0x0204`.
5. **Functional parity != byte equality for C ports.** Compiled C99 differs in
   register allocation and frame layout; classify spans strictly with the
   **5-tier taxonomy** (Tier 1 exact offset through Tier 5 unmatched) and
   minimum contiguous thresholds (`>= 12` bytes `.rodata`, `>= 4` instructions).
6. **Hardware byte-lane striding (`UDS`/`LDS`) and `TAS` ordering matter.**
   Document whether shared RAM fields occupy contiguous bytes or even/odd lanes
   only, and capture exact chronological mailbox write-barrier sequences.

## Capability Index

- [01_ira_vasm_and_roundtrip.md](references/01_ira_vasm_and_roundtrip.md):
  IRA 2.09 offset-annotated disassembly, `disasm.py` partitions (Vectors,
  Code, Data, Padding), VASM 2.0f `-Fbin -no-opt -spaces`, and `fc.exe /b`
  byte-invariance gate.
- [02_angr_cfgfast_and_m68k_tools.md](references/02_angr_cfgfast_and_m68k_tools.md):
  Flat-ROM `angr` `CFGFast` loading, function-inventory extraction, indirect
  jump-table recovery, and `m68k-format`, `m68k-lint`, and `m68k-parser`
  Docker/`npx` workflows (incl. `.m68k-format.json`).
- [03_c_origin_annotation_and_templates.md](references/03_c_origin_annotation_and_templates.md):
  9 non-negotiable `.x68` invariance laws, memory naming taxonomy (`Vec_*`,
  `Ram107_*`/`Ram118_*`, `Nvram107_*`, `Shm107_*`/`Shm118_*`, `Mmio*`),
  compiled-C / leaf / ISR / `switch` signatures, all 4 required comment
  templates, and verification gate.
- [04_partial_binary_parity_taxonomy.md](references/04_partial_binary_parity_taxonomy.md):
  Source governance, 5-tier alignment taxonomy (`TIER_1_EXACT_OFFSET` through
  `TIER_5_UNMATCHED`), symbol-first anchoring, min span thresholds, intra-ROM
  relocation normalization, and standard parity report spec.
- [05_dual_cpu_memory_cartography.md](references/05_dual_cpu_memory_cartography.md):
  3 memory perspectives (`Cpu107AddressSpace`, `Cpu118AddressSpace`,
  `SharedDeviceRelative`), asymmetric shared-window table, Category A/B/C gap
  triage, `.x68` pointer-shift math (`+0x0200` mailbox, DP-178 init vs. runtime,
  `UDS`/`LDS` stride), single-definition `*Address` vs. `*Offset` promotion,
  and verification gates.
- [06_tmp68301_hal_and_ipc.md](references/06_tmp68301_hal_and_ipc.md):
  Boot-time address decoder & chip selects, on-chip peripherals (3 UARTs, 3
  16-bit timers, 16-bit parallel, IRQ controller), multi-CPU byte-lane
  striding/endianness/atomicity (`TAS`), DIP switch matrix, and required HAL
  & IPC specification tables.

## Bundled Worked Examples

- Example index: [examples/README.md](examples/README.md)
  - `examples/m68k_hal_contract/tmp68301_hal_map_spec.md`: Minimal template
    combining TMP68301 chip-select map, MMIO side effects, strided mailbox
    layout, and DIP switch matrix.
  - `examples/m68k_hal_contract/c_origin_template.x68`: Minimal `.x68` snippet
    illustrating parenthesized `(Expr).W`/`.L`, `ROM_BASE_ADDR+` resolution,
    ISR header, and compiled-C prologue header.

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Edits restricted to `firmware-mod/cpu-107-mod/src/` or
  `firmware-mod/cpu-118-mod/src/` (zero edits to `firmware-clean/` or
  `firmware-port/`).
- [ ] All symbolic short/long expressions parenthesized as `(Expr).W` /
  `(Expr).L`; zero hardcoded `$002xxxxx` ROM addresses.
- [ ] Contiguous structs/buffers use single base anchor + offset; naming
  taxonomy (`Vec_*`, `Ram107_*`, `Nvram107_*`, `Shm*`, `Mmio*`) followed.
- [ ] Shared-bus claims specify CPU perspective and account for asymmetric
  windows, `+0x0200` mailbox shift, and `UDS`/`LDS` byte-lane striding.
- [ ] Edited files are included by `src/main.x68` and use `; -----` banners
  (never accidental `POINT_OF_INTEREST` syntax).
- [ ] `poi_extractor.py validate` passes (`[VALIDATION PASSED]`).
- [ ] `vasmm68k_mot -Fbin -no-opt` / `scripts/build.ps1` produces
  `100.000% BIT-FOR-BIT IDENTICAL` output (`0x7F19` / `0x4674`).
- [ ] Any C# cartography promotion preserves `git diff -- "*.xaml" "*.xaml.cs"`
  empty.

## Asymmetric Shared-Window Quick Reference

Always cross-check CPU perspective before interpreting any shared-bus address:

| Physical Device | `CPU-107` Window | `CPU-118` Window | Watch-Out |
| --- | --- | --- | --- |
| `IC-14` DPRAM (`4 KB`) | `0x00B00000..0x00B00FFF` | `0x00D00000..0x00D03FFF` | `CPU-118` mailbox ptr shifts `+0x0200` |
| `RD-24` Barcode | `0x00A1C000..0x00A1FFFF` | `0x00B00000..0x00B00FFF` | Shares `0x00B00062` with CPU-107 DPRAM |
| `DP-178` Front Panel | `0x00C00000..0x00C03FFF` | Not present | `0x00C00062` init vs. `0x00C00200` run |
| `IF-401` Actuators | Not present | `0x00C00000..0x00C01FFF` | Collides numerically with `DP-178` |
| `CK-39` Genlock/Comms | `0x00D00000..0x00D0FFFF` | Not present | Collides numerically with `IC-14` |

## Common Task Workflows

1. **Disassemble and verify baseline**: Follow `01` (`ira -BINARY -M68000 -A`,
   `vasmm68k_mot -Fbin -no-opt -spaces`, `fc.exe /b`).
2. **Recover function inventory and jump tables**: Use `02` (`angr` `CFGFast` +
   `m68k-format` / `m68k-lint` / `m68k-parser` via Docker or `npx`).
3. **Annotate C-origin routines and ISRs**: Apply templates in `03` with
   parenthesized `(Expr).W`/`.L` and `ROM_BASE_ADDR+` resolution.
4. **Promote memory slices or measure C-port parity**: Use `05` for
   cartography promotion, `06` for TMP68301 HAL tables, and `04` for Tier 1--5
   parity reports.

## Conventions Used Across This Skill

- **UDS / LDS**: Upper/Lower Data Strobe selecting even or odd byte lanes on a
  16-bit Big-Endian M68000 bus.
- **HAL / IPC**: Hardware Abstraction Layer / Inter-Processor Communication.
- **POI**: Machine-readable `POINT_OF_INTEREST` anchor catalogued inside
  `firmware-mod/`.
