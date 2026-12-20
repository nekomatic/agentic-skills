# 05. Dual-CPU Multi-Perspective Memory Cartography

## Contents

- [1. Perspectives & Canonical Files](#1-perspectives--canonical-files)
- [2. Asymmetric Shared Windows](#2-asymmetric-shared-windows)
- [3. Gap Classification (`Category A/B/C`)](#3-gap-classification-category-abc)
- [4. Pointer-Arithmetic Shifts & Byte-Lane Stride](#4-pointer-arithmetic-shifts--byte-lane-stride)
- [5. Single-Definition Promotion & Verification Gates](#5-single-definition-promotion--verification-gates)

## 1. Perspectives & Canonical Files

| Perspective (`EmulatorMemoryPerspective`) | Purpose | C# File (`FlexicartEmu.V2.Contracts`) | `.x68` Equates (`firmware-mod/`) |
| --- | --- | --- | --- |
| `Cpu107AddressSpace` | `CPU-107` 24-bit view | `Memory/MemoryMapCPU107.cs` | `src/inc/ram.x68`, `board_io.x68` |
| `Cpu118AddressSpace` | `CPU-118` 24-bit view | `Memory/MemoryMapCPU118.cs` | `src/inc/ram.x68`, `board_io.x68` |
| `SharedDeviceRelative` | Physical backing blocks (`IC-14`, `CommonRam`, `IF-401`, `RD-24`, `DP-178`, `CK-39`) | `Memory/MemoryMapShared.cs` | `src/inc/dpram.x68` |

## 2. Asymmetric Shared Windows

| Physical Device | `CPU-107` Window | `CPU-118` Window | `MemoryMapShared` Backing |
| --- | --- | --- | --- |
| `IC-14` DPRAM (`4 KB`) | `0x00B00000..0x00B00FFF` (`/CS3`) | `0x00D00000..0x00D03FFF` (`/CS2`) | `Dpram` (`0x0000..0x0FFF`, IRQ `0x0FFE`/`0x0FFF`) |
| `RD-24` Barcode Scanner | `0x00A1C000..0x00A1FFFF` (CS3 slot) | `0x00B00000..0x00B00FFF` (`/CS3`) | `Barcode` & `CommonRam.Cs3Peripherals` |
| `DP-178` Front Panel | `0x00C00000..0x00C03FFF` (`0x00C00062` init / `0x00C00200` runtime) | Not present (`0x00C00000` is IF-401) | `Dp178FrontPanel` |
| `IF-401` Actuators & 8254 CTC | Not present (`0x00C00000` is DP-178) | `0x00C00000..0x00C01FFF` (`/CS4`) | `Actuators` |
| `CK-39` Genlock & VTR/Host Comms | `0x00D00000..0x00D0FFFF` | Not present (`0x00D00000` is DPRAM) | `Ck39AndComm` |

## 3. Gap Classification (`Category A/B/C`)

| Category | Meaning | Action |
| --- | --- | --- |
| **Category A** (`UndescribedBackingGap`) | Mutated bytes in backed SRAM/NVRAM/DPRAM between existing leaves | Inspect referencing code; promote named slice or document scratch/stack |
| **Category B** (`UnmappedUpperSram256K`) | Mutated bytes above mapped physical chip | Check TMP68301 `/CS1` mask (`AMAR1`) and RAM test bounds |
| **Category C** (`UnmappedBusHole`) | Active bytes in unmapped bus hole | Cross-check manual map + `AsyncSharedBusBridgeDevice` + `MemoryService` |
| `UnmappedBusAccessRecord` | Live read/write hit unmapped address at `ProgramCounter` | Run `poi_extractor.py query --address 0x<PC>`; classify missing window (`D-MAP`) vs. misrouting (`D-EMU`) |

## 4. Pointer-Arithmetic Shifts & Byte-Lane Stride

1. **DPRAM mailbox `+0x0200` shift (`CPU-118`)**: `Ptr_Dpram_Mailbox`
   (`0x00010052`) holds `0x00D00200`, NOT `0x00D00000`. Displacements off `A1`
   add to `0x0200`: `516(A1)` -> `0x0404`, `530(A1)` -> `0x0412`, `915(A1)` ->
   `0x0593`, `918(A1)` -> `0x0596`, `950(A1)` -> `0x05B6`, `1045(A1)` -> `0x0615`.
2. **DP-178 init vs. runtime (`CPU-107`)**: Cold-boot probe hits `0x00C00062` /
   `0x00C000E2`; steady-state display updates hit `0x00C00200..0x00C0028F`.
3. **Global base registers (`A5`/`A4`)**: Trace `An` back to its loader before
   sizing `MemorySliceDescriptor.Length`.
4. **Hardware byte-lane stride**: 8-bit latches on a 16-bit bus sit at odd or
   even addresses (`UDS`/`LDS`); record exact width and stride.

## 5. Single-Definition Promotion & Verification Gates

- Define canonical `*Offset` (`int`) and `*Length` (`int`) in
  `MemoryMapShared.<Device>.Offsets`; project into `MemoryMapCPU107`/
  `MemoryMapCPU118` via `BaseAddress + (ulong)Offset` (never duplicate raw hex).
- Use `*Address` (`ulong`) for bus routing/hooks/breakpoints; use `*Offset`
  (`int`) for `MemoryBlock`/`MemorySliceDescriptor` spans.
- Sync matching `EQU` definitions in `firmware-mod/` `src/inc/*.x68` and verify
  100.000% bit-exact build (`0x7F19` / `0x4674`).
- Run `CPU107.Architecture.Tests`, `CPU118.Architecture.Tests`, and
  `Debugger.Tests`, confirm gap disappearance, and verify
  `git diff -- "*.xaml" "*.xaml.cs"` is empty.
