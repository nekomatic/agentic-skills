# 01. `documd` Visuals Routing & Engine Boundaries

## Contents

- [1. Iron Rules](#1-iron-rules)
- [2. Route by Goal (31 Domains)](#2-route-by-goal-31-domains)
- [3. Engine Cheat Sheet](#3-engine-cheat-sheet)
- [4. Capability Boundaries & Fallbacks](#4-capability-boundaries--fallbacks)
- [5. Troubleshooting Failed Renders](#5-troubleshooting-failed-renders)

## 1. Iron Rules

1. **Allowed fences**: `plantuml` / `puml`, `vega`, `vega-lite`, `echarts`,
   `infographic`, plus **bare HTML** (for system architecture diagrams, cards,
   and page layouts).
2. **One diagram per fence.** Never mix two engines in one block or nest fences.
3. **HTML is bare, never fenced.** Start from real files such as
   `examples/system-architecture/layered-with-wings.md` or
   `examples/internal-documents/executive-brief-summary.md`.
4. **Inline all data.** Carry `values` / `series` inline; external URLs fail on
   offline export paths.
5. **State the reading in prose or title.** Every figure answers one question.
6. **One theme per figure.** Pick colors from `styles/palette.md`; never hand-
   pick hex values or mix two themes.

## 2. Route by Goal (31 Domains)

### A. Data & Metrics
| Goal | Trigger Keywords | Engines |
| --- | --- | --- |
| `service-reliability` | latency p95/p99 SLO SLA error budget burn rate uptime | `echarts`, `vega`, `infographic` |
| `ops-monitoring` | incident load alert volume outliers anomalies scorecard | `echarts`, `vega`, `infographic` |
| `delivery-throughput` | throughput cycle/lead time velocity capacity WIP rank | `echarts`, `vega`, `infographic` |
| `goal-and-status-reporting` | OKR KPI target vs actual status board dashboard | `echarts`, `vega`, `infographic`, `html-css` |
| `product-metrics` | conversion funnel adoption retention churn cohorts | `echarts`, `infographic` |
| `business-reporting` | quarterly results revenue ARR mix margin forecast | `infographic`, `vega`, `echarts` |
| `go-to-market` | pipeline channel partner tiers SWOT sales funnel | `echarts`, `infographic` |
| `cost-and-budget` | cost spend budget cloud bill savings capex | `echarts`, `infographic`, `vega` |
| `data-exploration` | correlation distribution regression outlier density | `vega`, `echarts` |

### B. Process & Systems
| Goal | Trigger Keywords | Engines |
| --- | --- | --- |
| `engineering-operations` | standup sprint on-call handover deploy cadence | `infographic`, `vega`, `echarts` |
| `incident-management` | postmortem escalation triage runbook launch readiness | `infographic`, `echarts`, `html-css` |
| `process-and-workflow` | approval swimlane SOP BPMN gate procurement | `plantuml`, `infographic` |
| `software-design` | class component package use case C4 SysML | `plantuml` |
| `software-behaviour` | state machine sequence event flow EIP deployment | `plantuml` |
| `dependencies-and-relations` | dependency call graph impact coupling fishbone | `plantuml`, `vega`, `echarts`, `infographic` |
| `system-architecture` | layer stack zones pipeline stages request path | `html-css` |

### C. Infrastructure & Governance
| Goal | Trigger Keywords | Engines |
| --- | --- | --- |
| `cloud-architecture` | AWS Azure Kubernetes serverless IoT edge VPC | `plantuml`, `infographic` |
| `data-platform` | ETL lakehouse warehouse CDC streaming ML ER | `plantuml` |
| `network-topology` | DMZ wireless firewall switch packet route | `plantuml`, `echarts` |
| `security-and-compliance` | zero trust IAM threat model controls audit risk | `plantuml`, `infographic`, `html-css` |
| `enterprise-architecture` | ArchiMate capability map value stream stakeholder | `plantuml`, `infographic` |
| `organization-and-roles` | org chart reporting line maturity handoffs | `infographic`, `vega`, `echarts`, `html-css` |
| `people-and-hiring` | hiring plan interview loop onboarding career ladder | `infographic` |

### D. Knowledge & Expression
| Goal | Trigger Keywords | Engines |
| --- | --- | --- |
| `knowledge-and-outline` | mind map outline concept map word cloud | `plantuml`, `infographic`, `vega`, `echarts` |
| `planning-and-roadmap` | roadmap milestone timeline Gantt quarterly plan | `infographic`, `vega`, `plantuml`, `html-css` |
| `migration-and-rollout` | migration cutover waves phased delivery WBS | `plantuml`, `infographic` |
| `comparison-and-selection` | compare build vs buy quadrant scorecard trade-off | `infographic`, `html-css` |
| `internal-documents` | memo brief charter abstract policy quote | `html-css`, `infographic` |
| `catalogues-and-inventories` | catalogue inventory entitlements tools tiers | `infographic` |
| `customer-and-partner-comms` | customer story sales brief bulletin partner brief | `html-css` |
| `theme-and-tone` | print handout low vision color-blind slide | `infographic`, `echarts`, `plantuml` |

## 3. Engine Cheat Sheet

| Engine | Best Fit | Switch Elsewhere When |
| --- | --- | --- |
| `plantuml` | UML/ArchiMate/BPMN, 9,514 stencils, auto-laid-out graphs | It is a numeric chart |
| `vega` / `vega-lite` | Data transforms (join/window/fold/regression/density/facets) | One polished heavy-styled chart (`echarts`) |
| `echarts` | Report-grade charts/KPIs: axes, thresholds, gauges | Data must be transformed first (`vega`) |
| `infographic` | Designed boards: roadmaps, checklists, quadrants, maps | Axes, multi-series, or statistical shapes |
| `html-css` | Cards, memos, architecture stacks, page layouts | Another engine already draws it cleanly |

## 4. Capability Boundaries & Fallbacks

| Unsupported Feature | Fallback |
| --- | --- |
| 3D / globe / WebGL (`echarts-gl`) | 2D `echarts` (`scatter`/`graph`) |
| Geographic maps / GeoJSON | Schematic rectangles or HTML/CSS region map |
| `dataset.transform` in ECharts 6.1.0 | Transform upstream, then pass `dataset.source` |
| JS functions in `echarts` options | Template strings (`"{c}%"`) or per-item labels |
| External `data.url` / remote images | Inline `values` or data URLs |
| PlantUML WBS/Salt/Timing/ditaa/JSON/YAML/nwdiag/SDL/math | `@startmindmap`, boxed tree, HTML/CSS mockup, or code fence |
| Interactive tooltips/zoom/brush | Direct labels, threshold lines, and callouts |
| Icons in `vega`/`echarts` | `plantuml` stencils |
| Free-form pixel positioning in `infographic` | HTML/CSS |

## 5. Troubleshooting Failed Renders

1. Confirm fence is in the allowed list and contains exactly one figure.
2. Check strict JSON syntax (`echarts`/`vega`) and zero blank lines inside bare
   HTML blocks; check engine pitfalls in `engines/<engine>.md`.
3. Switch to the secondary engine listed in `goals/<domain>.md`.
4. Optional verification/export: `npx @markdown-viewer/documd file.md --assets .temp/figs`
   (or `out.docx`; viewer at `https://docu.md`).
