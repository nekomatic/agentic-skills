# 01. IRA Disassembly, VASM Assembly & Round-Trip Verification

## Contents

- [1. Toolchain Overview](#1-toolchain-overview)
- [2. IRA 2.09 Offset-Annotated Stream Disassembly](#2-ira-209-offset-annotated-stream-disassembly)
- [3. VASM 2.0f Byte-Exact Assembly](#3-vasm-20f-byte-exact-assembly)
- [4. Byte-Invariance Round-Trip Gate](#4-byte-invariance-round-trip-gate)

## 1. Toolchain Overview

| Tool | Primary Purpose | Environment | Invocation |
| --- | --- | --- | --- |
| **IRA 2.09** | Reassemblable M68000 offset-annotated disassembly | Docker | `ira -BINARY -M68000 -A <in.bin> <out.asm>` |
| **VASM 2.0f** | Bit-exact Motorola assembly verification | Docker | `vasmm68k_mot -Fbin -no-opt -spaces -o <out.bin> <in.asm>` |
| **angr (CFGFast)** | Static CFG, bounds, jump tables, call graph | Docker / Host `uv` | `uv run python tools/pipeline/cfg_fast.py` |
| **m68k-format** | Canonical column alignment | Docker / Host `npx` | `npx --yes m68k-formatter --write <file.asm>` |
| **m68k-lint** | Static lint, dead code, cycle timings | Docker / Host `npx` | `npx --yes m68k-lint --cpu mc68000 <src/>` |
| **m68k-parser** | M68K JSON AST generation | Docker / Host `npx` | `npx --yes m68k-parser <file.asm>` |

## 2. IRA 2.09 Offset-Annotated Stream Disassembly

To avoid config-file pointer loops on flat ROM binaries, run IRA in annotated
stream mode:

```bash
ira -BINARY -M68000 -A <native.bin> <output.asm>
```

- `-BINARY`: Raw binary without AmigaDOS hunk headers.
- `-M68000`: Standard 68000 ISA.
- `-A`: Emit address and machine-code annotations in column comments.

Post-processing (`disasm.py`) partitions output into four categories:

1. **Vectors**: First 1024 bytes (`$0000`--`$03FF`).
2. **Code**: Recursive-descent blocks reached from seed entry points.
3. **Data**: Tables, strings, and jump offsets.
4. **Padding**: Contiguous `$00` or `$FF` filler.

## 3. VASM 2.0f Byte-Exact Assembly

```bash
vasmm68k_mot -Fbin -no-opt -spaces -o <rebuilt.bin> <entry.asm>
```

- `-Fbin`: Emit raw flat binary.
- `-no-opt`: **Critical** -- disables branch-sizing optimizations (`BSR.W` vs.
  `BSR.S`) to preserve 100% byte equivalence.
- `-spaces`: Permits spaces inside operand expressions.

## 4. Byte-Invariance Round-Trip Gate

Verify every rebuilt binary bit-for-bit before proceeding:

```powershell
fc.exe /b <rebuilt.bin> <native.bin>
```

Required output: `FC: no differences encountered` (checksums `0x7F19` for
`CPU-107`, `0x4674` for `CPU-118`).
