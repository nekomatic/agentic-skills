# Examples

Original integration skeletons showing how JVM messaging, resilience, durable workflow,
low-latency buffer, KSP codegen, and AI/MCP patterns from `references/` fit together.
Each folder is a partial source subset -- not a buildable project -- and is never
compiled or executed inside this repository.

| Folder | Pairs with reference |
| --- | --- |
| `kafka_resilience4j_consumer/` | `references/01_kafka_resilience4j.md` |
| `temporal_agrona_workers/` | `references/02_temporal_pekko_agrona.md` |
| `ksp_spring_ai_mcp/` | `references/03_ksp_kotlinpoet_analyzers.md` and `references/05_compose_spring_ai_mcp.md` |

Package names use `com.example.<feature>`. Adjust dependency versions, broker addresses,
and model/MCP SDK coordinates for your host project.
