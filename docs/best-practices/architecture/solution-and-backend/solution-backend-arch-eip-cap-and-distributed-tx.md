# Solution & Backend Architecture, EIP, CAP/PACELC & Distributed Transactions

| Field | Value |
| --- | --- |
| **Domain** | `solution-and-backend-architecture` (Subject G, `INV-024` Doc 1/3) |
| **Target Scope** | Stack-agnostic architecture across desktop apps, local daemons, and cloud backends: styles, EIP, CAP/PACELC, clocks, fencing, distributed tx, and CRDTs |
| **Side** | Architecture / Backend / Integration / Distributed Data |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-024/01` (`P01`--`P15`, Tables 2A--2C) |
| **Cross-Linked Docs** | [messaging-outbox-cloud-buses-and-eip.md](../../dotnet/distributed-messaging/messaging-outbox-cloud-buses-and-eip.md), [yarp-proxies-load-balancing-and-multi-node-state.md](../../dotnet/distributed-messaging/yarp-proxies-load-balancing-and-multi-node-state.md), [type-systems-inference-and-effects.md](../../pl/compilers-types-vms/type-systems-inference-and-effects.md) (Subject A), [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (Subject B), [iac-state-secrets-and-zero-trust.md](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md) (Subject F) |

---

## 1. Context & When to Apply

Use this guide when choosing an application architecture style (Modular Monolith, Vertical Slice, Hexagonal, Microservices, Cell-Based), classifying endpoint consistency under **CAP / PACELC**, selecting a distributed transaction pattern, or hardening messaging pipelines across **`.NET`, JVM, Python, and Native (`C`/`C++`/`Rust`)** systems.

**Scope & hygiene**: Stage 4 skills for Subject G are **deferred**. All snippets are minimal, original, license-clean illustrations.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Modular Monolith first + CI architecture fitness functions | `P01`, Table 2A | High change velocity & ACID commits; prevents silent boundary erosion |
| `BP-02` | `[+]` | Hexagonal portable core (Desktop / Local Daemon / Cloud) | `P02`, Table 2A | One tested domain core across SQLite, local sockets, and cloud brokers |
| `BP-03` | `[+]` | Transactional Outbox + CDC/polling relay + Idempotent Inbox | `P03`, Table 2C | Eliminates lost events and duplicate side effects without dual-write |
| `BP-04` | `[+]` | Orchestrated Sagas (`>= 3` steps / money / compliance) | `P04`, Table 2C | Centralizes timeouts, retries, and compensating undo in auditable state |
| `BP-05` | `[+]` | Claim Check (`< 64 KB`), DLQ & partitioned Competing Consumers | `P05` (`INV-006/04`) | Keeps brokers lean, isolates poison messages, preserves per-aggregate order |
| `BP-06` | `[+]` | Routing Slip, bounded-timeout Scatter-Gather & redacted Wire Tap | `P06` (`traceparent`) | Prevents slow-tail stalls and propagates traces with zero PII/secret leaks |
| `BP-07` | `[+]` | Monotonic fencing tokens on storage writes against GC-pause split-brain | `P07` (DDIA Ch. 8) | Makes mutual exclusion correct even when lease holders stall silently |
| `BP-08` | `[+]` | Hybrid Logical Clocks (`HLC`) over wall-clock `NTP` timestamps | `P08` (Kulkarni 2014) | Preserves `happens-before` causality across clock skew and VM migrations |
| `BP-09` | `[+]` | Per-endpoint `PACELC` labels & Read-Your-Writes session tokens | `P09`, `P10` | Aligns latency/consistency SLOs and fixes lagging-replica save UX bugs |
| `CP-01` | `[ ]` | Saga Choreography (2--3 steps) & `TCC` (Try-Confirm-Cancel) holds | `P04`, Table 2C | Lightweight for tiny decoupled reactions or short inventory reservations |
| `CP-02` | `[ ]` | CRDTs (`G-Counter`, `OR-Set`, `RGA`) for offline / local-first sync | `P15` (Shapiro 2011) | Strong eventual convergence without coordinator; never for unique keys/balances |
| `AP-01` | `[-]` | Dual-write (DB commit + direct broker publish outside atomic outbox) | `P11`, `messaging-outbox` | Crash between commit and publish silently loses events permanently |
| `AP-02` | `[-]` | `2PC` / `XA` distributed commits across microservice networks | `P12` (Gray 1978, DDIA) | Coordinator crash blocks locks indefinitely, collapsing availability |
| `AP-03` | `[-]` | Distributed monolith (sync `A->B->C->D` chains + shared DB tables) | `P13`, Table 2A | Multiplies tail latency/outage risk (`0.99^4 = 96%`) & couples deploys |
| `AP-04` | `[-]` | Non-idempotent handlers & floating-point branching in replayed sagas | `P14`, Subjects A & B | Double-charges on redelivery; FMA/SIMD drift breaks deterministic replay |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Modular Monolith First + Boundary Fitness Functions (`P01`)

- **Why Best Practice**: Start new cloud backends, desktop cores, and local services as a **Modular Monolith**: one deployable binary, explicit module facades, isolated DB schemas/tables (zero cross-module SQL `JOIN`s), and CI architecture tests (`NetArchTest` / `ArchUnit` / `import-linter`) enforcing acyclic dependencies. Extract a microservice only when real organizational autonomy, independent scaling, or compliance seams justify the distributed-systems tax.

### `[+]` BP-02: Hexagonal Portable Core Across Desktop, Local & Cloud (`P02`)

- **Why Best Practice**: Isolate domain invariants and pure compute behind minimal port interfaces so the identical core runs inside a desktop app (SQLite + in-process bus), local daemon (Unix socket/named pipe + loopback HTTP), and cloud cluster (Postgres + Kafka/Service Bus). Keep adapters thin; avoid 1:1 pass-through interfaces around internal helpers.

### `[+]` BP-03: Transactional Outbox + Idempotent Inbox (`P03`)

- **Why Best Practice**: Write domain state **and** integration event rows inside **one local ACID transaction**, then relay *at-least-once* via polling worker or log-based CDC (Debezium). Because redelivery is guaranteed under crashes and retries, every consumer MUST run an **Idempotent Inbox** deduplicating on `(message_id, consumer_name)` inside the consumer's local transaction (see [messaging-outbox-cloud-buses-and-eip.md](../../dotnet/distributed-messaging/messaging-outbox-cloud-buses-and-eip.md) `BP-01`).

### `[+]` BP-04: Orchestrated Sagas for Complex Workflows (`P04`)

- **Why Best Practice**: Use a durable state-machine orchestrator (Temporal, Durable Functions, MassTransit/Wolverine saga) for workflows spanning `>= 3` steps, money, or compliance. Centralize step transitions, timeouts, retries, and **compensating transactions** (`RefundPayment`, `ReleaseInventory`) in one auditable place rather than scattering implicit event cycles.

### `[+]` BP-05: Claim Check, DLQ & Partitioned Competing Consumers (`P05`)

- **Why Best Practice**: Keep broker payloads small (`< 64 KB`): store large blobs (images, audio stems, ML weights) in object storage and send an immutable URI (**Claim Check**). Route poison messages exceeding bounded retry+jitter to a **DLQ/DLX** retaining original error headers for inspection/replay. Scale via **Competing Consumers** keyed by `partition_key = aggregate_id` to preserve per-entity ordering.

### `[+]` BP-06: Routing Slip, Bounded Scatter-Gather & Redacted Wire Tap (`P06`)

- **Why Best Practice**: Use **Routing Slip** for dynamic ordered step itineraries, **Scatter-Gather** with a strict deadline returning partial results instead of stalling on the slowest tail, and **Wire Tap** to clone audit/trace traffic (`traceparent` W3C Trace Context) with **zero PII or secret headers**.

### `[+]` BP-07: Monotonic Fencing Tokens Against Split-Brain Leases (`P07`)

- **Why Best Practice**: A lease holder paused by GC or VM migration can wake up after expiry and overwrite a newer holder's data. Issue a **monotonically increasing integer fencing token** from the lock service (`33 -> 34`) and enforce rejection at the **storage layer** whenever `token < max_seen_token`.

```sql
-- Original minimal storage-side fencing guard (rejects stale lease writers)
UPDATE ledger_accounts
SET balance_cents = @new_balance, last_fence_token = @token
WHERE account_id = @id AND last_fence_token < @token;
-- 0 rows affected => caller lost the lease; abort without retrying blindly.
```

### `[+]` BP-08: Hybrid Logical Clocks (`HLC`) Over Wall-Clock `NTP` (`P08`)

- **Why Best Practice**: Physical wall clocks jump **backward** during NTP slews and VM migrations. Use monotonic clocks for durations/timeouts, and **`HLC = (physical_ms, logical_counter)`** to preserve strict `happens-before` causal ordering while staying tightly bounded to real wall time for logs and TTLs.

### `[+]` BP-09: Per-Endpoint `PACELC` Contracts & Read-Your-Writes Tokens (`P09`, `P10`)

- **Why Best Practice**: Label every read/write path explicitly (`POST /payments` = `PC/EC` linearizable quorum; `GET /catalog/{id}` = `PA/EL` cached eventual). After mutations on primary-replica databases (`10--500 ms` lag), return a short-lived **write LSN/version token** (or pin the user to primary for `2--5 s`): replicas serve reads only when `replica_lsn >= client_token`, eliminating disappearing-save UX bugs.

### `[ ]` CP-01: Saga Choreography & `TCC` Reservations (`P04`, Table 2C)

- **Apply Only When**: Running tiny 2--3 step decoupled reactions (**Choreography**) or short explicit financial/seat holds supporting `Try -> Confirm -> Cancel` (**TCC**). Do NOT apply Choreography to complex compliance workflows where missing events become invisible.

### `[ ]` CP-02: CRDTs for Offline / Local-First Sync (`P15`)

- **Apply Only When**: Building offline-first desktop apps, collaborative editors, or edge telemetry (`G-Counter`, `PN-Counter`, `OR-Set`, `RGA`) where commutative, associative, idempotent merges converge without a coordinator (`PA/EL`).
- **Do NOT Apply When**: Enforcing global uniqueness (usernames) or non-negative balances -- those require a linearizable authority.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Dual-Write (`DB` Commit + Direct Broker Publish) (`P11`)

- **What It Looks Like**: Committing a SQL transaction and immediately calling `broker.PublishAsync()` outside a single atomic mechanism.
- **Why It Is a Bad Practice**: Process crash or network timeout between the two lines silently drops events permanently, causing unrecoverable cross-service drift.
- **Replace With**: Transactional Outbox + relay/CDC + Idempotent Inbox (`BP-03`).

### `[-]` AP-02: `2PC` / `XA` Across Microservice Networks (`P12`)

- **What It Looks Like**: Holding distributed prepare/commit locks across heterogeneous HTTP/RPC services.
- **Why It Is a Bad Practice**: Coordinator crashes or network partitions leave locks held indefinitely, turning one node blip into a multi-service outage.
- **Replace With**: Single-DB ACID inside a modular monolith (`BP-01`) or Orchestrated Sagas + compensations (`BP-04`).

### `[-]` AP-03: Distributed Monolith (`P13`)

- **What It Looks Like**: Deep synchronous call chains (`A -> B -> C -> D`) or multiple services sharing/joining the same database tables.
- **Why It Is a Bad Practice**: Availability compounds downward (`0.99^4 = 96%`), tail latency sums linearly, and schema changes couple deployments invisibly.
- **Replace With**: Modular Monolith (`BP-01`), async Outbox events (`BP-03`), or Cell-Based isolation.

### `[-]` AP-04: Non-Idempotent Consumers & Float Replay Branches (`P14`, Subjects A & B)

- **What It Looks Like**: Handlers that charge/decrement on every message delivery without deduplication keys, or durable sagas branching on `double`/`float` expressions during replay.
- **Why It Is a Bad Practice**: *At-least-once* redelivery causes double charges; FMA/SIMD/`x87` differences ([type-systems-inference-and-effects.md](../../pl/compilers-types-vms/type-systems-inference-and-effects.md) `AP-03`, [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) `AP-01`) flip branches on replay across heterogeneous workers.
- **Replace With**: Idempotency keys in consumer transactions (`BP-03`), bit-exact integer/fixed-point replay decisions, and recorded Activities for floating-point work.

---

## 5. Production Hardening & Review Checklist

- [ ] Architecture starts as a Modular Monolith (or Hexagonal portable core) with CI dependency fitness tests (`BP-01`, `BP-02`).
- [ ] Cross-service events use Transactional Outbox + Idempotent Inbox -- zero dual-writes (`BP-03`, `AP-01`).
- [ ] Multi-step workflows (`>= 3` steps / money) use Orchestrated Sagas with compensations and zero float replay branches (`BP-04`, `AP-04`).
- [ ] Brokers enforce Claim Check (`< 64 KB`), DLQ w/ error headers, bounded Scatter-Gather deadlines, and redacted `traceparent` Wire Taps (`BP-05`, `BP-06`).
- [ ] Distributed locks protecting correctness pass monotonic **fencing tokens** enforced by the storage layer (`BP-07`).
- [ ] Distributed ordering uses `HLC` (not raw NTP wall clocks); every endpoint documents its `PACELC` label and Read-Your-Writes UX (`BP-08`, `BP-09`).
- [ ] Zero `2PC`/`XA` across microservices; zero shared-DB distributed monoliths; CRDTs excluded from uniqueness/balance invariants (`CP-02`, `AP-02`, `AP-03`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P15`): `INV-024/01`
- Cross-linked workspace baselines:
  - [messaging-outbox-cloud-buses-and-eip.md](../../dotnet/distributed-messaging/messaging-outbox-cloud-buses-and-eip.md)
  - [yarp-proxies-load-balancing-and-multi-node-state.md](../../dotnet/distributed-messaging/yarp-proxies-load-balancing-and-multi-node-state.md)
  - [type-systems-inference-and-effects.md](../../pl/compilers-types-vms/type-systems-inference-and-effects.md) (Subject A)
  - [numeric-formats-and-hardware-precision.md](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md) (Subject B)
  - [iac-state-secrets-and-zero-trust.md](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md) (Subject F)
- Literature: Kleppmann *DDIA* (2017), Hohpe & Woolf *EIP* (2003), Brewer (2000) / Gilbert & Lynch (2002), Abadi *PACELC* (2012), Garcia-Molina & Salem *Sagas* (1987), Kulkarni et al. *HLC* (2014), Gray (1978), Shapiro et al. *CRDTs* (2011).
