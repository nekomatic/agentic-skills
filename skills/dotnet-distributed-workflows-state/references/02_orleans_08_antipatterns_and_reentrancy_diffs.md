# Anti-Patterns, Security, and Reentrancy Hardening Diffs

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/TransportLayerSecurity/`, `docs/site/src/content/docs/dashboard/snippets/secure-dashboard/`, and `docs/site/src/content/docs/diagnostics/snippets/durable-tasks/`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Triage Matrix: Common Orleans Failures -> Fixes](#1-triage-matrix-common-orleans-failures---fixes)
- [2. Diff: Blocking Inside Grain Turn vs Non-Blocking Async](#2-diff-blocking-inside-grain-turn-vs-non-blocking-async)
- [3. Diff: Unsafe `[AlwaysInterleave]` / `[Reentrant]` State Race](#3-diff-unsafe-alwaysinterleave--reentrant-state-race)
- [4. Diff: Unsecured Dashboard & Plaintext Silo Links](#4-diff-unsecured-dashboard--plaintext-silo-links)
- [5. Diff: Single-Node Clustering & Missing `[Id(n)]` Discipline](#5-diff-single-node-clustering--missing-idn-discipline)
- [PR Review Checklist](#pr-review-checklist)

## When to Apply

Use this reference during PR reviews, architecture gates, and incident response on Orleans `.NET 8/9/10` clusters.

## 1. Triage Matrix: Common Orleans Failures -> Fixes

| Anti-Pattern | Failure Mode | Required Fix |
| --- | --- | --- |
| Unsecured `MapOrleansDashboard` + `HideTrace = false` | Exposes grain topology, live method invocation, and trace PII | Require HTTPS + `.RequireAuthorization(...)` + `HideTrace = true` |
| Missing `UseTls` or `AllowAnyRemoteCertificate` in prod | Silo-to-silo eavesdropping or MITM grain injection | Enable mutual `UseTls` with `TargetHost` and trusted CA |
| `UseLocalhostClustering` / `AddMemoryGrainStorage*` in prod | Split-brain clusters and total state loss on restart | Use HA membership + durable grain/stream/reminder storage |
| `.Result` / `.Wait` / `Thread.Sleep` in grain methods | Deadlocks single-threaded turn scheduler and starves cluster | Always `await` asynchronously; never block grain threads |
| Blind `[Reentrant]` / `[AlwaysInterleave]` on mutating grains | Lost updates and corrupted invariants across `await` points | Keep default turn isolation, or guard mutations with explicit revision/CAS |
| Reordering or deleting `[Id(n)]` fields on persisted DTOs | Silent deserialization corruption during rolling upgrades | Append new optional fields with unused `[Id(n)]` values only |
| Suppressing `ORLEANS0200`-`ORLEANS0228` in `DurableGrain` | Duplicate charges, shifted child IDs, broken replay recovery | Fix root determinism issue using `RunInline`, `.WithId(...)`, `DurableTask.WhenAll` |

## 2. Diff: Blocking Inside Grain Turn vs Non-Blocking Async

```csharp
// BAD: Blocks the Orleans turn scheduler thread and risks cluster-wide deadlocks.
internal sealed class BlockingOrderGrain(IHttpClientFactory httpFactory) : Grain
{
    public Task<string> FetchStatusBadAsync(string orderId)
    {
        var client = httpFactory.CreateClient("shipping");
        var status = client.GetStringAsync($"/status/{orderId}").Result; // Blocks scheduler thread!
        return Task.FromResult(status);
    }
}

// GOOD: Pure async/await keeps the grain responsive and avoids thread-pool starvation.
internal sealed class AsyncOrderGrain(IHttpClientFactory httpFactory) : Grain
{
    public Task<string> FetchStatusGoodAsync(string orderId, CancellationToken ct)
    {
        var client = httpFactory.CreateClient("shipping");
        return client.GetStringAsync($"/status/{orderId}", ct);
    }
}
```

## 3. Diff: Unsafe `[AlwaysInterleave]` / `[Reentrant]` State Race

Use `[AlwaysInterleave]` on **read-only** snapshot methods or carefully designed concurrent methods (like `CancelAsync`/`ResolveAsync` in `ExternalEffects` that enforce `expectedRevision`). Never interleave unguarded read-modify-write balance updates.

```csharp
// BAD: Interleaved read-modify-write allows two concurrent calls to double-spend!
public interface IBadWalletGrain : IGrainWithStringKey
{
    [AlwaysInterleave]
    Task<bool> DebitAsync(decimal amount);
}

internal sealed class BadWalletGrain : Grain, IBadWalletGrain
{
    private decimal _balance = 100m;

    public async Task<bool> DebitAsync(decimal amount)
    {
        if (_balance < amount) return false;
        await Task.Delay(50); // Second call enters here before _balance is decremented!
        _balance -= amount;
        return true;
    }
}

// GOOD: Default single-threaded turn isolation serializes DebitAsync; only read-only getter interleaves.
public interface IGoodWalletGrain : IGrainWithStringKey
{
    Task<bool> DebitAsync(decimal amount);

    [AlwaysInterleave]
    Task<decimal> GetBalanceAsync();
}

internal sealed class GoodWalletGrain : Grain, IGoodWalletGrain
{
    private decimal _balance = 100m;

    public async Task<bool> DebitAsync(decimal amount)
    {
        if (_balance < amount) return false;
        await RecordLedgerAsync(amount);
        _balance -= amount;
        return true;
    }

    public Task<decimal> GetBalanceAsync() => Task.FromResult(_balance);

    private static Task RecordLedgerAsync(decimal amount) => Task.CompletedTask;
}
```

## 4. Diff: Unsecured Dashboard & Plaintext Silo Links

```csharp
// BAD: No TLS, anonymous dashboard, live trace exposed.
builder.UseOrleans(s => s.AddDashboard(o => o.HideTrace = false));
app.MapOrleansDashboard("/dashboard");

// GOOD: Mutual TLS, hidden traces, authorized dashboard behind HTTPS.
builder.UseOrleans(s => s
    .UseTls(cert, opts => opts.OnAuthenticateAsClient = (_, ssl) => ssl.TargetHost = targetHost)
    .AddDashboard(o => o.HideTrace = true));
app.MapOrleansDashboard("/dashboard").RequireAuthorization("DashboardOperators");
```

## 5. Diff: Single-Node Clustering & Missing `[Id(n)]` Discipline

```csharp
// BAD: Reuses Id(0) when evolving schema (corrupts persisted grain state during rolling upgrade).
[GenerateSerializer]
public sealed record CustomerStateV2([property: Id(0)] string Email); // Was FullName in V1!

// GOOD: Preserves existing IDs and appends new optional fields with new IDs.
[GenerateSerializer]
public sealed record CustomerStateV2Safe(
    [property: Id(0)] string FullName,
    [property: Id(1)] string? Email = null);
```

## PR Review Checklist

- [ ] Zero `.Result`, `.Wait`, `.GetAwaiter.GetResult`, or `Thread.Sleep` calls inside grain implementations.
- [ ] `[Reentrant]` / `[AlwaysInterleave]` only on read-only queries or revision-checked state transitions.
- [ ] `UseTls` enabled without `AllowAnyRemoteCertificate` outside `Development`.
- [ ] `MapOrleansDashboard` protected by `.RequireAuthorization(...)` and `HideTrace = true`.
- [ ] Schema changes preserve existing `[Id(n)]` slots across rolling upgrades.
- [ ] No `UseLocalhostClustering` or `AddMemoryGrainStorage*` reachable in non-dev configs.
