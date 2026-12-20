# Examples

Curated, minimal plugin bundles showing how the patterns from `references/`
wire together cleanly across providers. Each folder is a lint-clean structural
skeleton -- not a published plugin package.

| Folder | Pairs with reference |
| --- | --- |
| `multi_harness_plugin/` | `references/01_manifests_canonical_anatomy.md`, `references/02_manifests_five_provider_matrix.md`, `references/03_portability_paths_and_budgets.md`, and `references/04_security_hooks_mcp_and_trust.md` |
| `team_marketplace/` | `references/05_distribution_marketplaces_and_migration.md` |

Read each example alongside its paired reference. The reference explains *why*;
the example shows a portable *how* that passes static plugin hygiene checks
with zero errors or warnings.

Replace `example-team` namespaces, server commands, and pinned repository
references with your own before publishing.
