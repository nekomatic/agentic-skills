# 04. `async-nats` JetStream: Pull Backpressure & Retention

## Contents

- [1. Pull-Consumer Backpressure & Explicit Acknowledgments](#1-pull-consumer-backpressure--explicit-acknowledgments)
- [2. Bounded Stream Retention & Deduplication](#2-bounded-stream-retention--deduplication)
- [3. Idempotency, Bounded Retries & DLQ Routing](#3-idempotency-bounded-retries--dlq-routing)
- [4. Anti-Patterns](#4-anti-patterns)
- [5. Checklist](#5-checklist)

## 1. Pull-Consumer Backpressure & Explicit Acknowledgments

Use JetStream **pull consumers** (`Stream` / `StreamBuilder`) so workers fetch
message batches strictly at their actual processing capacity. Unlike push
consumers that can flood slow workers, pull mode delivers natural end-to-end
backpressure.

Choose acknowledgment mode intentionally per message criticality:

- **`ack()`**: standard completion once local side effects and durable writes
  succeed.
- **`double_ack()`**: when downstream state transitions require server-side
  confirmation that the ack was persisted before continuing (reduces duplicate
  side effects across broker failovers).
- **`AckKind::Nak`** (with optional delay): fast explicit redelivery on
  transient dependency failures instead of waiting for `ack_wait` expiry.
- **`AckKind::Term`**: stop redelivery immediately for permanently malformed
  messages after forwarding to a dead-letter queue (DLQ).

Keep `max_ack_pending` bounded so in-flight memory per worker stays predictable.

## 2. Bounded Stream Retention & Deduplication

Set explicit caps on **every** JetStream stream at creation time:

- **`max_bytes`**: hard broker disk/memory storage cap.
- **`max_messages`** / **`max_messages_per_subject`**: cardinality cap preventing
  unbounded key-space growth.
- **`max_age`**: time-based retention bound.
- **`duplicate_window`**: server-side deduplication window matching producer
  retry duration (paired with deterministic `Nats-Msg-Id` headers).

Unbounded retention converts a downstream consumer outage or retry storm into a
full broker disk outage affecting unrelated tenants.

## 3. Idempotency, Bounded Retries & DLQ Routing

JetStream provides at-least-once delivery. Design every consumer for duplicate
and out-of-order frames:

- Persist an idempotent **Inbox key** (message ID + consumer name) in the same
  database transaction as the business write so replays become safe no-ops.
- Configure explicit **`max_deliver`** caps on every consumer. Once delivery
  count reaches `max_deliver`, route poison-pill payloads to a dedicated DLQ
  subject with original headers, error classification, and attempt count.
- Never silently drop failed messages or loop forever retrying deterministic
  schema errors.

## 4. Anti-Patterns

- `[-]` Creating JetStream streams with unbounded `max_bytes`, `max_messages`,
  or `max_age`.
- `[-]` Push consumers driving slow or variable-latency workers without flow
  control.
- `[-]` Missing `duplicate_window` or non-idempotent handlers under
  at-least-once redelivery.
- `[-]` Infinite retries with no `max_deliver` cap or DLQ destination.

## 5. Checklist

- `[+]` Consumers use pull mode with bounded `max_ack_pending` and explicit
  `ack` / `double_ack` / `Nak` / `Term` semantics.
- `[+]` Every stream configures `max_bytes`, `max_messages` (or per-subject),
  `max_age`, and `duplicate_window`.
- `[+]` Producers send deterministic `Nats-Msg-Id` deduplication headers.
- `[+]` Handlers enforce idempotency and route messages exceeding `max_deliver`
  to a monitored DLQ.
