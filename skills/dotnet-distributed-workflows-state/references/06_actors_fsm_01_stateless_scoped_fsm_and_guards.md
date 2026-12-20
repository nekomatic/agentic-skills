# Stateless Scoped FSM: Hierarchy, Guards & Async Transitions

## Context

`dotnet-state-machine/stateless` (`main @ 1196068`, Apache-2.0, `net10.0`) provides a clean fluent API for entity lifecycle state machines. Upstream examples inspected: `example/AlarmExample/Alarm.cs`, `example/BugTrackerExample/Bug.cs`, and `example/TelephoneCallExample/PhoneCall.cs`. Always scope a `StateMachine<TState, TTrigger>` to a single entity instance or request -- it has **no** internal locking.

## 1. Hierarchical Substates, Guards & Parameterized Triggers

Bind the state machine to an external backing property (` => state, s => state = s`) so your domain entity owns persistence and stays cleanly testable.

```csharp
using Stateless;

internal enum TicketState { Open, Assigned, InReview, WaitingOnCustomer, Closed }
internal enum TicketTrigger { Assign, RequestInfo, Resume, SubmitReview, Close }

internal sealed class SupportTicket
{
    private readonly StateMachine<TicketState, TicketTrigger> _machine;
    private readonly StateMachine<TicketState, TicketTrigger>.TriggerWithParameters<string> _assignTrigger;

    public TicketState State { get; private set; }
    public string? Assignee { get; private set; }
    public bool HasResolutionNote { get; private set; }

    public SupportTicket(TicketState initialState = TicketState.Open, string? assignee = null)
    {
        State = initialState;
        Assignee = assignee;

        _machine = new StateMachine<TicketState, TicketTrigger>(
            stateAccessor: () => State,
            stateMutator: s => State = s);

        _assignTrigger = _machine.SetTriggerParameters<string>(TicketTrigger.Assign);

        _machine.Configure(TicketState.Open)
            .Permit(TicketTrigger.Assign, TicketState.Assigned);

        _machine.Configure(TicketState.Assigned)
            .OnEntryFrom(_assignTrigger, owner => Assignee = owner)
            .PermitReentry(TicketTrigger.Assign)
            .Permit(TicketTrigger.RequestInfo, TicketState.WaitingOnCustomer)
            .Permit(TicketTrigger.SubmitReview, TicketState.InReview);

        // Substate inherits transitions configured on Assigned:
        _machine.Configure(TicketState.WaitingOnCustomer)
            .SubstateOf(TicketState.Assigned)
            .Permit(TicketTrigger.Resume, TicketState.Assigned);

        _machine.Configure(TicketState.InReview)
            .SubstateOf(TicketState.Assigned)
            .PermitIf(TicketTrigger.Close, TicketState.Closed,
                () => HasResolutionNote, "Resolution note is required before closing.");

        _machine.Configure(TicketState.Closed)
            .Ignore(TicketTrigger.Close);
    }

    public void Assign(string owner) => _machine.Fire(_assignTrigger, owner);
    public void AddResolutionNote() => HasResolutionNote = true;
    public void Close() => _machine.Fire(TicketTrigger.Close);
    public bool CanClose => _machine.CanFire(TicketTrigger.Close);
}
```

## 2. Async Transitions (`FireAsync` + `OnEntryAsync`)

When a state entry notifies an external service or emits an outbox record, use `OnEntryAsync` and `FireAsync` exclusively. Calling synchronous `Fire` on a machine with async callbacks throws `InvalidOperationException`.

```csharp
using Stateless;

internal sealed class AsyncApprovalOrder
{
    internal enum Status { Draft, Submitted, Approved }
    internal enum Trigger { Submit, Approve }

    private readonly StateMachine<Status, Trigger> _machine;
    public Status Current { get; private set; }

    public AsyncApprovalOrder(Status initial, Func<string, Task> notifyAsync)
    {
        Current = initial;
        _machine = new StateMachine<Status, Trigger>(() => Current, s => Current = s);

        _machine.Configure(Status.Draft)
            .Permit(Trigger.Submit, Status.Submitted);

        _machine.Configure(Status.Submitted)
            .OnEntryAsync(async () => await notifyAsync("submitted"))
            .Permit(Trigger.Approve, Status.Approved);
    }

    public Task SubmitAsync() => _machine.FireAsync(Trigger.Submit);
}
```

## 3. Bad-to-Good Hardening Diff: Timer Callback Race (`AlarmExample` Pitfall)

Upstream `example/AlarmExample/Alarm.cs` fires `_machine.Fire(AlarmCommand.TimeOut)` directly from `System.Timers.Timer.Elapsed` thread-pool threads with zero synchronization. In production, persist deadlines in a DB/scheduler or synchronize transitions via a mailbox/lock.

```csharp
// [-] BAD: Unsynchronized timer thread mutates StateMachine concurrently with HTTP calls
timer.Elapsed += (_, _) => _machine.Fire(TicketTrigger.Close); // Data race / invalid state!

// [+] GOOD: Serialize transitions per entity via SemaphoreSlim or optimistic DB concurrency
private readonly SemaphoreSlim _gate = new(1, 1);

public async Task SafeFireAsync(TicketTrigger trigger, CancellationToken ct)
{
    await _gate.WaitAsync(ct);
    try { await _machine.FireAsync(trigger); }
    finally { _gate.Release(); }
}
```

## Checklist

- `[+]` Create one `StateMachine` per entity/scope; bind to external state getter/setter.
- `[+]` Keep transition guards pure and side-effect free (they may be evaluated by `CanFire` and `PermittedTriggers`).
- `[-]` Never register a stateful `StateMachine` as a DI `Singleton`.
