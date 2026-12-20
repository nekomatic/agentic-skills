# Akka.Persistence Custom Journal, Snapshots & Cluster Sharding

## Context

`akkadotnet/akka.net` (`dev @ 534fb68`, Apache-2.0) supports event sourcing via `ReceivePersistentActor`, pluggable journals/snapshot stores (`src/examples/Akka.Persistence.Custom/Journal/SqliteJournal.cs`, `Snapshot/SqliteSnapshotStore.cs`), and partitioned distributed actors via `Akka.Cluster.Sharding` (`src/examples/Cluster/`).

## 1. Event-Sourced `ReceivePersistentActor` with Snapshots

Persist immutable versioned domain events first (`Persist`), mutate in-memory state **only** inside the persist callback, and save periodic snapshots so recovery replays stay fast.

```csharp
using Akka.Persistence;

internal sealed record AddFunds(decimal Amount);
internal sealed record FundsAdded(decimal Amount);
internal sealed record AccountSnapshot(decimal Balance);

internal sealed class BankAccountActor : ReceivePersistentActor
{
    private decimal _balance;
    private int _eventsSinceSnapshot;

    public override string PersistenceId { get; }

    public BankAccountActor(string accountId)
    {
        PersistenceId = $"account-{accountId}";

        Recover<SnapshotOffer>(offer =>
        {
            if (offer.Snapshot is AccountSnapshot snap)
                _balance = snap.Balance;
        });

        Recover<FundsAdded>(evt => _balance += evt.Amount);

        Command<AddFunds>(cmd =>
        {
            if (cmd.Amount <= 0)
            {
                Sender.Tell(new Status.Failure(new ArgumentOutOfRangeException(nameof(cmd.Amount))));
                return;
            }

            Persist(new FundsAdded(cmd.Amount), evt =>
            {
                _balance += evt.Amount;
                _eventsSinceSnapshot++;
                Sender.Tell(_balance);

                if (_eventsSinceSnapshot >= 100)
                {
                    SaveSnapshot(new AccountSnapshot(_balance));
                    _eventsSinceSnapshot = 0;
                }
            });
        });

        Command<SaveSnapshotSuccess>(_ => { /* Optionally prune old snapshots/events */ });
    }
}
```

## 2. Custom `AsyncWriteJournal` Contract (`SqliteJournal` Basis)

When building or auditing a custom journal (`src/examples/Akka.Persistence.Custom/Journal/SqliteJournal.cs`), enforce:
- Unique index on `(persistence_id, sequence_nr)` to guarantee idempotent single-writer ordering.
- Strictly parameterized SQL (`@PersistenceId`, `@SequenceNr`, `@Payload`, `@SerializerId`).
- Explicit `serializer_id` + `manifest` columns so schema evolution never depends on .NET assembly-qualified binary type names.

```csharp
// Schema invariant distilled from Akka.Persistence.Custom/Journal/SqliteJournal.cs:
// CREATE TABLE IF NOT EXISTS event_journal (
//     ordering INTEGER PRIMARY KEY NOT NULL,
//     persistence_id VARCHAR(255) NOT NULL,
//     sequence_nr INTEGER(8) NOT NULL,
//     is_deleted INTEGER(1) NOT NULL,
//     manifest VARCHAR(255) NULL,
//     timestamp INTEGER NOT NULL,
//     payload BLOB NOT NULL,
//     serializer_id INTEGER(4),
//     UNIQUE (persistence_id, sequence_nr));
```

## 3. Cluster Sharding Entity Key Extraction

For multi-node deployments, distribute persistent entities with `ClusterSharding` and a deterministic hash-based `IMessageExtractor` keyed by entity ID.

```csharp
using Akka.Cluster.Sharding;

internal sealed record ShardedEnvelope(string EntityId, object Payload);

internal sealed class AccountMessageExtractor(int maxNumberOfShards = 30)
    : HashCodeMessageExtractor(maxNumberOfShards)
{
    public override string? EntityId(object message) =>
        message is ShardedEnvelope env ? env.EntityId : null;

    public override object EntityMessage(object message) =>
        message is ShardedEnvelope env ? env.Payload : message;
}
```

## Checklist

- `[+]` Use `Persist(...)` before replying or updating mutable fields; use `PersistAsync` only when reordering relative to concurrent commands is acceptable.
- `[+]` Pair `ClusterSharding` with Split Brain Resolver (SBR) in production clusters to prevent dual-writer corruption during network partitions.
- `[+]` Always store an explicit `manifest` and `serializer_id` (JSON/Protobuf) in journals -- never use `BinaryFormatter` or unverified type-name handling.
- `[-]` Do not build a custom SQLite journal for production multi-node clusters; use maintained plugins (PostgreSQL/SQL Server/DynamoDB/Azure) after vetting concurrency and failover guarantees.
