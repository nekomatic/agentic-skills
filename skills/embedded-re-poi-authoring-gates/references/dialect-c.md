# Dialect Guide: C-Ported Firmware (M68000 / GCC Toolchain -- Agent Read-Only)

## Overview

The C-ported firmware track (`firmware-port/cpu-107-port/` and `firmware-port/cpu-118-port/`) re-implements original factory assembly in modern C99 while maintaining behavioral equivalence, binary compatibility with the MB-431 backplane bus, and full POI correlation.

> [!CAUTION]
> **Strictly Read-Only for Agents (User-Only Edits)**: Agents MUST NOT modify `.c`, `.h`, `.s`, `.x68`, or `.ld` files under `firmware-port/`. Only the user edits `firmware-port/` (to add notes, comments, or proposed C changes for porting to `firmware-mod/`). Agents query catalogs read-only, verify compile-time validity using a `.temp/` staged copy, and audit architectural soundness across CPU-107, CPU-118, and the combined system.

## POI Block Format in C and GNU as

### 1. Multiline Comment Blocks (`/*... */`)

Because GNU as on Motorola 68000 treats `;` as a statement separator rather than a comment character, POI blocks in C sources (`.c`, `.h`) and GNU as assembly (`.x68`) use C-style `/*... */` multiline comments:

```c
/*
POINT_OF_INTEREST CPU107_NVRAM_CART_INVENTORY_LOOKUP BEGIN
description: "Lookup physical cassette inventory record in NVRAM slot table"
category: "storage"
subsystem: "nvram"
symbol: "nvram_cart_inventory_lookup"
tags: ["nvram", "inventory", "lookup"]
markers:
  - type: "bookmark"
    name: "nvram_inventory_scan_loop"
    timing: "before_instruction"
    capture: ["A0", "D0", "D1"]
    note: "Loop scanning 256 NVRAM slot entries"
END CPU107_NVRAM_CART_INVENTORY_LOOKUP
*/
```

### 2. Zero-Byte Code Anchors and Markers (`poi_markers.h`)

To anchor POIs and markers to exact machine code boundaries without emitting extra bytes or interfering with GCC `-O2` compiler optimizations, the C sources include `poi_markers.h`:

```c
#include "poi_markers.h"

void nvram_cart_inventory_lookup(uint16_t slot_id)
{
    POI_ANCHOR(CPU107_NVRAM_CART_INVENTORY_LOOKUP);

    for (int i = 0; i < 256; i++) {
        POI_MARKER(nvram_inventory_scan_loop);
        // loop body
    }
}
```

### 3. Implementation Mechanism

The macros in `include/poi_markers.h` emit isolated zero-length global labels guarded by `(defined(__m68k__) || defined(__mc68000__)) && !defined(HOST_COVERAGE_BUILD)` so duplicate emission within a translation unit fails fast at assembly time rather than silently masking address errors:

```c
#if (defined(__m68k__) || defined(__mc68000__)) && !defined(HOST_COVERAGE_BUILD)
  #define POI_ANCHOR(poi_id) \
      __asm__ volatile ( \
          ".global __poi_anchor_" #poi_id "\n" \
          "__poi_anchor_" #poi_id ":\n" \
          : : : "memory")

  #define POI_MARKER(marker_name) \
      __asm__ volatile ( \
          ".global __poi_marker_" #marker_name "\n" \
          "__poi_marker_" #marker_name ":\n" \
          : : : "memory")
#else
  #define POI_ANCHOR(poi_id)       do { } while (0)
  #define POI_MARKER(marker_name)  do { } while (0)
#endif
```

## Read-Only Querying & Verification Commands

Run read-only queries from `firmware-port/cpu-107-port/` (or `cpu-118-port/`) via `uv` (or stage to `.temp/` when running full extraction/compile checks so `firmware-port/` stays unmodified):

```bash
# Validate all POI blocks in C and ASM files
uv run python tools/c_poi_extractor.py validate

# List all discovered POIs
uv run python tools/c_poi_extractor.py list

# Query by ID or term
uv run python tools/c_poi_extractor.py show CPU107_NVRAM_CART_INVENTORY_LOOKUP

# Compare C-port POI catalog against firmware-mod assembly catalog
uv run python tools/c_poi_extractor.py diff-clean

# Extract POI catalogs / DWARF metadata inside a staged .temp/ copy when compile-checking:
uv run python tools/c_poi_extractor.py extract
uv run python tools/extract_c_debug_metadata.py
```
