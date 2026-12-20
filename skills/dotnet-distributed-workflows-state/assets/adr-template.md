# ADR-NNN: Distributed Messaging, Proxy & Multi-Node State

- **Status**: Proposed (awaiting user sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Replica Topology**: Single-node | Multi-node (`<N>` replicas, HA Redis/DB)

## Context & Decision Drivers

- Delivery guarantee (*at-most-once* vs *at-least-once* + outbox): `<fill>`
- Broker / sidecar / exact pinned license check: `<fill>`
- YARP routing model & trusted proxy CIDRs (`KnownIPNetworks`): `<fill>`
- Shared state (Data Protection, `HybridCache`, quotas, locks): `<fill>`

## Considered Options

1. `<Option A>`
2. `<Option B>`
3. `<Option C>`

## Decision & Trade-Offs

- **Chosen Option**: `<option>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Domain state changes and outgoing events MUST persist atomically via a transactional outbox and process via an idempotent inbox.
- **REQ-02 (Unwanted Behavior)**: IF message processing fails past retry limits, THEN the consumer MUST route the message to a DLX/DLQ without silently acknowledging it.
- **REQ-03 (Ubiquitous)**: `.NET 10` forwarded headers MUST configure explicit trusted CIDRs via `KnownIPNetworks`.
- **REQ-04 (Where)**: WHERE distributed locks guard critical invariants, writes MUST enforce a DB fencing token and observe `HandleLostToken`.

## Sign-Off Gate

- [ ] User verified broker licensing (exact version) and HA topology.
- [ ] Ready to hand off (`dotnet-distributed-and-messaging` / `distributed rollout workflow steps`).
