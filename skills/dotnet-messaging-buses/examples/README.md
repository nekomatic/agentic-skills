# Examples

Curated skeletons showing how the patterns from `references/` wire together across
Aspire, MassTransit, and NATS.Net JetStream. Each folder is a **subset of source
files** for one focused capability -- not a complete runnable solution with brokers.

All snippets target `.NET 9` or `.NET 10` (`C# 13--14`), use `internal sealed`
defaults, immutable `sealed record` contracts, explicit `CancellationToken`, and
zero `null!`/`default!`/`!.`. Do not commit plaintext broker credentials or assume
compilation/execution without restoring packages in an independent host project.

| Folder | Pairs with reference |
| --- | --- |
| `masstransit_outbox_saga/` | `references/02_masstransit_02_efcore_dapper_and_marten_outbox.md` and `references/02_masstransit_05_state_machine_sagas_and_persistence.md` |
| `aspire_apphost_servicedefaults/` | `references/01_aspire_01_apphost_resources_and_service_discovery.md` and `references/01_aspire_02_service_defaults_otel_and_health.md` |
| `nats_jetstream_worker/` | `references/04_nats_02_jetstream_durable_pull_consumers.md` and `references/04_nats_03_native_aot_and_protobuf_serialization.md` |

Read each folder alongside its paired reference. Namespaces use `Contoso.Messaging.*`
for clarity; adjust to your own namespace and pinned package versions before copying.
