# Persistence, Journaling, Azure Blob JSON, and Reminders

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/JournaledTodoList/`, `samples/JournalingAzureBlobJson/`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Event-Sourced `JournaledGrain` with Historical Replay](#1-event-sourced-journaledgrain-with-historical-replay)
- [2. Azure Blob WAL + Source-Generated JSON Journal Format](#2-azure-blob-wal--source-generated-json-journal-format)
- [3. Durable Reminders (`IRemindable`) for Periodic Work](#3-durable-reminders-iremindable-for-periodic-work)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use `JournaledGrain<TState, TEvent>` when you need append-only event history, auditability, or point-in-time projections. Use `AddAzureBlobJournalStorage` with `UseJsonJournalFormat(JsonSerializerContext)` for human-inspectable, AOT-friendly JSONL write-ahead logs (WAL) with periodic checkpoints. Use `IRemindable` for durable periodic wake-ups that survive grain deactivation and silo restarts.

## 1. Event-Sourced `JournaledGrain` with Historical Replay

`JournaledGrain` separates confirmed state transitions from event raising (`RaiseEvent` + `ConfirmEvents`), and exposes `RetrieveConfirmedEvents` for auditing or time-travel queries.

```csharp
using System.Collections.Immutable;
using Orleans;
using Orleans.EventSourcing;

[GenerateSerializer]
public abstract record TodoEvent([property: Id(0)] DateTimeOffset Timestamp);

[GenerateSerializer]
public sealed record TodoAdded([property: Id(0)] DateTimeOffset Timestamp, [property: Id(1)] string Title)
    : TodoEvent(Timestamp);

internal sealed class TodoProjection
{
    public ImmutableList<string> Titles { get; private set; } = [];
    public DateTimeOffset LastUpdated { get; private set; } = DateTimeOffset.MinValue;

    public void Apply(TodoAdded evt)
    {
        Titles = Titles.Add(evt.Title);
        LastUpdated = evt.Timestamp;
    }
}

public interface ITodoJournalGrain : IGrainWithStringKey
{
    Task AddAsync(string title);
    Task<ImmutableArray<TodoEvent>> GetHistoryAsync();
    Task<ImmutableList<string>> GetTitlesAtAsync(DateTimeOffset pointInTime);
}

internal sealed class TodoJournalGrain : JournaledGrain<TodoProjection, TodoEvent>, ITodoJournalGrain
{
    public async Task AddAsync(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        RaiseEvent(new TodoAdded(DateTimeOffset.UtcNow, title));
        await ConfirmEvents();
    }

    public async Task<ImmutableArray<TodoEvent>> GetHistoryAsync()
    {
        var events = await RetrieveConfirmedEvents(0, Version);
        return events.ToImmutableArray();
    }

    public async Task<ImmutableList<string>> GetTitlesAtAsync(DateTimeOffset pointInTime)
    {
        var history = await GetHistoryAsync();
        var projection = new TodoProjection();
        foreach (var evt in history.Where(e => e.Timestamp <= pointInTime))
        {
            TransitionState(projection, evt);
        }

        return projection.Titles;
    }
}
```

## 2. Azure Blob WAL + Source-Generated JSON Journal Format

Register `AddAzureBlobJournalStorage` with explicit WAL and checkpoint blob naming plus a `System.Text.Json` `JsonSerializerContext` for trimming/AOT safety.

```csharp
using System.Text.Json.Serialization;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Hosting;
using Orleans.Durable.Journaling;
using Orleans.Durable.Journaling.Json;
using Orleans.Hosting;

[JsonSerializable(typeof(OrderJournalEntry))]
internal sealed partial class OrderJournalJsonContext : JsonSerializerContext;

public sealed record OrderJournalEntry(string EventType, string Payload, DateTimeOffset OccurredAtUtc);

internal static class BlobJournalingSetup
{
    public static void ConfigureAzureBlobJsonJournal(
        ISiloBuilder siloBuilder,
        BlobServiceClient blobServiceClient,
        string containerName,
        string journalPrefix)
    {
        siloBuilder
            .AddAzureBlobJournalStorage(options =>
            {
                options.BlobServiceClient = blobServiceClient;
                options.ContainerName = containerName;
                options.GetWalBlobName = _ => $"{journalPrefix}/wal";
                options.GetCheckpointBlobName = (_, snapshotId) => $"{journalPrefix}/chk.{snapshotId}";
            })
            .UseJsonJournalFormat(OrderJournalJsonContext.Default);
    }
}
```

## 3. Durable Reminders (`IRemindable`) for Periodic Work

Prefer **reminders** (persisted, survives deactivation and restarts) over grain **timers** (in-memory only, lost on deactivation) for billing, renewals, or SLA expirations. Minimum reminder period is typically >= 1 minute.

```csharp
using Orleans;
using Orleans.Runtime;

internal sealed class SubscriptionRenewalGrain : Grain, IRemindable
{
    private const string RenewalReminder = "monthly-renewal";

    public Task EnsureReminderAsync() =>
        this.RegisterOrUpdateReminder(
            RenewalReminder,
            dueTime: TimeSpan.FromMinutes(1),
            period: TimeSpan.FromDays(1));

    public Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (reminderName == RenewalReminder)
        {
            // Perform idempotent renewal check.
        }

        return Task.CompletedTask;
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Using in-memory grain timer for SLA deadline + forgetting ConfirmEvents() on JournaledGrain.
this.RegisterGrainTimer(CheckSlaAsync, TimeSpan.FromHours(24), TimeSpan.FromHours(24)); // Lost on deactivation!
RaiseEvent(new TodoAdded(DateTimeOffset.UtcNow, title)); // Unconfirmed event vanishes on crash!

// GOOD: Durable IRemindable for SLA + awaited ConfirmEvents() before acknowledging caller.
await this.RegisterOrUpdateReminder("sla-check", TimeSpan.FromHours(24), TimeSpan.FromHours(24));
RaiseEvent(new TodoAdded(DateTimeOffset.UtcNow, title));
await ConfirmEvents();
```

## Checklist

- [ ] `JournaledGrain` callers await `ConfirmEvents` before returning success to external callers.
- [ ] `UseJsonJournalFormat` receives a source-generated `JsonSerializerContext` covering all journaled event types.
- [ ] Event records are append-only and versioned; never mutate historical serialized event schemas in place.
- [ ] Durable background schedules use `IRemindable` (or Durable Jobs for one-shot exact-time tasks), not in-memory grain timers.
