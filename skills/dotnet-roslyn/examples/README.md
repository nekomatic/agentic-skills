# Examples

Original, minimal feature skeletons showing how the patterns in `references/`
wire together. Each folder contains a focused subset of source or configuration
files rather than a full buildable solution; pair analyzer, fixer, and generator
skeletons with the `netstandard2.0` `.csproj` baseline described in
`references/00_baseline_tfm_and_packaging.md`.

| Folder | Pairs with reference |
| --- | --- |
| `diagnostic_analyzer/` | `01_core_syntax_semantic_operations.md`, `02_analyzers_diagnostic_descriptors.md` |
| `code_fix_provider/` | `03_codefixes_providers_and_fixall.md` |
| `incremental_generator/` | `04_generators_incremental_pipeline.md`, `04_generators_determinism_and_emission.md`, `04_generators_testing_and_caching.md` |
| `syntax_rewriter/` | `05_rewriters_interceptors_and_transpilers.md` |
| `banned_public_api_ci/` | `02_analyzers_banned_and_public_api.md`, `02_analyzers_editorconfig_and_ci.md` |

All C# examples avoid unflagged `null!`/`default!`/`!.` suppressions, use
`sealed` types, forward `CancellationToken`, and target `netstandard2.0` for
Roslyn components with `.NET 8.0`--`10.0` hosts.
