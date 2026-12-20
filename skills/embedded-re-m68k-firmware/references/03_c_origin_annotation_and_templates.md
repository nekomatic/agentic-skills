# 03. C-Origin Firmware Structural Annotation & Templates

## Contents

- [1. Non-Negotiable Invariance Laws](#1-non-negotiable-invariance-laws)
- [2. Recognizing C-Origin, Leaf, ISR & `switch` Patterns](#2-recognizing-c-origin-leaf-isr--switch-patterns)
- [3. Four Required Comment Templates](#3-four-required-comment-templates)
- [4. Annotation Workflow & Verification Gate](#4-annotation-workflow--verification-gate)

## 1. Non-Negotiable Invariance Laws

1. **Authorized trees only**: Edit `.x68` files strictly under
   `firmware-mod/cpu-107-mod/src/` and `firmware-mod/cpu-118-mod/src/`. Never
   edit `firmware-clean/` or `firmware-port/`.
2. **Parenthesized size suffixes**: Always write `(Expr).W` / `(Expr).L` (for
   example `(Vec_BusError).W`, `(LAB_0004+2).W`, `(16).W`). Bare `Symbol.W` is
   prohibited.
3. **Symbolic ROM resolution**: Never hardcode `$002xxxxx` hex literals. Resolve
   via `ROM_BASE_ADDR+<Label>` or `ROM_BASE_ADDR+<OffsetConstant>`.
4. **Anchor + Offset**: Define one base anchor symbol for contiguous structs or
   buffers (`Db_BinInventory_Array`, `Buf_Dpram_MacroQueue`) and index fields
   as `Anchor+Offset`.
5. **Memory naming taxonomy**:
   - `Vec_*`: Exception/interrupt vectors (`$000000`--`$0003FF`).
   - `Ram107_*` / `Ram118_*`: Local work SRAM (`$000400`--`$014FFF` / `$01FFFF`).
   - `Nvram107_*`: CPU-107 battery-backed NVRAM (`$018000`--`$02FFFF`).
   - `Shm107_Dpram_*` / `Shm118_Dpram_*` & `DPRAM_OFF_*`: IC-14 Dual-Port RAM.
   - `Shm107_Rd24_*` / `Shm118_Rd24_*`: RD-24 Barcode Scanner windows.
   - `Mmio107_*` / `Mmio118_*` / `Reg_IO_*`: Backplane/peripheral MMIO.
6. **Comments and equates only** on unflagged paths: never alter opcodes,
   operands, `.S`/`.W` displacements, `DC.*` tables, or `INCLUDE` order.
7. **Check `src/main.x68` inclusion**: Do not edit un-included fragment files
   assuming they assemble.
8. **Reserve `POINT_OF_INTEREST` syntax**: Use `; -----` or `; =====` for
   narrative banners; reserve `; POINT_OF_INTEREST <ID> BEGIN` / `; END <ID>`
   exclusively for catalogued POI blocks.
9. **Prove bit-exactness after every batch**: Run `poi_extractor.py validate`
   and `scripts/build.ps1` (`0x7F19` / `0x4674`).

## 2. Recognizing C-Origin, Leaf, ISR & `switch` Patterns

| Pattern | Signature in `.x68` | Interpretation |
| --- | --- | --- |
| **Compiled C function** | `LINK.W A6,#-N` + `MOVEM.L <regs>,-(SP)` ... `MOVEM.L (SP)+,<regs>` -> `UNLK A6` -> `RTS` | Args at `+8(A6)`+ (2- vs 4-byte ABI); locals `-2(A6)..-N(A6)`; scalar return in `D0` (check caller for `D7` leaf scratch) |
| **Leaf C / helper** | No `LINK A6`; reads `4(A7)`+ or registers (`D0`/`D1`/`A0`/`A1`); exits `RTS` | Document exact register-in / register-out contract |
| **ISR** | Installed in `Vec_Intr_*` (`0x0008..0x015C`); saves `D0-D7/A0-A6`, clears `Reg_Tmp_IISR`, restores, `RTE` | Document vector, `TMP68301` `IMR`/`IISR` bit, HW trigger, context, mutations |
| **Compiled `switch`** | `CMPI.W`/`SUBI.W` + `BHI`/`BLS` default check, `ADD.W Dn,Dn`, `MOVE.W Table(PC,Dn.W),Dn` -> `JMP (PC,Dn.W)` or `JSR (A0)` | Document discriminator, every `case`, and target label |

## 3. Four Required Comment Templates

1. **Executive / Main-Loop Banner** (`; =====`): subsystem, ROM range, entry,
   high-level numbered init/loop steps.
2. **ISR Header Block** (`; -----`): `ISR`, `Vector`, `ROM Addr`, `HW Trigger`
   (including `Reg_Tmp_IISR` clear mask), `Context`, `Mutations`.
3. **Reconstructed C Function Header** (`; -----`): `Function`, `Inferred C`
   (with frame bytes), `Devices`, `Protocol`, `Returns`.
4. **Significant Conditional Branches (`Bcc` / `DBcc`)**: Explain *why* each
   branch is taken in domain terms, noting raw displacement (for example
   `916(A1)`) AND effective address (`$00D00594` = DPRAM `+0x0594`).

## 4. Annotation Workflow & Verification Gate

1. **Trace first, comment second**: Ground every explanation in observed POI
   traces or `SnapshotDiff` results -- never guess from mnemonics alone.
2. Keep pure `;` comments only (zero byte delta in `vasmm68k_mot`).
3. Verify:

```powershell
python tools/pipeline/poi_extractor.py validate
pwsh -File scripts/build.ps1
```

Require `[VALIDATION PASSED]`, `BIJECTIVE PACKAGING PROVEN: 100.000%
BIT-FOR-BIT IDENTICAL!`, `FC: no differences encountered`, `7F19` / `4674`.
