# 02. Static CFG Recovery (`angr`) & `m68k-tools`

## Contents

- [1. Flat-ROM Loading & CFGFast Analysis](#1-flat-rom-loading--cfgfast-analysis)
- [2. Function Inventory & Indirect Jump Tables](#2-function-inventory--indirect-jump-tables)
- [3. `m68k-formatter` & `.m68k-format.json`](#3-m68k-formatter--m68k-formatjson)
- [4. `m68k-lint` & `m68k-parser`](#4-m68k-lint--m68k-parser)

## 1. Flat-ROM Loading & CFGFast Analysis

Flat ROM dumps lack ELF/PE headers. Load them as raw `blob` memory images in
`angr`:

```python
import angr

def load_firmware(bin_path: str, base_addr: int = 0x00200000, entry_addr: int = 0x00200400):
    return angr.Project(
        bin_path,
        main_opts={
            "backend": "blob",
            "arch": "m68k",
            "base_addr": base_addr,
            "entry_point": entry_addr,
        },
        auto_load_libs=False,
    )

def generate_cfg(project, rom_start: int, rom_end: int, seed_entries: list[int]):
    return project.analyses.CFGFast(
        regions=[(rom_start, rom_end)],
        function_starts=seed_entries,
        resolve_indirect_jumps=True,
        normalize=True,
        data_references=True,
    )
```

## 2. Function Inventory & Indirect Jump Tables

Iterate `cfg.kb.functions` to collect `name`, `entry`, `end`, `size`,
`returning`, `calls` (`func.get_call_targets()`), and `block_count`, exporting
to `analysis/function_inventory.json` and `analysis/xref.json`.

M68000 code frequently dispatches via indexed jump tables
(`JMP ([d16,PC,Dn.W])` or `MOVE.W (A0,D0.W),D1 -> JMP (A1,D1.L)`). Inspect
`cfg.indirect_jumps` and validate target lists against known ROM bounds to
separate jump-table data blocks from executable code.

## 3. `m68k-formatter` & `.m68k-format.json`

Use Docker (`m68k-format`) or host `npx --yes m68k-formatter` (never `npm`).
Place `.m68k-format.json` at the CPU root:

```json
{
  "tabWidth": 8,
  "useTabs": true,
  "case": {
    "instructions": "upper",
    "directives": "upper",
    "registers": "upper",
    "hex": "upper"
  },
  "columns": {
    "instruction": 16,
    "operands": 24,
    "comment": 48
  },
  "alignConsecutiveAssignments": true
}
```

## 4. `m68k-lint` & `m68k-parser`

- **Lint**: `npx --yes m68k-lint --cpu mc68000 --platform generic src/`
  (supports `--fail-on error`, `--impact` for cycle timings, `--rule <id>=off`,
  and inline `; m68k-lint-disable-next-line suspicious/nop` for alignment pads).
- **AST parse**: `npx --yes m68k-parser src/vectors.asm > .temp/ast/vectors.json`
  for safe symbol renaming and cross-file reference updates.
