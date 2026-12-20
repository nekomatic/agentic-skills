# 02. `NATS JetStream` Pull Backpressure & Broker Selection

## Contents

- [1. Pull-Consumer Backpressure & Explicit Acks](#1-pull-consumer-backpressure--explicit-acks)
- [2. Bounded Stream Retention & Deduplication](#2-bounded-stream-retention--deduplication)
- [3. Cross-Stack Broker Selection Matrix](#3-cross-stack-broker-selection-matrix)
- [4. Checklist](#4-checklist)

## 1. Pull-Consumer Backpressure & Explicit Acks

- Prefer **pull consumers** (`async-nats` / `nats.rs`) over push consumers so
  workers fetch batches strictly at their current processing capacity.
- Acknowledge explicitly:
  - `ack`: standard completion after durable handling.
  - **`double_ack`**: critical state transitions requiring server persistence
    confirmation.
  - `AckKind::Nak` (with backoff delay): transient failure redelivery.

## 2. Bounded Stream Retention & Deduplication

Configure explicit caps on **every** JetStream stream so downstream outages or
retry storms cannot exhaust broker disk:

- `max_bytes`: storage ceiling.
- `max_messages` / `max_messages_per_subject`: cardinality ceiling.
- `max_age`: time-based retention cap.
- `duplicate_window`: server-side producer retry deduplication window.

## 3. Cross-Stack Broker Selection Matrix

| Broker | Sweet Spot | Primary Watch-Out |
| --- | --- | --- |
| **NATS JetStream** | Lightweight pull/ack streaming, low ops footprint | Must set explicit retention limits |
| **Celery** | Python background job routing & scheduling | Lock to JSON-only; enforce time limits |
| **Kafka** | High-throughput partitioned log replay | Consumer-group rebalance & schema governance |
| **RabbitMQ / SQS / Service Bus** | Queue/DLQ task workflows | Visibility timeout & poison-message caps |

## 4. Checklist

- `[+]` Pull consumers fetching strictly at capacity.
- `[+]` Explicit `ack`/`double_ack`/`Nak` after durable processing.
- `[+]` `max_bytes`, `max_messages`, `max_age`, and `duplicate_window` set.
