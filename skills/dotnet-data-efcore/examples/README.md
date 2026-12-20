# Examples

Curated original `.NET 8--10` MIT skeletons showing how the patterns from
`references/` wire together for a focused feature. Each folder is a **subset of
source files** -- not a standalone buildable solution (`.csproj` package pins,
host startup, and migrations are omitted or shown minimally in the paired
references).

Apply the baseline rules in `references/00_baseline_net8_to_net10.md`
before adapting any snippet. Every example uses `internal sealed` defaults,
immutable DTOs, explicit `CancellationToken` propagation, and zero unflagged
`null!`, `default!`, or `!.` suppressions.

| Folder | Pairs with reference(s) |
| --- | --- |
| `efcore_spec_compiled/` | `01_efcore_lifetimes_pooling_and_factory.md`, `02_efcore_tracking_projections_and_batching.md`, `03_efcore_interceptors_bulk_and_retries.md`, `04_efcore_specifications_and_repositories.md` |
| `dapper_aot_queries/` | `05_dapper_aot_queries_and_bulkcopy.md` |
| `stj_memorypack_aot/` | `06_stj_source_gen_and_strictness.md`, `07_stj_polymorphism_converters_and_streaming.md`, `08_memorypack_binary_and_streaming.md` |
| `graphql_hotchocolate_dataloader/` | `10_graphql_hotchocolate_and_strawberryshake.md` |

Read each folder top-to-bottom alongside its matching reference. The reference
explains *why*; the example shows *how the pieces fit together*.

Namespaces use `Example.Data.<Feature>` for clarity; adjust to your own
project namespace when adapting.
