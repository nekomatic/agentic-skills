# 03. Classic and Generated Actors

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Classic Actor Contract and Implementation](#1-classic-actor-contract-and-implementation)
- [2. Source-Generated Actor Client Proxy](#2-source-generated-actor-client-proxy)
- [3. Hosting Registration and Reminders Lifecycle](#3-hosting-registration-and-reminders-lifecycle)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `Dapr.Actors` / `Dapr.Actors.AspNetCore` when running existing Dapr virtual
actors over the HTTP actor placement runtime. Use `Dapr.Actors.Generators`
(`[GenerateActorClient]`) to avoid `DispatchProxy` reflection overhead on actor
client calls. For greenfield Native AOT actors, prefer `references/04-actor-next-and-native-aot.md`.

## 1. Classic Actor Contract and Implementation

Every classic actor derives from `Dapr.Actors.Runtime.Actor`, accepts `ActorHost`,
and optionally implements `IRemindable` for durable sidecar-persisted reminders.

```csharp
using Dapr.Actors;
using Dapr.Actors.Runtime;

public interface ILedgerActor : IActor
{
    Task RecordAsync(LedgerEntry entry, TimeSpan ttl, CancellationToken ct = default);
    Task<LedgerEntry?> GetLatestAsync(CancellationToken ct = default);
    Task ScheduleAuditAsync(TimeSpan period);
}

public sealed record LedgerEntry(string Reference, decimal Amount);

internal sealed class LedgerActor(ActorHost host) : Actor(host), ILedgerActor, IRemindable
{
    private const string EntryKey = "latest";
    private const string AuditReminder = "audit-tick";

    public async Task RecordAsync(LedgerEntry entry, TimeSpan ttl, CancellationToken ct = default)
    {
        await StateManager.SetStateAsync(EntryKey, entry, ttl, ct);
    }

    public async Task<LedgerEntry?> GetLatestAsync(CancellationToken ct = default)
    {
        var conditional = await StateManager.TryGetStateAsync<LedgerEntry>(EntryKey, ct);
        return conditional.HasValue ? conditional.Value : null;
    }

    public Task ScheduleAuditAsync(TimeSpan period) =>
        RegisterReminderAsync(AuditReminder, state: null, dueTime: period, period: period);

    public Task ReceiveReminderAsync(string reminderName, byte[] state, TimeSpan dueTime, TimeSpan period)
    {
        // Keep reminder callbacks short and idempotent.
        return Task.CompletedTask;
    }
}
```

## 2. Source-Generated Actor Client Proxy

Annotate client interfaces with `[GenerateActorClient]` and map method names
with `[ActorMethod(Name = "...")]` to generate strongly typed, allocation-light
proxies at compile time.

```csharp
using Dapr.Actors.Generators;

public sealed record AccountSnapshot(decimal Balance);

[GenerateActorClient]
public interface IAccountClientActor
{
    [ActorMethod(Name = "GetSnapshot")]
    Task<AccountSnapshot> GetSnapshotAsync(CancellationToken ct = default);

    [ActorMethod(Name = "ApplyDelta")]
    Task ApplyDeltaAsync(AccountSnapshot snapshot, CancellationToken ct = default);
}
```

## 3. Hosting Registration and Reminders Lifecycle

```csharp
using Dapr.Actors.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddActors(options =>
{
    options.Actors.RegisterActor<LedgerActor>();
    options.ActorIdleTimeout = TimeSpan.FromMinutes(15);
    options.ActorScanInterval = TimeSpan.FromSeconds(30);
    options.DrainOngoingCallTimeout = TimeSpan.FromSeconds(60);
    options.DrainRebalancedActors = true;
});

var app = builder.Build();
app.MapActorsHandlers();
app.Run();
```

When using reminders with repetition limits or TTLs, prefer the bounded
`RegisterReminderAsync` overloads (supplying `ttl` and `repetitions`) so stale
reminders cannot accumulate across inactive tenants.

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: unbounded GetStateAsync throws KeyNotFoundException; indefinite reminder leaks forever.
public sealed class BadReminderActor(ActorHost host) : Actor(host), IRemindable
{
    public Task<LedgerEntry> LoadAsync() => StateManager.GetStateAsync<LedgerEntry>("latest");

    public Task StartPollingAsync() =>
        RegisterReminderAsync("poll", null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

    public Task ReceiveReminderAsync(string name, byte[] state, TimeSpan due, TimeSpan period) =>
        Task.CompletedTask;
}

// GOOD: TryGetStateAsync avoids exception-driven flow; bounded TTL + repetitions stop leaks.
internal sealed class GoodReminderActor(ActorHost host) : Actor(host), IRemindable
{
    public async Task<LedgerEntry?> LoadAsync(CancellationToken ct = default)
    {
        var result = await StateManager.TryGetStateAsync<LedgerEntry>("latest", ct);
        return result.HasValue ? result.Value : null;
    }

    public Task StartPollingAsync() =>
        RegisterReminderAsync(
            "poll",
            state: null,
            dueTime: TimeSpan.FromSeconds(5),
            period: TimeSpan.FromSeconds(30),
            repetitions: 10,
            ttl: TimeSpan.FromMinutes(10));

    public Task ReceiveReminderAsync(string name, byte[] state, TimeSpan due, TimeSpan period) =>
        Task.CompletedTask;
}
```

## Checklist

- [+] Call `app.MapActorsHandlers` on the sidecar-facing endpoint; do not expose it publicly.
- [+] Use `[GenerateActorClient]` and `[ActorMethod]` instead of reflection-based proxies where possible.
- [+] Always bound `RegisterReminderAsync` with `ttl` and/or `repetitions` for finite workflows.
- [+] Use `TryGetStateAsync` instead of `GetStateAsync` when keys may be absent.
- [+] Enable `DrainRebalancedActors = true` and tune `DrainOngoingCallTimeout` for graceful rolling restarts.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Actor/DemoActor/DemoActor.cs` and
`examples/GeneratedActor/ActorClient/IClientActor.cs`.
