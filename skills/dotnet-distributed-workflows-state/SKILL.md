---
name: dotnet-distributed-workflows-state
description: >-
  Design and implement .NET 8-10 distributed workflows, virtual actors, durable
  orchestrations, state machines, and cluster locks using Enterprise Integration
  Patterns, Orleans, Temporal, Dapr, Durable Task, Elsa, Stateless, Akka.NET,
  Hyperion caveats, and Redis fencing locks. USE FOR: grain persistence and
  reminders, deterministic workflow replay, Dapr actors/pubsub/state, Akka.NET
  supervision, scoped FSMs, HybridCache, Data Protection rings, and RedLock or
  fencing-token coordination. DO NOT USE FOR: MassTransit or NATS broker setup,
  YARP config review, or .NET 11+ previews.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12-14); static guidance and reference skeletons"
metadata:
  style: tech
---

# .NET Distributed Workflows, Actors & Cluster State

This skill carries the `.NET 8--10` distributed workflow, actor runtime, state
machine, Enterprise Integration Pattern (EIP), and multi-node coordination knowledge.
It covers Microsoft Orleans, Temporal .NET SDK, Dapr .NET SDK, Durable Task and Elsa,
Stateless FSMs, Akka.NET (with Hyperion serializer caveats), and Redis caching,
Data Protection key rings, and fenced distributed locking.

## How to use this skill

1. Confirm target TFM (`net8.0`, `net9.0`, or `net10.0`), consistency requirements,
   replay/durability semantics, and replica count. Read the **Target baseline and
   safety boundary** and **mental model** below first.
2. Select the single most specific reference file from the **Capability index** and
   read it before writing code.
3. Open the matching folder under `examples/` to see how grain contracts, deterministic
   workflows, and fenced Redis locks wire together end-to-end.
4. Before finishing any workflow or cluster-state task, walk the **Pre-flight checklist**.

Do not guess deterministic replay rules, Dapr component schemas, or actor reentrancy
settings. Validate exact serialization attributes, reminder intervals, and fencing
contracts against the pinned package versions in the target repository.

## Target baseline and safety boundary

- Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12--14`) exclusively; exclude `.NET 11+`.
- Default implementations to `internal sealed`, use immutable state/command records,
  pass explicit `CancellationToken`, and avoid `null!`, `default!`, and `!.`.
- Treat `Hyperion` and any polymorphic binary serializer strictly as legacy wire
  formats for trusted internal boundaries; never expose them to untrusted clients.
- Require TLS, least-privilege ACLs, and encrypted Data Protection key rings in any
  multi-node Redis deployment; require `dapr-api-token` on sidecar callbacks.
- Bundled examples are static reference skeletons only; do not claim compilation or
  cluster execution without running against a real host and backing store.

## Mental model -- five invariants you must hold

1. **Workflow replay must be pure and deterministic.** In Temporal and Durable Task,
   workflow/orchestrator code re-executes from history on recovery. Never call
   `DateTime.UtcNow`, `Guid.NewGuid`, random generators, network I/O, or mutable
   static state directly inside workflow code -- use SDK replay-safe clocks/activities.
2. **Actor turns are single-threaded, but interleaving breaks invariants.** Orleans
   grains and Akka actors protect local state unless marked `[Reentrant]` or calling
   `await` on external I/O. Re-check invariants after `await`, keep grain calls small,
   and never block actor threads synchronously.
3. **Distributed locks are leases, not mutual-exclusion proofs.** GC pauses or network
   partitions can outlive a lock TTL. Always monitor `HandleLostToken`, pass monotonic
   fencing tokens into storage writes, and make writes idempotent.
4. **In-memory state machines are not thread-safe singletons.** `Stateless.StateMachine`
   mutates internal state on `FireAsync`. Scope instances per request/aggregate or
   serialize access behind an actor or `Channel`.
5. **Externalize large payloads and redact telemetry.** Workflow histories and event
   journals degrade rapidly under megabyte blobs. Use claim-check references (S3/Blob)
   for large payloads and never log secrets or PII in actor/workflow traces.

## Capability index

### Enterprise Integration Patterns, Architecture & Rollout
- [01_eip_ref_messaging_outbox_cloud_buses_and_eip.md](references/01_eip_ref_messaging_outbox_cloud_buses_and_eip.md): Compact reference for EIP routing, correlation, outbox/inbox, and sagas.
- [01_eip_ref_yarp_proxies_load_balancing_and_multi_node_state.md](references/01_eip_ref_yarp_proxies_load_balancing_and_multi_node_state.md): Compact reference for YARP proxies, `KnownIPNetworks`, and multi-node state.
- [01_eip_arch_decision_matrix.md](references/01_eip_arch_decision_matrix.md): Decision matrix comparing Orleans, Temporal, Dapr, Durable Task, Elsa, and Akka.NET.
- [01_eip_know_01_transactional_outbox_and_idempotency.md](references/01_eip_know_01_transactional_outbox_and_idempotency.md): Outbox/inbox invariants and deduplication window design.
- [01_eip_know_02_onprem_and_cloud_messaging_buses.md](references/01_eip_know_02_onprem_and_cloud_messaging_buses.md): Trade-offs across broker topologies and delivery guarantees.
- [01_eip_know_03_eip_routing_sagas_and_dlq.md](references/01_eip_know_03_eip_routing_sagas_and_dlq.md): Content-based routing, scatter-gather, correlation IDs, sagas, and DLQs.
- [01_eip_know_04_yarp_reverse_proxy_and_lb.md](references/01_eip_know_04_yarp_reverse_proxy_and_lb.md): YARP routing, transforms, `ForwardedHeaders`, and SSRF allowlists.
- [01_eip_know_05_multi_node_state_redis_and_orleans.md](references/01_eip_know_05_multi_node_state_redis_and_orleans.md): Multi-node cache, session, Data Protection, and actor state strategies.
- [01_eip_know_06_antipatterns_and_ssrf_diffs.md](references/01_eip_know_06_antipatterns_and_ssrf_diffs.md): Open-proxy SSRF, spoofed forwarded headers, and dual-write diffs.
- [01_eip_rollout_phase_checklists.md](references/01_eip_rollout_phase_checklists.md): Staged distributed rollout, canary, and rollback verification checklists.
- [01_eip_style_style_rules.md](references/01_eip_style_style_rules.md): RFC 2119 style rules for distributed contracts, correlation, and error handling.

### Microsoft Orleans (Virtual Actors, Persistence & Reminders)
- [02_orleans_01_grains_interfaces_and_clustering.md](references/02_orleans_01_grains_interfaces_and_clustering.md): Grain interfaces, `[GenerateSerializer]`, silo clustering, and membership tables.
- [02_orleans_02_persistence_journaling_and_reminders.md](references/02_orleans_02_persistence_journaling_and_reminders.md): `IPersistentState`, event journaling, timers vs durable reminders.
- [02_orleans_03_orleans_streams_and_messaging.md](references/02_orleans_03_orleans_streams_and_messaging.md): Implicit/explicit Orleans streams and backpressure sizing.
- [02_orleans_04_durable_workflows_and_external_effects.md](references/02_orleans_04_durable_workflows_and_external_effects.md): Orchestrating external side effects safely across grain activations.
- [02_orleans_05_durable_jobs_migration_and_diagnostics.md](references/02_orleans_05_durable_jobs_migration_and_diagnostics.md): State schema versioning, grain migrations, and silo diagnostics.
- [02_orleans_06_tls_and_secure_dashboard.md](references/02_orleans_06_tls_and_secure_dashboard.md): Mutual TLS between silos and securing the Orleans dashboard.
- [02_orleans_07_cloud_hosting_aws_firestore_and_blazor.md](references/02_orleans_07_cloud_hosting_aws_firestore_and_blazor.md): Cloud clustering providers and connecting web/Blazor frontends.
- [02_orleans_08_antipatterns_and_reentrancy_diffs.md](references/02_orleans_08_antipatterns_and_reentrancy_diffs.md): Reentrancy bugs, blocking grain calls, and serialization anti-patterns.

### Temporal .NET SDK (Deterministic Workflows & Activities)
- [03_temporal_01_workflows_activities_and_hosting.md](references/03_temporal_01_workflows_activities_and_hosting.md): `[Workflow]`, `[Activity]`, worker hosting, task queues, and retry policies.
- [03_temporal_02_deterministic_replay_and_versioning.md](references/03_temporal_02_deterministic_replay_and_versioning.md): Replay determinism invariants, `Workflow.Patched`, and safe upgrades.
- [03_temporal_03_s3_claim_check_payload_driver.md](references/03_temporal_03_s3_claim_check_payload_driver.md): Claim-check payload codecs keeping workflow history compact.
- [03_temporal_04_aws_lambda_secrets_and_cloudrun_auth.md](references/03_temporal_04_aws_lambda_secrets_and_cloudrun_auth.md): Serverless workers, secrets hygiene, and Cloud Run / mTLS auth.
- [03_temporal_05_opentelemetry_and_diagnostics.md](references/03_temporal_05_opentelemetry_and_diagnostics.md): Replay-safe tracing interceptors and Temporal metrics.
- [03_temporal_06_workflow_streams_and_system_nexus.md](references/03_temporal_06_workflow_streams_and_system_nexus.md): Queries, signals, updates, and cross-namespace Nexus patterns.
- [03_temporal_07_antipatterns_replay_and_pii_diffs.md](references/03_temporal_07_antipatterns_replay_and_pii_diffs.md): Non-deterministic replay failures and PII payload diffs.

### Dapr .NET SDK (Pub/Sub, State, Actors & Workflows)
- [04_dapr_01_pubsub_cloudevents_and_cel_routing.md](references/04_dapr_01_pubsub_cloudevents_and_cel_routing.md): CloudEvents pub/sub, CEL topic routing, and `dapr-api-token` auth.
- [04_dapr_02_state_management_and_distributed_lock.md](references/04_dapr_02_state_management_and_distributed_lock.md): ETag concurrency, bulk state queries, and Dapr lock building blocks.
- [04_dapr_03_classic_and_generated_actors.md](references/04_dapr_03_classic_and_generated_actors.md): Classic and source-generated Dapr actors, timers, and reminders.
- [04_dapr_04_actor_next_and_native_aot.md](references/04_dapr_04_actor_next_and_native_aot.md): Next-gen Dapr actors and Native AOT JSON serialization.
- [04_dapr_05_secrets_cryptography_and_binarystore.md](references/04_dapr_05_secrets_cryptography_and_binarystore.md): Dapr secret stores, envelope encryption, and binary payload handling.
- [04_dapr_06_jobs_scheduling_and_workflows.md](references/04_dapr_06_jobs_scheduling_and_workflows.md): Dapr Jobs API and durable workflow authoring.
- [04_dapr_07_hosting_aspnetcore_ai_and_vector.md](references/04_dapr_07_hosting_aspnetcore_ai_and_vector.md): ASP.NET Core hosting integration and conversation/AI building blocks.
- [04_dapr_08_antipatterns_and_sidecar_security_diffs.md](references/04_dapr_08_antipatterns_and_sidecar_security_diffs.md): Missing sidecar tokens, raw header logs, and state race diffs.

### Durable Task Framework & Elsa Workflows
- [05_durable_elsa_01_durabletask_orchestrators_entities_and_events.md](references/05_durable_elsa_01_durabletask_orchestrators_entities_and_events.md): Orchestrators, entities, sub-orchestrations, and external event waits.
- [05_durable_elsa_02_durabletask_versioning_and_eternal_migration.md](references/05_durable_elsa_02_durabletask_versioning_and_eternal_migration.md): Versioning active orchestrations and `ContinueAsNew` eternal loops.
- [05_durable_elsa_03_durabletask_large_payloads_schedules_and_tracing.md](references/05_durable_elsa_03_durabletask_large_payloads_schedules_and_tracing.md): Large payload offloading, schedules, and replay-safe tracing.
- [05_durable_elsa_04_durabletask_unit_tests_and_history_export.md](references/05_durable_elsa_04_durabletask_unit_tests_and_history_export.md): Unit-testing orchestrators and inspecting exported replay histories.
- [05_durable_elsa_05_elsa_workbench_activities_and_persistence.md](references/05_durable_elsa_05_elsa_workbench_activities_and_persistence.md): Elsa workflows, custom activities, designer studio, and EF persistence.
- [05_durable_elsa_06_elsa_auth_filters_and_multitenancy.md](references/05_durable_elsa_06_elsa_auth_filters_and_multitenancy.md): Securing Elsa HTTP triggers, approval endpoints, and tenant isolation.
- [05_durable_elsa_07_antipatterns_approval_auth_and_expression_diffs.md](references/05_durable_elsa_07_antipatterns_approval_auth_and_expression_diffs.md): Unauthenticated approvals and unsafe expression evaluation diffs.

### Stateless FSM, Akka.NET & Hyperion Wire Caveats
- [06_actors_fsm_01_stateless_scoped_fsm_and_guards.md](references/06_actors_fsm_01_stateless_scoped_fsm_and_guards.md): Scoped `Stateless.StateMachine`, guard clauses, and async transitions.
- [06_actors_fsm_02_stateless_json_serialization_and_export.md](references/06_actors_fsm_02_stateless_json_serialization_and_export.md): Persisting FSM state safely and exporting DOT/Mermaid graphs.
- [06_actors_fsm_03_akka_actors_hosting_and_aspnetcore.md](references/06_actors_fsm_03_akka_actors_hosting_and_aspnetcore.md): `Akka.Hosting` with ASP.NET Core DI and typed actor references.
- [06_actors_fsm_04_akka_fault_tolerance_and_supervision.md](references/06_actors_fsm_04_akka_fault_tolerance_and_supervision.md): Supervision strategies, restart backoffs, and death-watch lifecycles.
- [06_actors_fsm_05_akka_streams_tcp_and_killswitches.md](references/06_actors_fsm_05_akka_streams_tcp_and_killswitches.md): Backpressured Akka.Streams pipelines and graceful kill switches.
- [06_actors_fsm_06_akka_persistence_custom_journal_and_cluster.md](references/06_actors_fsm_06_akka_persistence_custom_journal_and_cluster.md): Akka.Persistence event sourcing, snapshots, and cluster sharding.
- [06_actors_fsm_07_antipatterns_thread_safety_and_diffs.md](references/06_actors_fsm_07_antipatterns_thread_safety_and_diffs.md): Singleton FSM races and blocking actor Receive diffs.
- [06_hyperion_guide.md](references/06_hyperion_guide.md): Hyperion polymorphic serializer mechanics, security boundaries, and Akka.NET migration caveats.

### Redis Caching, Data Protection & Distributed Locks
- [07_redis_locks_01_multiplexer_tls_acl_and_resp3.md](references/07_redis_locks_01_multiplexer_tls_acl_and_resp3.md): Singleton `IConnectionMultiplexer`, TLS, least-privilege ACLs, and RESP3.
- [07_redis_locks_02_client_side_caching_and_transactions.md](references/07_redis_locks_02_client_side_caching_and_transactions.md): Client-side invalidation, optimistic `Condition` transactions, and batching.
- [07_redis_locks_03_streams_pubsub_and_keyspace_events.md](references/07_redis_locks_03_streams_pubsub_and_keyspace_events.md): Redis Streams consumer groups vs ephemeral pub/sub and keyspace events.
- [07_redis_locks_04_scripting_lua_and_rate_limiting.md](references/07_redis_locks_04_scripting_lua_and_rate_limiting.md): Atomic Lua scripts and cluster-wide sliding-window rate limiters.
- [07_redis_locks_05_timeouts_threadtheft_and_maintenance.md](references/07_redis_locks_05_timeouts_threadtheft_and_maintenance.md): Diagnosing StackExchange.Redis timeouts, thread-pool starvation, and failover.
- [07_redis_locks_06_hybridcache_dataprotection_and_vectorsets.md](references/07_redis_locks_06_hybridcache_dataprotection_and_vectorsets.md): `.NET 9/10` `HybridCache`, encrypted Data Protection key rings, and vector sets.
- [07_redis_locks_07_distributedlock_providers_and_fencing.md](references/07_redis_locks_07_distributedlock_providers_and_fencing.md): `DistributedLock` providers, `HandleLostToken`, and DB fencing tokens.
- [07_redis_locks_08_antipatterns_and_splitbrain_diffs.md](references/07_redis_locks_08_antipatterns_and_splitbrain_diffs.md): Split-brain locks, unencrypted key rings, and plaintext Redis diffs.

## Common task playbooks

- **Build stateful virtual actors with periodic recovery**: Read `02_orleans_01_grains_interfaces_and_clustering.md` and `02_orleans_02_persistence_journaling_and_reminders.md`, then inspect `examples/orleans_grain_reminder/`.
- **Author a replay-safe long-running workflow**: Read `03_temporal_01_workflows_activities_and_hosting.md` and `03_temporal_02_deterministic_replay_and_versioning.md`, then inspect `examples/temporal_deterministic_workflow/`.
- **Guard critical writes across replicas with Redis + fencing**: Read `07_redis_locks_01_multiplexer_tls_acl_and_resp3.md` and `07_redis_locks_07_distributedlock_providers_and_fencing.md`, then inspect `examples/redis_fencing_lock_outbox/`.
- **Evaluate workflow/actor engines**: Start with `01_eip_arch_decision_matrix.md` and `assets/adr-template.md`.
- **Replace legacy `Hyperion` serialization**: Read `06_hyperion_guide.md` and plan an explicit schema-versioned serializer (`System.Text.Json`, Protobuf, or STJ source-gen).

## Pre-flight checklist before declaring work done

- [ ] Target TFM is `net8.0`, `net9.0`, or `net10.0` (zero `.NET 11+`).
- [ ] Workflow/orchestrator bodies contain zero non-deterministic calls (`DateTime.UtcNow`, `Guid.NewGuid`, `Random`, direct I/O).
- [ ] Active workflow changes use explicit versioning (`Workflow.Patched`, `ContinueAsNew`, or task-queue pinning).
- [ ] Orleans grains declare `[GenerateSerializer]` and avoid `[Reentrant]` unless post-`await` invariants are re-verified.
- [ ] Dapr subscribe endpoints enforce `dapr-api-token` and use ETag optimistic concurrency on state updates.
- [ ] `Stateless.StateMachine` is never registered as a singleton; state is scoped or serialized.
- [ ] `Hyperion` is restricted to trusted internal boundaries only (never exposed to untrusted external inputs).
- [ ] Redis uses a DI singleton `IConnectionMultiplexer` with TLS + ACLs, and Data Protection keys are encrypted via `ProtectKeysWith*`.
- [ ] Distributed locks monitor `HandleLostToken` and pair with monotonic DB fencing tokens and idempotent writes.
- [ ] `ForwardedHeaders` uses `KnownIPNetworks` (not obsolete `KnownNetworks` `ASPDEPR005`) with explicit proxy CIDRs and `ForwardLimit`.

## Conventions used across this skill

- "EIP" = Enterprise Integration Patterns (routing, correlation, scatter-gather, claim-check, saga, DLQ).
- "Fencing token" = monotonically increasing version stored/checked by the target database on every guarded write.
- "Reminder" = persistent scheduled callback surviving actor deactivation or silo restart (unlike in-memory timers).
- Examples target `.NET 8--10` with nullable enabled, `internal sealed` defaults, and explicit `CancellationToken`.

## Where to look inside this skill

- `references/` -- 57 category-prefixed deep dives (`01_eip_*`, `02_orleans_*`, `03_temporal_*`, `04_dapr_*`, `05_durable_elsa_*`, `06_actors_fsm_*`, `06_hyperion_*`, `07_redis_locks_*`).
- `assets/adr-template.md` -- ADR template for capturing distributed workflow/state choices.
- `examples/README.md` -- index pairing each original `.NET 8--10` skeleton with its reference doc.
- `examples/orleans_grain_reminder/` -- persistent grain state, `[GenerateSerializer]`, and durable reminder handler.
- `examples/temporal_deterministic_workflow/` -- replay-safe Temporal workflow orchestrating idempotent activities.
- `examples/redis_fencing_lock_outbox/` -- DI-injected `IConnectionMultiplexer` + `IDistributedLockProvider` with `HandleLostToken` and DB fencing check.
