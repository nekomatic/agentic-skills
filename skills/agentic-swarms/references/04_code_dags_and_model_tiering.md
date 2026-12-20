# Code-Driven DAGs, Typed Schemas & Model Tiering

When orchestration logic itself is deterministic (fanning out over 10+
independent files or modules, map-reduce pipelines, or staged cross-checks),
express the graph in host code rather than natural-language coordinator prompts.

## Staged Pipeline Architecture

```text
Step 1 (fast tier, parallel, JSON schema): extract findings per module
   |
   v
Host Python: deduplicate, sort, enforce caps (0 model tokens)
   |
   v
Step 2 (reasoning tier, single call): synthesize conflicts & recommendations
   |
   v
Step 3 (read-only verifier, JSON schema): validate citations & invariants
```

## Typed JSON `schema` Handoffs

Attach a strict JSON schema to every worker node's return contract so
downstream host code never regex-scrapes free-form prose:

- Validate required keys, enums, and bounded array lengths before advancing.
- Treat schema validation failures as bounded retries (not silent partial
  merges).

## Vendor-Neutral Model Tiering

| Tier | Typical Workload | Cost / Speed |
| --- | --- | --- |
| Fast / light | High-volume extraction, classification, schema checks, short summaries | Lowest / fastest |
| Balanced | Targeted single-module analysis, drafting isolated slices | Moderate |
| High-reasoning | Ambiguous architecture synthesis, complex debugging, final audit | Highest / deepest |

Do not run top-tier reasoning models on trivial extraction or formatting steps.

## Ephemeral Workspace Landing Rule

Whenever parallel editing workers run in isolated `share` or `branch`
workspaces, **merge or export their commits/patches and verify the target
working copy BEFORE killing or deleting the worker**. Tearing down an
ephemeral workspace silently discards unlanded edits.

## Checklist

- [+] Deterministic fan-out implemented in host code, not coordinator chat prose.
- [+] Every stage boundary enforces a typed JSON schema.
- [+] Zero-token host aggregation handles dedupe, sorting, and filtering.
- [+] Model tiers matched deliberately to task difficulty.
- [+] `share`/`branch` edits verified landed prior to worker teardown.
