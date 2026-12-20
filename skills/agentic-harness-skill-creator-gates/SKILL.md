---
name: agentic-harness-skill-creator-gates
description: >-
  Scaffold, validate, and package reusable Agent Skills with bundled Python
  helper scripts (init_skill.py, quick_validate.py, package_skill.py). USE FOR:
  creating new skill directories, choosing degrees of freedom, organizing
  references/scripts/assets bundles, validating frontmatter, and packaging
  distributable skill archives. DO NOT USE FOR: static harness sandbox audits,
  plugin marketplace hygiene gates, or autonomous CI loop safety scanning.
license: MIT
compatibility: "Stack-agnostic / multi-platform"
allowed-tools: "read_file, write_file, edit_file, run_command"
metadata:
  style: gates
  scope: stack-agnostic
---

# Skill Creator & Packaging Gates

Guidance and helper scripts for authoring, validating, and packaging concise,
self-contained Agent Skills aligned with `agentskills.io` standards.

## Bundled Resources

- Complete authoring guide: [references/guide.md](references/guide.md)
- Output formatting patterns: [references/output-patterns.md](references/output-patterns.md)
- Workflow structuring patterns: [references/workflows.md](references/workflows.md)
- Scaffold script: [scripts/init_skill.py](scripts/init_skill.py)
- Quick validator script: [scripts/quick_validate.py](scripts/quick_validate.py)
- Packager script: [scripts/package_skill.py](scripts/package_skill.py)

## Core Principles

### Concise Is Key

The context window is a shared resource. Every line loaded into `SKILL.md`
competes with system prompts, conversation history, and task artifacts. Include
only non-obvious procedural knowledge and concise examples; push deep catalogs
into 1-hop `references/` files.

### Match Degrees of Freedom to Fragility

- **High freedom (text heuristics)**: multiple valid approaches exist and
  context drives the choice.
- **Medium freedom (parameterized templates or scripts)**: a preferred pattern
  exists with safe configuration points.
- **Low freedom (strict scripts, minimal parameters)**: operations are fragile
  or consistency is mandatory.

## Recommended Creation Flow

1. Initialize the skill skeleton with `uv run python scripts/init_skill.py`.
2. Save `SKILL.md` strictly as **UTF-8 without BOM** (so `---` starts at byte `0`
   for JetBrains IDE and `agentskills.io` frontmatter parsers), with canonical
   keys (`name` matching folder, `description` <= 1,024 chars with `USE FOR:` /
   `DO NOT USE FOR:`, zero `<...>` XML tags). Use `SKILL.md.tmpl` for any nested
   template fixtures inside `examples/` or `assets/`.
3. Route deep details to 1-hop `references/*.md` (add `## Contents` when > 150 lines).
4. Validate structure and encoding with `uv run python scripts/quick_validate.py`.
5. Package cleanly with `uv run python scripts/package_skill.py` only after
   validation exits `0`.
