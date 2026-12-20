# Deliverable Multi-Stack & Agentic Skills Catalog

Flat directory hierarchy (`skills/<skill-name>/`) containing **`133` self-contained Collective Technology Skills and standalone `-review` / `-gates` / methodology companions** across **`14` active scopes** (`+3` reserved prefixes: `java-*`, `c-*`, `cpp-*`).

> **Portable & Self-Contained**: Copy any single `skills/<skill-name>/` directory into another repository standalone. Every skill bundles its own `references/`, `examples/`, `scripts/`, and `assets/` with zero external workspace dependencies.

## Quick Navigation

- [`SELECTION-GUIDE.md`](SELECTION-GUIDE.md) -- Starter cherry-pick bundles (`4--9` collective skills + companions) by tech stack and agentic workflow + PowerShell copy helper.
- [`INDEX.md`](INDEX.md) -- Complete `133`-skill directory grouped by scope, `.NET` functional area, and `agentic` workflow pillar.
- [`STYLE-COMPARISON.md`](STYLE-COMPARISON.md) -- Breakdown of collective hubs (`tech`) vs. standalone companions (`review`, `gates`, `pipeline`, `style`).
- [`llms.txt`](llms.txt) -- Machine-readable progressive-disclosure manifest listing all `133` skills.

## Scope x Role Inventory (`133` Flat Skills)

| Scope Prefix | Total | `ref` | `review` | `gates` | `architect` | `pipeline` | `style` | `knowledge` | `tech` | Focus |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| [`dotnet` / `dotnet-*`](INDEX.md#dotnet) | **64** | 0 | 20 | 19 | 0 | 3 | 0 | 0 | 22 | C# 12--14 & .NET 8--10 |
| [`agentic` / `agentic-*`](INDEX.md#agentic) | **16** | 0 | 4 | 4 | 0 | 0 | 0 | 0 | 8 | Agentic AI Workflows (Stack-Agnostic) |
| [`jvm` / `jvm-*`](INDEX.md#jvm) | **11** | 0 | 3 | 3 | 0 | 0 | 0 | 0 | 5 | Shared Java 21+ & Kotlin JVM |
| [`editorial` / `editorial-*`](INDEX.md#editorial) | **7** | 0 | 0 | 1 | 0 | 0 | 4 | 0 | 2 | Technical Writing, Docs & Visual Specs |
| [`pl` / `pl-*`](INDEX.md#pl) | **6** | 0 | 2 | 2 | 0 | 0 | 0 | 0 | 2 | Programming Languages, Types & VMs |
| [`xstack` / `xstack-*`](INDEX.md#xstack) | **6** | 0 | 2 | 2 | 0 | 0 | 0 | 0 | 2 | Cross-Stack Architecture & Data |
| [`embedded-re` / `embedded-re-*`](INDEX.md#embedded-re) | **5** | 0 | 2 | 1 | 0 | 0 | 0 | 0 | 2 | Embedded Reverse Engineering & Firmware |
| [`kotlin` / `kotlin-*`](INDEX.md#kotlin) | **4** | 0 | 0 | 1 | 0 | 0 | 0 | 0 | 3 | Kotlin-First (KMP, Toolchain, K2 Plugins) |
| [`c-cpp` / `c-cpp-*`](INDEX.md#c-cpp) | **3** | 0 | 1 | 1 | 0 | 0 | 0 | 0 | 1 | C11/C17 & C++20/23 Native |
| [`fsharp` / `fsharp-*`](INDEX.md#fsharp) | **3** | 0 | 1 | 1 | 0 | 0 | 0 | 0 | 1 | F# 8--9 Functional & Web |
| [`python` / `python-*`](INDEX.md#python) | **3** | 0 | 1 | 1 | 0 | 0 | 0 | 0 | 1 | Python 3.12+ (uv, Pydantic, Ruff) |
| [`rust` / `rust-*`](INDEX.md#rust) | **3** | 0 | 1 | 1 | 0 | 0 | 0 | 0 | 1 | Rust 1.80+ (Tokio, Axum, Clippy) |
| [`audio-dsp` / `audio-dsp-*`](INDEX.md#audio-dsp) | **1** | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 | Audio DSP, Acoustics & Plugins |
| [`utilities` / `utilities-*`](INDEX.md#utilities) | **1** | 0 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | General Static Utilities (PDF) |
| **Total** | **133** | **0** | **37** | **38** | **0** | **3** | **4** | **0** | **51** | `14` active scopes (`java-*`, `c-*`, `cpp-*` reserved) |

## Five Agentic Workflow Pillars (`16` `agentic-*` Skills)

| Pillar | Count | Lifecycle Focus |
|---|---:|---|
| `agentic-harness` (`harness`) | **7** | Harness, AGENTS.md, Hooks & Plugins |
| `agentic-plan` (`plan`) | **2** | Planning, Specs (SDD/RPI) & Execution Policy |
| `agentic-loop` (`loop`) | **4** | Iterative Loops, Safety Gates, Evals & Debugging |
| `agentic-swarm` (`swarm`) | **1** | Multi-Agent Swarms & Orchestration |
| `agentic-core` (`core`) | **2** | Context, Memory, Workflows & Clean Code |
