# 03. `Celery` Hardening, EIP Channels & Graceful Drain

## Contents

- [1. `Celery` Security & Task Reliability](#1-celery-security--task-reliability)
- [2. Outbox / Inbox / DLQ & EIP Channel Isolation](#2-outbox--inbox--dlq--eip-channel-isolation)
- [3. Graceful `SIGTERM` Drain](#3-graceful-sigterm-drain)
- [4. Anti-Patterns & Checklist](#4-anti-patterns--checklist)

## 1. `Celery` Security & Task Reliability

- **Lock serialization to JSON only**: `accept_content = ["json"]`,
  `task_serializer = "json"`, `result_serializer = "json"`
  (`DEFAULT_ACCEPT_CONTENT`). Never enable `pickle` (arbitrary RCE vector).
- Enable `task_acks_late = True` and `task_reject_on_worker_lost = True`
  (**requires idempotent handlers**).
- Configure bounded `max_retries` (with exponential backoff + jitter),
  `task_soft_time_limit` (graceful cleanup), and `task_time_limit` (hard kill)
  so hung tasks cannot starve worker slots indefinitely.

## 2. Outbox / Inbox / DLQ & EIP Channel Isolation

Pair every broker with atomic **Transactional Outbox** publishing, persistent
**Idempotent Inbox** deduplication, strict typed ingress validation
(`extra="forbid"`, `serde`, `System.Text.Json`), and **Dead-Letter Queues**.

| EIP Channel Pattern | Rule |
| --- | --- |
| Point-to-Point vs. Pub-Sub | Point-to-Point for commands/work queues; Pub-Sub for domain events |
| `Datatype Channel` | Separate incompatible message types onto dedicated typed channels |
| `Invalid Message` & `Dead Letter` | Route malformed schemas to Invalid Message immediately; exhausted retries to DLQ |
| `Channel Adapter` & `Messaging Bridge` | Isolate legacy/proprietary systems behind adapters; connect distinct brokers via bridges |
| Naming & Monitoring | Name channels after message type/purpose; monitor queue depth & throughput |

## 3. Graceful `SIGTERM` Drain

On `SIGTERM`: stop accepting new HTTP requests and stop pulling new broker
messages, finish and ack in-flight work within a bounded grace window strictly
below the orchestrator's `terminationGracePeriodSeconds` / `TimeoutStopSec`,
cancel stragglers cleanly, and close broker connections.

## 4. Anti-Patterns & Checklist

- `[-]` `pickle` enabled in Celery `accept_content`.
- `[-]` Missing soft/hard task time limits or auto-ack before durable commit.
- `[-]` Abrupt shutdown dropping in-flight acks.
- `[+]` JSON-only Celery + `acks_late` + capped retries + soft/hard limits.
- `[+]` Outbox/Inbox/DLQ + typed channels + graceful `SIGTERM` drain.
