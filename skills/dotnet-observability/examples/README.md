# Examples

Minimal, original, license-clean `.NET 8--10` source skeletons showing how the
patterns from `references/` wire together. These folders are **partial feature
skeletons** -- not standalone buildable solutions with `.csproj` package pins or
compiled binaries. Copy the needed files into a host project with the matching
NuGet packages and verify compilation/execution there.

| Folder | Pairs with reference |
| --- | --- |
| `serilog_aspnetcore_hardened/` | `01_serilog_templates_bootstrap_and_aspnetcore.md`, `01_serilog_enrichers_destructuring_and_sinks.md` |
| `logger_message_source_gen/` | `02_extensions_logging_and_redaction.md` |
| `opentelemetry_finops/` | `03_opentelemetry_tracing_metrics_and_sampling.md`, `04_health_probes_and_graceful_shutdown.md` |
| `benchmarkdotnet_alloc_suite/` | `05_benchmarkdotnet_and_il_diagnostics.md`, `05_span_data_layout_and_zero_alloc.md` |

All C# examples target `.NET 8`, `.NET 9`, and `.NET 10`, default to `sealed`
types, and avoid unflagged null-forgiving operators.
