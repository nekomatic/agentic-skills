# Examples

Curated, minimal layouts showing how the patterns from `references/` wire
together across instruction files, fail-closed lifecycle hooks, and dual-axis
sandbox configs. Each folder is a focused subset of config/source files -- not a
provider-specific repository.

| Folder | Pairs with reference |
| --- | --- |
| `single_source_repo/` | `references/01_rules_agents_md_single_source.md` and `references/02_rules_budgets_and_hierarchy.md` |
| `fail_closed_hook/` | `references/04_hooks_json_contract_and_exit2.md` and `references/05_hooks_deny_wins_and_trust.md` |
| `workspace_sandbox/` | `references/06_sandbox_dual_axis_and_isolation.md` |

Read each example alongside its paired reference. The reference explains *why*;
the example shows a lint-clean *how* that passes static harness hygiene checks
with zero errors or warnings.

Adjust commands, glob patterns, and hook matchers to match your repository's
toolchain and target providers.
