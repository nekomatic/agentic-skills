---
name: editorial-diagrams-and-visuals
description: >-
  Create, analyze, theme, and embed contrast-safe diagrams, charts, cards, and
  UI wireframes across documd visual engines (PlantUML, Vega/Vega-Lite, ECharts,
  Infographic, bare HTML/CSS), Graphviz DOT CLI analysis (Docker), dual-theme
  diagram color palettes (Policy 1 vs Policy 2), minimalistic HTML wireframes,
  and ASCII text wireframes. USE FOR: choosing the right visual engine for 31
  goal domains, styling Mermaid/PlantUML/DOT/D2 diagrams with high-contrast
  color sets, running tred/acyclic/sccmap/ccomps/bcomps/dijkstra/gvpr via WSL
  Docker, building hand-editable UI wireframes, and producing ASCII component
  specs. DO NOT USE FOR: Markdown prose editing, Diataxis or EARS specs, WCAG
  application UI CSS, or PDF inspection.
license: MIT
compatibility: "Stack-agnostic visual routing and wireframing; optional Graphviz Docker image (assets/docker/Dockerfile) and npx @markdown-viewer/documd exporter"
metadata:
  style: tech
  domain: editorial-diagrams-and-visuals
---

# Diagrams, Data Visuals, Color Standards & Wireframes

This collective skill consolidates five visual-engineering capabilities into one
self-contained package: **documd live-rendered visuals** (31 goal domains, 5
engines, 9,514 PlantUML stencils, 243 categorized examples), **Graphviz DOT
graph analysis via WSL Docker**, **contrast-safe diagram color palettes**,
**minimalistic HTML wireframes**, and **ASCII/text wireframing**.

## Core Rules & Scope Boundaries

- **Figures stay text, in place.** Author `plantuml` / `puml`, `vega` /
  `vega-lite`, `echarts`, `infographic`, or bare HTML directly inside Markdown.
  One diagram per fence; never nest fences; inline all chart data (`values` /
  `series`).
- **Diagrams only for color palettes.** Apply the Policy 1 / Policy 2 diagram
  color tables strictly inside diagram code blocks -- never color Markdown
  prose, tables, callouts, or application UI outside diagrams.
- **Strict HTML wireframe hygiene.** Flat native HTML tags (`data-view`,
  `data-component`, `fieldset`, `data-layout`), zero blank lines inside
  Markdown-embedded HTML blocks, and zero decorative CSS frameworks.
- **Strict cell-width alignment for ASCII wireframes.** Stick to printable
  7-bit ASCII (`+`, `-`, `|`, `*`, `^`, `v`, `[!]`, `[<]`) so columns never
  drift across fonts, terminals, or Markdown encoding checks.
- **Use `npx`, never `npm`.** Optional export/verification uses
  `npx @markdown-viewer/documd in.md out.docx`.

## How to Use This Skill

1. Pick your visual job:
   - **Chart, card, UML/C4/cloud diagram, or overview**: route via
     [catalog/scenarios.md](catalog/scenarios.md) or the **Goal Router** in
     [references/01_documd_visuals_routing.md](references/01_documd_visuals_routing.md).
   - **Cycle detection, transitive reduction, SCCs, or subgraph extraction**:
     read [references/02_graphviz_cli_analysis.md](references/02_graphviz_cli_analysis.md).
   - **Color/contrast rules for Mermaid/PlantUML/DOT/D2**: read
     [references/03_diagram_color_standards.md](references/03_diagram_color_standards.md).
   - **Hand-editable HTML UI wireframe**: read
     [references/04_html_wireframe_spec.md](references/04_html_wireframe_spec.md).
   - **ASCII text wireframe + interaction spec**: read
     [references/05_ascii_wireframing.md](references/05_ascii_wireframing.md).
2. Copy the closest skeleton from [examples/README.md](examples/README.md)
   rather than inventing complex chart JSON or HTML layouts from scratch.
3. Walk the **Pre-Flight Checklist** before finalizing any figure or wireframe.

## Mental Model (5 Invariants You Must Hold)

1. **Choose the engine from the question, not habit.** `plantuml` owns UML/
   ArchiMate/BPMN and brand icons; `vega`/`vega-lite` owns data transforms and
   small multiples; `echarts` owns report-grade charts/KPIs; `infographic` owns
   designed boards/roadmaps; bare HTML/CSS owns architecture layers and cards.
2. **State the reading in prose or title.** Every visual answers one concrete
   question and stays readable without interactive tooltips.
3. **One palette or uncolored.** Either Policy 1 (native monochrome, zero custom
   hex) or Policy 2 (authorized neutral sets + emphasized focal sets only,
   `#0F172A` text, mid-luminance strokes readable on both light and dark OS
   themes). Never mix two themes inside one figure.
4. **Graphviz simplifies before rendering.** Chain `ccomps -X | tred | gvpr |
   dot -Tsvg` inside a disposable `--rm` Docker container to declutter noisy
   dependency graphs without installing Graphviz on the host.
5. **Wireframes document states and responsiveness.** Always include empty,
   loading, and error states, a component inventory table, and mobile/tablet/
   desktop breakpoint notes.

## Capability Index

- [01_documd_visuals_routing.md](references/01_documd_visuals_routing.md):
  Iron rules for live text figures, all 31 goal domains (A--D), engine cheat
  sheet, capability boundaries/fallbacks, and troubleshooting failed renders.
- [02_graphviz_cli_analysis.md](references/02_graphviz_cli_analysis.md):
  Analytical binaries (`tred`, `acyclic`, `sccmap`, `ccomps`, `bcomps`,
  `dijkstra`, `gvpr`, `gc`, `nop`, `unflatten`), 3 WSL Docker modes,
  composition pipelines, and container build command.
- [03_diagram_color_standards.md](references/03_diagram_color_standards.md):
  Mutually exclusive Policy 1 vs. Policy 2 decision tree, neutral & emphasized
  element/container/connector color sets with verified contrast ratios, and
  copy-ready Mermaid, PlantUML, and Graphviz DOT recipes.
- [04_html_wireframe_spec.md](references/04_html_wireframe_spec.md):
  Visual hierarchy taxonomy (View/Component/Fieldset/Layout), sizing &
  alignment contracts (`elastic`/`fixed`/`data-align`), zero-CSS table
  fallback, universal HTML primitives mapping, and standalone vs. embedded
  Markdown modes.
- [05_ascii_wireframing.md](references/05_ascii_wireframing.md):
  Low/mid/high-fidelity ASCII workflow, worked desktop dashboard and mobile
  form wireframes, component inventories, responsive breakpoints, and edge
  cases (pagination, dynamic lengths, multi-role, offline, accessibility).

## Bundled Catalogs, Engines, Styles, Assets & Examples

- Scenario index: [catalog/scenarios.md](catalog/scenarios.md) (plus
  `scenarios.json`, `scenarios.tsv`).
- Goal guides: `goals/` (31 domain guides, e.g.
  [goals/system-architecture.md](goals/system-architecture.md),
  [goals/service-reliability.md](goals/service-reliability.md)).
- Engine docs & stencils: `engines/`
  ([engines/plantuml.md](engines/plantuml.md),
  [engines/echarts.md](engines/echarts.md),
  [engines/vega.md](engines/vega.md),
  [engines/infographic.md](engines/infographic.md),
  [engines/html-css.md](engines/html-css.md), plus `engines/plantuml-stencils/`).
- Themes & palette index: [styles/palette.md](styles/palette.md) (9 themes
  under `styles/themes/`).
- Assets:
  - [assets/docker/Dockerfile](assets/docker/Dockerfile) (`graphviz-graph-analysis`,
    Alpine 3.20 + `graphviz` + `ttf-dejavu`).
  - [assets/standalone-template.html](assets/standalone-template.html) &
    [assets/wireframe.css](assets/wireframe.css).
- Examples (245 files across 33 categories): [examples/README.md](examples/README.md)
  (includes all 31 documd domains plus `graphviz_dot/dependency_analysis.dot`
  and `html_wireframe/markdown_embedded.md`).

## Pre-Flight Checklist Before Declaring Work Done

- [ ] Correct engine chosen for the goal (respecting capability boundaries: no
  3D `echarts-gl`, no `dataset.transform`, no external chart URLs).
- [ ] Exactly one diagram per fence; bare HTML has no blank lines inside the
  block and never sits inside a code fence when meant to render live.
- [ ] Color usage obeys Policy 1 (zero hex) OR Policy 2 (authorized sets only,
  `#0F172A` text, mid-luminance strokes) and never styles Markdown prose.
- [ ] Graphviz CLI commands use disposable `--rm` Docker runs built from
  `assets/docker/Dockerfile`.
- [ ] Wireframes include component inventory, empty/error states, realistic
  content (no lorem ipsum), responsive breakpoints, and 1-cell ASCII borders.

## Quick Engine & Asset Router

| Visual Job | Primary Engine / Tool | Starting File |
| --- | --- | --- |
| UML / C4 / ArchiMate / BPMN / cloud icons | `plantuml` (9,514 stencils) | `engines/plantuml.md` |
| Data transforms, regressions, small multiples | `vega` / `vega-lite` | `engines/vega.md` |
| Report-grade charts, KPIs, thresholds, gauges | `echarts` | `engines/echarts.md` |
| Designed roadmaps, quadrants, checklists, maps | `infographic` | `engines/infographic.md` |
| System architecture layers, cards, memos | Bare HTML/CSS | `engines/html-css.md` |
| Cycle/SCC/shortest-path/DAG simplification | Graphviz CLI (`--rm` Docker) | `references/02_graphviz_cli_analysis.md` |
| Contrast-safe color recipes (Policy 1 / 2) | Palette tables | `references/03_diagram_color_standards.md` |
| Hand-editable HTML or ASCII UI wireframes | Native HTML / 7-bit ASCII | `references/04_html_wireframe_spec.md` / `05` |

## Conventions Used Across This Skill

- **Policy 1 / Policy 2**: Uncolored native DSL vs. contrast-safe palette.
- **SCC**: Strongly Connected Component (circular dependency cluster).
- **Lo-Fi / Mid-Fi / Hi-Fi**: Progressive wireframe fidelity tiers.
