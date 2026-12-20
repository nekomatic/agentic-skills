# Stateless JSON Serialization, Rehydration & DOT Graph Export

## Context

`dotnet-state-machine/stateless` (`main @ 1196068`, Apache-2.0) supports persisting only the entity's data/state (never the `StateMachine` object graph itself) and exporting the configured transition graph for docs and code review via `UmlDotGraph.Format`. Upstream basis: `example/JsonExample/Program.cs` and `example/OnOffExample/Program.cs`.

## 1. Safe JSON Rehydration with `System.Text.Json` Source Generation

Serialize a small immutable DTO snapshot (`State` + domain properties) with a source-generated `JsonSerializerContext` (AOT-safe, zero reflection) and rebuild the `StateMachine` on load.

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Stateless;

internal enum MemberState { Active, Suspended, Terminated }
internal enum MemberTrigger { Suspend, Reactivate, Terminate }

internal sealed record MemberSnapshot(MemberState State, string Name);

[JsonSourceGenerationOptions(UseStringEnumConverter = false)]
[JsonSerializable(typeof(MemberSnapshot))]
internal sealed partial class MemberJsonContext : JsonSerializerContext;

internal sealed class Membership
{
    private readonly StateMachine<MemberState, MemberTrigger> _machine;

    public MemberState State { get; private set; }
    public string Name { get; }

    public Membership(MemberState state, string name)
    {
        State = state;
        Name = name;
        _machine = new StateMachine<MemberState, MemberTrigger>(() => State, s => State = s);

        _machine.Configure(MemberState.Active)
            .Permit(MemberTrigger.Suspend, MemberState.Suspended)
            .Permit(MemberTrigger.Terminate, MemberState.Terminated);

        _machine.Configure(MemberState.Suspended)
            .Permit(MemberTrigger.Reactivate, MemberState.Active)
            .Permit(MemberTrigger.Terminate, MemberState.Terminated);
    }

    public void Suspend() => _machine.Fire(MemberTrigger.Suspend);
    public void Reactivate() => _machine.Fire(MemberTrigger.Reactivate);
    public void Terminate() => _machine.Fire(MemberTrigger.Terminate);

    public string ToJson() =>
        JsonSerializer.Serialize(new MemberSnapshot(State, Name), MemberJsonContext.Default.MemberSnapshot);

    public static Membership FromJson(string json)
    {
        var snap = JsonSerializer.Deserialize(json, MemberJsonContext.Default.MemberSnapshot)
            ?? throw new InvalidOperationException("Invalid membership snapshot JSON.");
        if (!Enum.IsDefined(snap.State))
            throw new InvalidOperationException($"Unknown persisted state: {snap.State}");
        return new Membership(snap.State, snap.Name);
    }

    public string ExportDotGraph() => Stateless.Graph.UmlDotGraph.Format(_machine.GetInfo());
}
```

## 2. Automated Graph Audit & Unhandled Trigger Handler

Exporting DOT graphs in unit tests lets reviewers catch unreachable states or missing transitions automatically, while `OnUnhandledTrigger` emits safe diagnostics without leaking payload data.

```csharp
using Stateless;

internal static class FsmDiagnostics
{
    public static void AttachSafeUnhandledHandler(
        StateMachine<MemberState, MemberTrigger> machine,
        Action<MemberState, MemberTrigger> recordRejected)
    {
        machine.OnUnhandledTrigger((state, trigger) =>
        {
            recordRejected(state, trigger);
            throw new InvalidOperationException($"Trigger '{trigger}' is invalid from state '{state}'.");
        });
    }

    public static string ToGraphviz(StateMachine<MemberState, MemberTrigger> machine) =>
        Stateless.Graph.UmlDotGraph.Format(machine.GetInfo());
}
```

## 3. Bad-to-Good Hardening Diff: Unvalidated Deserialized Enum

```csharp
// [-] BAD: Raw numeric enum value 999 deserializes silently into undefined state!
var raw = JsonSerializer.Deserialize<MemberSnapshot>("""{"State":999,"Name":"Ada"}""")!;
// StateMachine accepts 999 without throwing until a later transition fails mysteriously.

// [+] GOOD: Reject unknown enum values + prefer string enum serialization for forward safety
var snap = JsonSerializer.Deserialize(json, MemberJsonContext.Default.MemberSnapshot)
    ?? throw new InvalidOperationException("Snapshot JSON was null.");
if (!Enum.IsDefined(snap.State))
    throw new InvalidOperationException($"Unsupported MemberState value: {snap.State}.");
```

## Checklist

- `[+]` Persist only the compact state snapshot DTO + version tag; reconstruct the `StateMachine` on load.
- `[+]` Validate `Enum.IsDefined(snap.State)` after deserializing untrusted or legacy persisted records.
- `[+]` Prefer string enum names (`JsonStringEnumConverter`) over integer ordinals so reordering enum members never corrupts persisted rows.
- `[-]` Do not attempt to serialize the `StateMachine` instance itself (closures and delegates are non-serializable).
