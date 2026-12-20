# 04. Minimalistic HTML Wireframe Specification

## Contents

- [1. Core Principles for Hand-Editable Wireframes](#1-core-principles-for-hand-editable-wireframes)
- [2. Visual Hierarchy & Border Color Taxonomy](#2-visual-hierarchy--border-color-taxonomy)
- [3. Layout, Sizing & Alignment Contracts](#3-layout-sizing--alignment-contracts)
- [4. Universal UI Primitives Mapping](#4-universal-ui-primitives-mapping)
- [5. How to Produce Wireframes: Standalone vs. Markdown-Embedded](#5-how-to-produce-wireframes-standalone-vs-markdown-embedded)
- [6. Wireframing Workflow & Best Practices](#6-wireframing-workflow--best-practices)

This skill defines rules and templates for building **framework-agnostic UI wireframes** in clean, minimalistic HTML that is easy to read and edit manually. It strips away all cosmetic styling and framework-specific boilerplate (WPF, Avalonia, React, Blazor, Qt) to focus strictly on:
1. **Visual Hierarchy:** Distinguishing Views, Components, Fieldset Groups, and Layout Containers via colored borders and automatic badges.
2. **Layout Contracts:** Capturing horizontal/vertical flow, fixed vs. elastic sizing, and alignment.
3. **Universal UI Primitives:** Using standard native HTML tags that require no JavaScript or CSS frameworks.
4. **Dual Output Modes:** Producing either **Standalone HTML (`.html`)** or **Markdown-Embedded HTML (`.md`)**.

---

## 1. Core Principles for Hand-Editable Wireframes

1. **Keep Markup Flat and Minimal:**
 - Never add wrapper `<div>` elements unless they establish a layout direction (`data-layout`).
 - Do not add decorative classes, colors, icons, shadows, or fonts.
 - Only use inline `style="..."` for explicit fixed dimensions (e.g., `style="width: 260px;"` or `style="height: 180px;"`).
2. **Use Concise Structural Attributes:**
 - Views: `<section data-view="ViewName">`
 - Components: `<article data-component="ComponentName">`
 - Groups / Sub-widgets: `<fieldset><legend>Group Title</legend>...</fieldset>`
 - Layouts: `<div data-layout="col | row | wrap | grid">`
3. **Reusable Stylesheet Resource:**
 - Reference or embed `assets/wireframe.css` located in this skill's `assets/` folder.

---

## 2. Visual Hierarchy & Border Color Taxonomy

When rendered with `assets/wireframe.css`, every structural tier is immediately distinguishable by its border and top-left badge:

| Hierarchy Level | HTML Tag & Attribute | Visual Border in `wireframe.css` | Purpose |
|:--- |:--- |:--- |:--- |
| **1. View** | `<section data-view="Name">` | **Purple dashed** (`#6f42c1`) + `VIEW: Name` badge | Autonomous window, screen, page, or top-level workspace. |
| **2. Component** | `<article data-component="Name">` | **Teal dotted** (`#087990`) + `COMPONENT: Name` badge | Reusable UserControl, custom view, or modular panel. |
| **3. Group / Widget** | `<fieldset><legend>Title</legend>` | **Slate solid** (`#64748b`) + native `<legend>` caption | Titled GroupBox, hardware switch bank, or sub-widget. |
| **4. Layout Box** | `<div data-layout="...">` | **Light gray solid** (`#cbd5e1`) | Pure structural container (`row`, `col`, `wrap`, `grid`). |

---

## 3. Layout, Sizing & Alignment Contracts

### A. With `wireframe.css` (Standalone HTML & Rich Markdown)

- **Layout Direction (`data-layout`):**
 - `data-layout="col"`: Vertical stack (`flex-direction: column`).
 - `data-layout="row"`: Horizontal single-line strip (`flex-direction: row; align-items: center`).
 - `data-layout="wrap"`: Horizontal wrapping toolbar/flow (`flex-wrap: wrap`).
 - `data-layout="grid"`: Auto-fitting 2D grid (`repeat(auto-fit, minmax(160px, 1fr))`).
- **Sizing (`class`):**
 - `class="elastic"`: Expands to fill remaining space (`Width="*"` / `flex: 1`).
 - `class="fixed"`: Keeps fixed size (`flex: 0 0 auto`). Pair with `style="width: 240px;"` when an exact size is required.
 - *(Omitted)*: Intrinsic/Auto sizing (`Width="Auto"`).
- **Horizontal Alignment (`data-align`):**
 - `data-align="left | center | right | between | stretch"`
- **Vertical Alignment (`data-valign`):**
 - `data-valign="top | middle | bottom | stretch"`

### B. Zero-CSS HTML Fallbacks (When CSS is Stripped)

If the wireframe will be viewed in an environment that strips `<style>` tags (such as strict GitHub/GitLab Markdown):
- **Vertical Stacking:** Standard block elements (`<section>`, `<article>`, `<fieldset>`, `<div>`, `<p>`) stack vertically by default.
- **Horizontal Flow:** Standard inline elements (`<button>`, `<input>`, `<select>`, `<label>`, `<output>`) flow horizontally by default.
- **Multi-Column & Elastic/Fixed Sizing:** Use native HTML `<table width="100%" border="1">`:
 - Fixed column: `<td width="260" valign="top">`
 - Elastic column: `<td width="*" valign="top">`
- **Alignment:** Use native HTML attributes `align="left|center|right"` and `valign="top|middle|bottom"` on `<td>`, `<th>`, or `<p>`.

---

## 4. Universal UI Primitives Mapping

Map framework controls (WPF, Avalonia, web, desktop) to these minimal native HTML elements:

| UI Control Concept | Minimal HTML Representation |
|:--- |:--- |
| **Action Button** | `<button type="button">Action</button>` |
| **Toggle Button / Switch** | `<label><input type="checkbox"> Toggle Name</label>` |
| **Text / Hex Input** | `<input type="text" placeholder="00200000" size="10">` |
| **Numeric Input** | `<input type="number" value="5000" style="width: 70px;">` |
| **ComboBox / Drop-Down** | `<select><option>Option A</option><option>Option B</option></select>` |
| **Radio Group (Exclusive)** | `<label><input type="radio" name="g1" checked> Hex</label> <label><input type="radio" name="g1"> Dec</label>` |
| **DIP Switch / Bit Array** | `<fieldset><legend>DIP S1</legend><label><input type="checkbox"> B0</label>...</fieldset>` |
| **Slider / Range** | `<input type="range" min="0" max="100" value="50">` |
| **Progress Bar / Level Meter** | `<progress value="60" max="100"></progress>` or `<meter value="0.6"></meter>` |
| **VFD / 7-Segment / Badge** | `<output>POWER ON</output>` or `<kbd>STX</kbd>` |
| **Terminal / Log Stream** | `<pre class="elastic">1234567890...\n&gt; Ready</pre>` |
| **ListBox / Multi-Row Select** | `<select size="5" class="elastic"><option>Item 1</option></select>` |
| **DataGrid / Multi-Col List** | `<table><thead><tr><th>Col</th></tr></thead><tbody><tr><td>Val</td></tr></tbody></table>` |
| **Tab Control** | `<div data-layout="row"><button type="button">[Tab 1]</button><button type="button">Tab 2</button></div>` |
| **Collapsible Expander** | `<details open><summary>Section</summary>...</details>` |
| **2D Coordinate Canvas** | `<svg width="140" height="140" viewBox="0 0 140 140" style="border:1px solid #94a3b8"><circle cx="70" cy="70" r="5"/></svg>` |

---

## 5. How to Produce Wireframes: Standalone vs. Markdown-Embedded

### Mode 1: Standalone HTML File (`.html`)

Use when creating a dedicated wireframe file for browser viewing or live editing.
- Either link to `assets/wireframe.css` or inline its rules inside `<head><style>...</style></head>` so the file is 100% self-contained.
- Reference template: `assets/standalone-template.html`.

### Mode 2: Embedding HTML Wireframes in Markdown (`.md`)

When embedding an HTML wireframe inside a Markdown specification, architecture doc, or chat artifact, follow these rules:

1. **Include the Stylesheet Once at the Top of the Markdown Document:**
   ```markdown
   <link rel="stylesheet" href="wireframe.css">
   ```
 *(Or paste the compact `<style>` block from `assets/wireframe.css` at the top of the `.md` file so Markdown previewers in VS Code, JetBrains Rider, and web viewers render all colored borders and badges automatically).*

2. **CommonMark HTML Block Rule (No Blank Lines):**
 - Many Markdown parsers terminate raw HTML blocks when they encounter a blank line, causing inner lines to be misinterpreted as Markdown code blocks.
 - **Rule:** Inside a Markdown file, keep the embedded `<section data-view="...">...</section>` block contiguous (no empty blank lines inside the HTML block; use `<!-- comment -->` lines if visual separation is desired in source).

3. **Hybrid Table Fallback for Strict Sanitized Markdown (GitHub/GitLab):**
 - If the user targets a strict Markdown renderer that strips `<style>`, use `<table width="100%">` with `<td width="..." valign="top">` and `<fieldset><legend>[VIEW/COMPONENT NAME]</legend>...</fieldset>` so the layout and boundaries remain visible without CSS.
 - See `examples/html_wireframe/markdown_embedded.md` for both patterns.

---

## 6. Wireframing Workflow & Best Practices

Adapted from core wireframing best practices:

1. **Scope the Screen & Fidelity Level:**
 - **Low-Fi:** High-level `[data-view]` and `[data-component]` boxes with text placeholders.
 - **Mid-Fi (Default):** Complete layout containers (`row`, `col`, `grid`) and native HTML primitives (`button`, `input`, `select`, `fieldset`, `pre`).
 - **High-Fi:** Explicit pixel widths on `.fixed` panels, realistic domain labels/values (never use *lorem ipsum*), and state/interaction notes.
2. **Include a Component Inventory Table:**
 - Accompany the wireframe with a concise Markdown table listing each `data-component`, its sizing contract (`fixed` vs. `elastic`), and primary user interactions.
3. **Annotate States Simply:**
 - Indicate conditional visibility or mode switches using concise HTML comments (`<!-- Visible in Emulator Mode -->`) or inline `<small>` notes so manual editors understand dynamic behavior without cluttering the DOM.
