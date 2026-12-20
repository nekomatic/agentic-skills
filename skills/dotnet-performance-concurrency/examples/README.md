# Examples

Curated MIT-licensed `.NET 8--10` (C# 12--14) source skeletons showing how the
patterns from `references/` wire together end-to-end. Each folder is a **subset
of source files** for one focused subsystem -- not a buildable solution. Drop
the files into an existing `net8.0`, `net9.0`, or `net10.0` project (with the
matching NuGet packages noted below) and adapt the namespaces to your host
project.

All examples follow `internal sealed` defaults, immutable `sealed record` /
`readonly record struct` / `required init` DTOs, explicit `CancellationToken`
propagation, bounded capacities, and zero unflagged `null!`, `default!`, or
`!.` suppressions.

| Folder | Pairs with reference | Packages required |
| --- | --- | --- |
| `pipelines_arraypool_parser/` | `references/01_pooling_span_and_recyclable_streams.md` and `references/02_pipelines_pipereader_and_stringpool.md` | BCL (`System.IO.Pipelines`) |
| `channels_backpressure_worker/` | `references/03_channels_dataflow_and_backpressure.md` and `references/04_lockfree_atomics_and_synchronization.md` | BCL (`System.Threading.Channels`, `Microsoft.Extensions.Hosting.Abstractions`) |
| `simd_vector_accumulate/` | `references/05_simd_vector_tensorprimitives_and_mathnet.md` | `System.Numerics.Tensors` (BCL on `.NET 9+`) |
| `r3_async_disposable_lifetime/` | `references/06_resource_lifetimes_disposable_and_safehandle.md` and `references/07_async_streams_rx_ix_and_r3.md` | `R3` (`1.3.1`) |

Read each example top-to-bottom alongside its paired reference. The reference
explains *why*; the example shows *how the pieces wire together*.

Namespaces use `Example.Perf.<Feature>` for clarity. Adjust to your own root
namespace when copying.
