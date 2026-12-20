---
name: editorial-ascii-inspector-gates
description: >-
  ASCII diagram rendering and alignment verification with Python helper. USE FOR:
  tasks requiring ASCII diagram rendering and alignment verification with Python
  helper. DO NOT USE FOR: unrelated stacks or general runtime execution outside this
  domain.
license: "MIT"
compatibility: "Stack-agnostic / multi-platform"
allowed-tools: "read_file, write_file, edit_file, run_command"
metadata:
  scope: "editorial"
  source: "migrated-other"
  style: gates
---

# ASCII Visual Inspector

This skill provides an automated, zero-footprint workflow to render preformatted ASCII text blocks (diagrams, art, memory maps, grid tables) to high-fidelity PNG images. It equips the agent with image-based visual feedback to detect and correct spatial misalignments, uneven columns, and broken box borders.

## When to Use

- When authoring, reviewing, or fixing **ASCII architecture diagrams**, memory maps, hardware topology charts, or state machines.
- When formatting **ASCII tables** (pandoc grid tables, multi-column text tables).
- When a user reports that an ASCII diagram renders misaligned or confusingly in their Markdown preview.
- To visually confirm that box-drawing characters (` `) form continuous, closed boxes and that connector arrows enter the intended targets without cutting across neighboring elements.

---

## Tooling & Zero-Footprint Guarantee

The rendering engine uses a standalone Python script located in this skill:
- **Script Path**: `scripts/render_ascii.py`
- **Execution Engine**: `uv run --with pillow`
- **Zero Workspace Inflation**:
 - Packages are cached globally in `uv`'s user cache (`%LOCALAPPDATA%\uv\cache\`).
 - No `node_modules`, no npm dependencies, and no virtual environments are created in the project repository.
- **Strict Ephemeral Output Policy**:
 - All rendered inspection images are written strictly to `.temp/ascii_renders/` to keep the working tree clean.

---

## Visual Inspection Workflow

```
[ Step 1: Identify / Slice Block in Markdown File ]
                          
                          
[ Step 2: Render to PNG with Column Ruler & Line Numbers ]
                           uv run --with pillow python render_ascii.py ...
                          
[ Step 3: Inspect Rendered Image via `view_file` Tool ]
                           Visually evaluate alignment, borders, and connectors
                          
[ Step 4: Calculate Column Offsets & Apply Surgical Edits ]
                           Use ruler ticks to measure character-exact adjustments
                          
[ Step 5: Re-render & Confirm Final Bit-Exact Alignment ]
```

### Step 1: Render the Target ASCII Block

Run `render_ascii.py` specifying the target file and line range:

```pwsh
uv run --with pillow python scripts/render_ascii.py `
    --file "ARCHITECTURE.md" `
    --start-line 141 `
    --end-line 168 `
    --output ".temp/ascii_renders/diagram_preview.png"
```

#### Key CLI Flags:
| Flag | Description | Default |
|:--- |:--- |:--- |
| `--file`, `-f` | Path to the target Markdown or text file. | Required (or `--stdin`) |
| `--start-line`, `-s` | 1-indexed starting line number. | `1` |
| `--end-line`, `-e` | 1-indexed ending line number. | End of file |
| `--output`, `-o` | Output PNG file path (always target `.temp/ascii_renders/`). | Auto-generated timestamp in `.temp/` |
| `--ruler` / `--no-ruler` | Monospaced 10-char interval column ruler (`0....:....10...:....20...`). | Enabled |
| `--line-numbers` / `--no-line-numbers` | 1-indexed line number gutter on the left. | Enabled |
| `--grid` | Draws subtle guide lines across character cells for micro-alignment checks. | Disabled |
| `--theme` | `dark` (dark IDE style) or `light` (paper document style). | `dark` |

### Step 2: Inspect the Image with `view_file`

Call the `view_file` tool on the resulting PNG path:
```json
{
  "AbsolutePath": "<project-root>/.temp/ascii_renders/diagram_preview.png"
}
```

### Step 3: Visual Inspection Checklist

When analyzing the rendered image, inspect:
1. **Vertical Wall Straightness**: Are all vertical border characters (` `) aligned in a single continuous column without jagged steps?
2. **Horizontal Box Closures**: Do corners (` `, ` `, ` `, ` `) and dividers (` `, ` `) meet cleanly without gaps or overhangs?
3. **Punctured Box Dividers**: Are connector lines erroneously slicing through internal dividers (e.g. ` `) or cutting across adjacent text blocks?
4. **Connector Destinations**: Do horizontal arrows (` `, ` `) point directly to the intended row and target box?
5. **Column Ruler Correlation**: Check the column numbers displayed in the ruler at the top. If a box starts at column 63, verify that every single row's right box boundary begins at column 63.
6. **Trailing Whitespace**: Are there highlighted red blocks indicating redundant trailing spaces?

### Step 4: Apply Edits and Re-verify

Once the exact column discrepancies are identified using the ruler:
1. Apply character-exact edits using `replace_file_content`.
2. Re-run `render_ascii.py` targeting the same output path.
3. Call `view_file` again to verify that the visual defect is eliminated.

---

## Best Practices for Markdown ASCII Visuals

1. **Strict Monospaced Character Counts**: Ensure that the character length of every row in a box is identical.
2. **Unified Box Drawing Unicode**:
 - Corners: ` `, ` `, ` `, ` `
 - Borders: ` `, ` `
 - Intersections: ` `, ` `, ` `, ` `, ` `
 - Directional Arrows: ` `, ` `, ` `, ` `
3. **Avoid Merging Internal Routes with Outer Borders**: Never route connector arrows through the interior margin of unrelated cells. Route connections through a dedicated center backplane channel.
4. **Width Budgeting**:
 - Keep total diagram width <= 88 characters to prevent horizontal wrapping in split-screen IDE markdown previews (e.g. JetBrains Rider or VS Code).
