---
name: dotnet-messaging-buses
description: >-
  Build, configure, and debug .NET 8-10 messaging buses, transactional outboxes,
  sagas, and Aspire AppHost orchestration across MassTransit, Rebus, NServiceBus,
  Paramore.Brighter, NATS.Net JetStream, AWS SQS/SNS, Azure Service Bus, and GCP
  Pub/Sub. USE FOR: message consumers, EF Core or Marten outboxes, state-machine
  sagas, courier routing slips, JetStream durable pull consumers, cloud queue
  subscribers, Aspire ServiceDefaults, and hosting integration tests. DO NOT USE
  FOR: Orleans or Temporal actors and workflows, Redis locking, reverse proxies,
  or .NET 11+ previews.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12-14); static guidance and reference skeletons"
metadata:
  style: tech
---

# .NET Messaging Buses & Aspire Orchestration

This skill carries the `.NET 8--10` messaging bus, transactional outbox, saga, and
Aspire orchestration knowledge needed to build reliable event-driven services. It
covers Aspire AppHost and ServiceDefaults, MassTransit, Rebus, NServiceBus,
Paramore.Brighter with Darker, NATS.Net JetStream, AWS SQS/SNS, Azure Service Bus,
and Google Cloud Pub/Sub.

## How to use this skill

1. Confirm the target framework (`net8.0`, `net9.0`, or `net10.0`), broker transport,
   and durability guarantees required by the workload. Read the **Target baseline and
   licensing boundary** and **mental model** below before choosing packages.
2. Pick the single most specific file from the **Capability index** and read it before
   editing. Do not bulk-read every reference file.
3. For end-to-end wiring shapes -- how DI registration, outbox persistence, sagas,
   AppHost resources, and consumers line up -- open the matching folder under `examples/`.
4. Before declaring any messaging or Aspire task done, walk the **Pre-flight checklist**.

Do not invent transport-specific APIs, package versions, or license terms. Verify
MassTransit major-version licensing, NServiceBus commercial terms, and cloud SDK
authentication requirements against the pinned package versions in the target repo.

## Target baseline and licensing boundary

- Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12--14`) exclusively; reject `.NET 11+`
  and preview-only language features.
- Default application services and consumers to `internal sealed`, use immutable
  message contracts (`sealed record` or `readonly record struct`), avoid `null!`,
  `default!`, and null-forgiving `!.` operators, and pass explicit `CancellationToken`.
- Keep all credentials, broker URIs, signing keys, and NATS NKey seeds out of source
  code and `appsettings.json`. Use Managed Identity, IAM roles, Aspire parameters,
  or secret stores.
- Verify license compatibility before upgrading `MassTransit` (check pinned major
  version terms), `NServiceBus` (commercial), or `Rebus` (MIT core, paid add-ons).
- Examples are static reference skeletons only; do not claim compilation or broker
  execution without running against a real host project and broker.

## Mental model -- five invariants you must hold

1. **No dual writes without a transactional outbox.** Calling `SaveChangesAsync` and
   then `PublishAsync` directly creates a crash window where DB state commits and the
   message vanishes (or vice versa). Record outgoing messages inside the same DB
   transaction via an outbox table/interceptor and relay asynchronously.
2. **At-least-once delivery demands idempotent consumers.** Brokers redeliver on
   timeout, rebalance, or relay restart. Deduplicate via an inbox table keyed by
   message ID or natural business key with a unique constraint inside the transaction.
3. **Never ack a failed message into oblivion.** Swallowing exceptions and acking
   silently destroys data. Retry transient failures with jittered backoff, classify
   permanent failures immediately, and route poison messages to a dead-letter queue.
4. **Core pub/sub is not durable messaging.** Core NATS pub/sub and unpersisted in-memory
   sagas drop messages on disconnect or restart. Use JetStream durable pull consumers
   and database-backed saga persistence whenever durability is required.
5. **Aspire orchestrates topology and defaults, not business secrets.** Keep
   `AppHost` graphs declarative with explicit wait/health dependencies and attach
   `ServiceDefaults` for OpenTelemetry, health checks, resilience, and discovery.

## Capability index

### Aspire AppHost, ServiceDefaults & Modern C# Setup
- [01_aspire_01_apphost_resources_and_service_discovery.md](references/01_aspire_01_apphost_resources_and_service_discovery.md): AppHost resource graphs, parameters, persistent lifetimes, and service discovery wiring.
- [01_aspire_02_service_defaults_otel_and_health.md](references/01_aspire_02_service_defaults_otel_and_health.md): ServiceDefaults OpenTelemetry exporters, standard resilience handlers, and health endpoints.
- [01_aspire_03_aspire_hosting_testing.md](references/01_aspire_03_aspire_hosting_testing.md): Integration testing with `DistributedApplicationTestingBuilder` and resource readiness waits.
- [01_aspire_04_testcontainers_mailpit_and_emulators.md](references/01_aspire_04_testcontainers_mailpit_and_emulators.md): Local Mailpit, storage/queue emulators, and container resource configuration in AppHost.
- [01_aspire_05_workers_akka_and_messaging.md](references/01_aspire_05_workers_akka_and_messaging.md): Orchestrating background workers, actor hosts, and messaging brokers in Aspire.
- [01_aspire_06_blazor_and_client_integration.md](references/01_aspire_06_blazor_and_client_integration.md): Wiring frontend clients and typed HTTP clients through Aspire service discovery.
- [01_aspire_07_aspire_start_isolated_and_cli.md](references/01_aspire_07_aspire_start_isolated_and_cli.md): Isolated Aspire runs, random port assignment, and CLI workflows for CI/local dev.
- [01_aspire_08_antipatterns_and_secret_diffs.md](references/01_aspire_08_antipatterns_and_secret_diffs.md): Hardcoded credentials, missing health waits, and Aspire secret-handling anti-patterns.
- [01_aspire_know_01_aspire_apphost_and_servicedefaults.md](references/01_aspire_know_01_aspire_apphost_and_servicedefaults.md): Architecture rationale for AppHost composition and shared ServiceDefaults.
- [01_aspire_know_02_aspire_testing_and_isolated_runs.md](references/01_aspire_know_02_aspire_testing_and_isolated_runs.md): Trade-offs for isolated Aspire test harnesses and resource lifetime reuse.
- [01_aspire_know_03_csharp14_idioms_and_pitfalls.md](references/01_aspire_know_03_csharp14_idioms_and_pitfalls.md): Modern C# 12-14 idioms (`field`, extension members, collection expressions) and pitfalls.
- [01_aspire_know_04_slnx_cpm_and_file_based_apps.md](references/01_aspire_know_04_slnx_cpm_and_file_based_apps.md): `.slnx` solution files, Central Package Management (`Directory.Packages.props`), and single-file apps.
- [01_aspire_know_05_antipatterns_and_hygiene_diffs.md](references/01_aspire_know_05_antipatterns_and_hygiene_diffs.md): Package-pinning, solution hygiene, and modern C# anti-pattern diffs.
- [01_aspire_ref_01_aspire_apphost_and_testing.md](references/01_aspire_ref_01_aspire_apphost_and_testing.md): Compact lookup for Aspire AppHost and testing patterns.
- [01_aspire_ref_02_csharp14_slnx_and_cpm.md](references/01_aspire_ref_02_csharp14_slnx_and_cpm.md): Compact lookup for C# 14, `.slnx`, and CPM configuration.

### MassTransit Consumers, Outbox, Sagas & Courier
- [02_masstransit_01_bus_config_and_consumers.md](references/02_masstransit_01_bus_config_and_consumers.md): Bus registration, typed consumers, endpoint naming, and retry middleware.
- [02_masstransit_02_efcore_dapper_and_marten_outbox.md](references/02_masstransit_02_efcore_dapper_and_marten_outbox.md): Transactional outbox and inbox configuration across EF Core, Dapper, and Marten.
- [02_masstransit_03_sql_transport_postgres_and_sqlserver.md](references/02_masstransit_03_sql_transport_postgres_and_sqlserver.md): Brokerless SQL transport setup on PostgreSQL and SQL Server.
- [02_masstransit_04_transports_rmq_asb_sqs_kafka_eventhub.md](references/02_masstransit_04_transports_rmq_asb_sqs_kafka_eventhub.md): Configuring RabbitMQ, Azure Service Bus, Amazon SQS, Kafka, and Event Hubs transports.
- [02_masstransit_05_state_machine_sagas_and_persistence.md](references/02_masstransit_05_state_machine_sagas_and_persistence.md): `MassTransitStateMachine` correlation, scheduling, and durable saga repositories.
- [02_masstransit_06_courier_routing_slips_and_compensation.md](references/02_masstransit_06_courier_routing_slips_and_compensation.md): Courier routing slips, activities, arguments, logs, and compensating rollbacks.
- [02_masstransit_07_encryption_audit_and_observability.md](references/02_masstransit_07_encryption_audit_and_observability.md): Message payload encryption, audit stores, and OpenTelemetry tracing headers.
- [02_masstransit_08_antipatterns_licensing_and_diffs.md](references/02_masstransit_08_antipatterns_licensing_and_diffs.md): Licensing verification, dual-write fixes, and MassTransit anti-pattern diffs.

### Rebus, NServiceBus & Paramore.Brighter
- [03_rebus_guide.md](references/03_rebus_guide.md): Rebus bus configuration, handlers, saga data, retries, and SQL/RabbitMQ/Azure transports.
- [03_nservicebus_guide.md](references/03_nservicebus_guide.md): NServiceBus endpoints, routing, sagas, recoverability policies, and outbox configuration.
- [03_brighter_guide.md](references/03_brighter_guide.md): Paramore.Brighter command processor, Russian-doll handler pipelines, policy registries, Darker queries, and outbox posting.

### NATS.Net Core, JetStream & Micro Services
- [04_nats_01_core_pubsub_headers_and_queue_groups.md](references/04_nats_01_core_pubsub_headers_and_queue_groups.md): Core NATS publish/subscribe, headers, request-reply, and queue group load balancing.
- [04_nats_02_jetstream_durable_pull_consumers.md](references/04_nats_02_jetstream_durable_pull_consumers.md): JetStream streams, durable pull consumers, explicit acks, redelivery, and backoff.
- [04_nats_03_native_aot_and_protobuf_serialization.md](references/04_nats_03_native_aot_and_protobuf_serialization.md): Native AOT-safe serializers with System.Text.Json source generation and Protobuf.
- [04_nats_04_kv_store_watcher_and_object_store.md](references/04_nats_04_kv_store_watcher_and_object_store.md): JetStream Key-Value buckets, live watchers, optimistic revisions, and Object Store.
- [04_nats_05_nats_micro_services.md](references/04_nats_05_nats_micro_services.md): NATS Micro service endpoints, discovery, stats, and graceful shutdown.
- [04_nats_06_tls_first_nkeys_and_auth.md](references/04_nats_06_tls_first_nkeys_and_auth.md): TLS-first connections, NKeys, JWT decentralized auth, and secret hygiene.
- [04_nats_07_opentelemetry_and_blazor_client.md](references/04_nats_07_opentelemetry_and_blazor_client.md): Distributed trace propagation across NATS headers and client integration patterns.
- [04_nats_08_antipatterns_and_durability_diffs.md](references/04_nats_08_antipatterns_and_durability_diffs.md): Core-vs-JetStream mistakes, missing ack timeouts, and durability diffs.

### Cloud Messaging (AWS SQS/SNS, Azure Service Bus, GCP Pub/Sub)
- [05_cloud_01_sqs_sns_publisher_and_subscriber.md](references/05_cloud_01_sqs_sns_publisher_and_subscriber.md): Amazon SQS/SNS publishers, FIFO deduplication, and `AWS.Messaging` subscriber patterns.
- [05_cloud_02_lambda_serverless_messaging.md](references/05_cloud_02_lambda_serverless_messaging.md): Partial batch failure reporting (`SQSBatchResponse`) and Lambda consumer sizing.
- [05_cloud_03_polly_backoff_and_retry_policies.md](references/05_cloud_03_polly_backoff_and_retry_policies.md): Polly v8 jittered exponential backoff, circuit breakers, and visibility timeouts.
- [05_cloud_04_opentelemetry_and_aspire_apphost.md](references/05_cloud_04_opentelemetry_and_aspire_apphost.md): Cloud messaging trace propagation and local emulator wiring inside Aspire AppHost.
- [05_cloud_05_azure_service_bus_managed_identity_and_gcp.md](references/05_cloud_05_azure_service_bus_managed_identity_and_gcp.md): Azure Service Bus with `DefaultAzureCredential`, sessions, and GCP Pub/Sub pull/push patterns.
- [05_cloud_06_antipatterns_and_header_logging_diffs.md](references/05_cloud_06_antipatterns_and_header_logging_diffs.md): Raw header PII logging, visibility-timeout races, and cloud messaging diffs.

## Common task playbooks

- **Add a durable command/event flow with EF Core**: Read `02_masstransit_02_efcore_dapper_and_marten_outbox.md` and `02_masstransit_05_state_machine_sagas_and_persistence.md`, then inspect `examples/masstransit_outbox_saga/`.
- **Stand up local multi-service dev and testing**: Read `01_aspire_01_apphost_resources_and_service_discovery.md`, `01_aspire_02_service_defaults_otel_and_health.md`, and `01_aspire_03_aspire_hosting_testing.md`, then inspect `examples/aspire_apphost_servicedefaults/`.
- **Build an AOT-friendly NATS JetStream worker**: Read `04_nats_02_jetstream_durable_pull_consumers.md`, `04_nats_03_native_aot_and_protobuf_serialization.md`, and `04_nats_06_tls_first_nkeys_and_auth.md`, then inspect `examples/nats_jetstream_worker/`.
- **Wire cloud queues without static keys**: Read `05_cloud_01_sqs_sns_publisher_and_subscriber.md`, `05_cloud_02_lambda_serverless_messaging.md`, and `05_cloud_05_azure_service_bus_managed_identity_and_gcp.md`.
- **Choose between Brighter, Rebus, NServiceBus, and MassTransit**: Compare `02_masstransit_08_antipatterns_licensing_and_diffs.md`, `03_rebus_guide.md`, `03_nservicebus_guide.md`, and `03_brighter_guide.md` against team licensing, SQL transport needs, and saga complexity.

## Pre-flight checklist before declaring work done

- [ ] Target TFM is `net8.0`, `net9.0`, or `net10.0` (zero `.NET 11+` or preview syntax).
- [ ] Every DB write + event publish path uses a transactional outbox (or explicit CDC relay) instead of a dual write.
- [ ] Every consumer is idempotent under duplicate delivery and forwards `CancellationToken` to all async I/O.
- [ ] Failed messages retry with jittered backoff and dead-letter after max attempts; zero unconditional ack inside `catch`.
- [ ] Saga state is persisted durably with optimistic concurrency or row locking; correlation IDs are validated.
- [ ] Core NATS is never assumed durable; JetStream pull consumers specify durable names, explicit ack policy, and `MaxDeliver`.
- [ ] Cloud transports use Managed Identity / IAM roles / TLS-first NKeys -- zero static broker keys or raw header PII logging.
- [ ] Aspire `AppHost` wires `WaitFor` readiness checks and parameters without committing plaintext secrets.
- [ ] Message contracts are immutable `sealed record` types; internal handlers/workers use `internal sealed` with zero `null!`/`default!`/`!.`.
- [ ] Pinned package licenses (`MassTransit`, `NServiceBus`, `Rebus` add-ons) are explicitly confirmed.

## Conventions used across this skill

- "Outbox" = persisting outgoing integration messages in the same local DB transaction as domain state changes.
- "Inbox" = tracking processed message IDs inside the consumer's local DB transaction for idempotent handling.
- "DLQ" / "DLX" = dead-letter queue or exchange holding poison messages that exhausted retries.
- Code samples target `.NET 8--10` with nullable reference types enabled, explicit `CancellationToken`, and `internal sealed` defaults where frameworks allow.

## Where to look inside this skill

- `references/` -- 40 category-prefixed deep dives (`01_aspire_*`, `02_masstransit_*`, `03_rebus_*`/`03_nservicebus_*`/`03_brighter_*`, `04_nats_*`, `05_cloud_*`).
- `examples/README.md` -- index pairing each original `.NET 8--10` example skeleton with its reference doc.
- `examples/masstransit_outbox_saga/` -- EF Core outbox setup, idempotent consumer, and `MassTransitStateMachine` saga.
- `examples/aspire_apphost_servicedefaults/` -- declarative Aspire `AppHost` graph plus `ServiceDefaults` OTel, health, and resilience extensions.
- `examples/nats_jetstream_worker/` -- Native AOT-safe `System.Text.Json` serializer and durable JetStream pull consumer worker.
