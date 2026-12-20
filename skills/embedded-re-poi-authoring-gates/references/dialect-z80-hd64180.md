# Dialect: Z80 / HD64180 (IF-373)

| Item | Value |
|---|---|
| Clean Tree (Read-Only, 0 Edits) | `firmware-clean/clean-if-373/` |
| Working Tree (Modifiable) | `firmware-mod/if-373/` |
| CPU | Hitachi HD64180 (Z80 superset: `MLT`, `IN0`/`OUT0`, `TST`, internal I/O at `00h-3Fh`) |
| Sources | `src/main.z80` plus `src/**/*.z80`, `*.iz80` (e.g. `src/boot/self_test.z80`) |
| Assembler | `vasmz80_std -Fbin -hd64180` in the `if373-toolchain` Docker image via WSL, driven by `scripts/build.ps1` (run with `pwsh`) |
| Checksum gates | device `5552`, POST `1BC9` |
| Output | `build/IF-373-V3.14-packaged-5552.bin` |
| POI ID prefix | `POI_IF373_` |
| Extractor | `tools/pipeline/poi_extractor.py`, a **separate implementation**; defaults to target `if-373` and scans `.z80` / `.iz80` |
| Catalog | `build/if-373-points-of-interest.{json,yaml,txt}` and `build/if-373_V3.14_default/points_of_interest.*` |
| Cumulative listing | `build/if-373_V3.14_default/if-373-cumulative.z80` |

## Placement rules

- Comment character is `;`.
- `rom_address` is a 16-bit logical address in the form `0x5881` (4 hex digits). If code runs from a banked or MMU-translated region, record the **logical** address the CPU fetches from, and put the physical address in `note`/`description`.
- Markers in this tree use `description` (not `note`) for the human text. Keep that style here.
- Branch markers point at the conditional instruction (`JR cc`, `JP cc`, `DJNZ`, `CALL cc`, `RET cc`). ISR exits are `RETI` / `RETN` / `RET` from the vectored handler.

## Example (verbatim from `src/boot/self_test.z80`)

```z80
; POINT_OF_INTEREST POI_IF373_COLD_BOOT BEGIN
; description: "IF-373 Cold Boot Entry & DIP Switch S3 bit 7 diagnostic branch"
; category: "boot"
; subsystem: "boot"
; symbol: "Boot_ColdEntry"
; rom_address: 0x5881
; markers:
;   - name: "COLD_BOOT_ENTRY"
;     type: "bookmark"
;     description: "Entry point for power-on diagnostic sequence"
; END POI_IF373_COLD_BOOT
Boot_ColdEntry:
LAB_5881:
	LD A,(Reg_IO_DipSwitch)               	; 0x5881
```

## Emulator mapping

There is **no IF-373 C# emulator or diagnostic session** in `emu-v2/` yet. IF-373 POIs are currently consumed only by static analysis and by the CPU-118/CPU-107 investigations that observe IF-373 effects through shared memory (IF-373 common RAM window). A Z80 diagnostic harness is *target* tooling.
