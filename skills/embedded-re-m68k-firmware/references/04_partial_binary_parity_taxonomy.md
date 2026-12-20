# 04. Partial Binary Parity & Constant ROM Offset Reporting

## Contents

- [1. Core Principles & Source Governance](#1-core-principles--source-governance)
- [2. Five-Tier Alignment Taxonomy](#2-five-tier-alignment-taxonomy)
- [3. Thresholds & False-Positive Prevention](#3-thresholds--false-positive-prevention)
- [4. Standard Report Specification](#4-standard-report-specification)

## 1. Core Principles & Source Governance

- **Functional equivalence != byte equality**: Compiling C99 with
  `m68k-linux-gnu-gcc` produces valid M68000 code differing in register
  allocation, stack frames, and instruction selection. Expect 100% byte match
  only for preserved assembly stubs, identical ROM tables, and byte-replicated
  algorithms.
- **Strict source governance**: Source reference binaries and symbols from
  `firmware-mod/cpu-107-mod/` (`cpu-107_V3.11_default/`) and
  `firmware-mod/cpu-118-mod/` (`cpu-118_V1.52_default/`). Do not consult
  `firmware-clean/` for parity; `firmware-port/` is read-only for agents
  (stage compile checks in `.temp/`).
- Use workspace-relative paths scoped to `emulator/` with zero hardcoded drive
  letters.

## 2. Five-Tier Alignment Taxonomy

| Tier | Name | Criteria | Verification Standard |
| --- | --- | --- | --- |
| **Tier 1** | `TIER_1_EXACT_OFFSET` | Contiguous code or `.rodata` 100% byte-identical at constant `delta = addr_c_port - addr_mod_fw` | 100% raw byte match at constant `delta` |
| **Tier 2** | `TIER_2_RELOC_EXACT_OFFSET` | Opcodes, regs, immediates, and RAM/NVRAM/DPRAM/MMIO identical; differs only in relocated intra-ROM targets (`0x0020xxxx` vs `0x0024xxxx`) | Disassembly opcode match after target normalization |
| **Tier 3** | `TIER_3_COMPILER_VARIANT` | Identical domain logic with different valid GCC codegen | Host unit tests / emulator co-verification |
| **Tier 4** | `TIER_4_SCAFFOLD_OR_DIVERGENT` | Structural/behavioral scaffold returning synthetic or partial values | Documented scaffold tracked for refinement |
| **Tier 5** | `TIER_5_UNMATCHED` | Unmapped reference asm/data or C runtime helpers (`libgcc`, trampolines) | Unmapped inventory |

## 3. Thresholds & False-Positive Prevention

1. **Symbol-first anchoring**: Match primarily via verified `@origin` annotations
   linking C functions to canonical `firmware-mod` labels and ROM ranges.
2. **Minimum contiguous span thresholds**:
   - Unanchored `.rodata` tables/strings: `>= 12` contiguous bytes.
   - Unanchored instruction sequences: `>= 4` instructions (`>= 8` bytes).
   (Blocks trivial `LINK A6,#0`, `UNLK A6; RTS`, and `0xFFFF` padding.)
3. **Intra-ROM relocation normalization**: Normalize absolute targets ONLY if
   both fall inside their respective ROM windows (`0x00200000..0x0023FFFF` vs
   `0x00240000..0x003BFFFF`) AND resolve to matching peer symbols in ELF/LST.

## 4. Standard Report Specification

Include: (1) Executive Alignment Scorecard (bytes/instructions/routines across
Tiers 1--5, split code vs. `.rodata`), (2) ASCII ROM Coverage Map
(`0x00200000..0x0023FFFF`), (3) Per-Subsystem Breakdown (`boot`, `core`,
`comms`, `dispatch`, `commands`, `panel`, `dpram`, `nvram`, `monitor`, `lib`,
`data`), (4) Aligned Spans Ledger (Tier 1 & 2 with `delta` and byte length),
and (5) Compiler Variants & Divergence Ledger (Tier 3 & 4).
