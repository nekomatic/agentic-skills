# MassTransit Anti-Patterns, Licensing Risk & Hardening Diffs

## Contents

- [When to Apply](#when-to-apply)
- [1. Top Production Anti-Patterns Matrix](#1-top-production-anti-patterns-matrix)
- [2. Licensing Verification Checklist](#2-licensing-verification-checklist)
- [3. Bad-to-Good Hardening Diffs](#3-bad-to-good-hardening-diffs)
- [4. Pre-Production Review Checklist & Source Attribution](#4-pre-production-review-checklist--source-attribution)

## When to Apply

Use this reference during architecture reviews, PR audits, incident post-mortems, and dependency upgrade checks for any `.NET 8/9/10` service running MassTransit.

## 1. Top Production Anti-Patterns Matrix

| Anti-Pattern | Failure Mode | Fix |
| --- | --- | --- |
| Dual write (`SaveChangesAsync` then `Publish`) | Lost events on crash/network blip; phantom events on rollback | `AddEntityFrameworkOutbox<TDbContext>` or `AddMongoDbOutbox` with `UseBusOutbox` |
| `.InMemoryRepository` for sagas in prod | All in-flight workflows lost on deploy/crash; split-brain across replicas | Durable repo (`MongoDbRepository`, `RedisRepository`, `CosmosRepository`, `DapperRepository`, `MartenRepository`) |
| `ConfigureEndpoints(context)` called first | Bus-level middleware/retry/filters silently skipped on auto-configured queues | Call `ConfigureEndpoints(context)` **last** inside `Using*` |
| Swallowing exceptions inside `Consume` | Message acked as succeeded; `_error` queue and retry metrics blind | Let exceptions bubble to retry/redelivery/`_error` |
| Long immediate `UseMessageRetry` intervals | Pins worker threads/locks and exhausts broker ack timeouts during outages | Short `UseMessageRetry` + longer `UseDelayedRedelivery` |
| Assuming Dapper/Marten ship MassTransit outbox | Missing atomic publish guarantees when writing with Dapper/Marten | Co-locate EF Core outbox tx or build explicit SQL outbox table + relay |
| Unverified MassTransit version license | Unexpected compliance or commercial licensing conflict on upgrade | Pin exact package version and verify `LICENSE` inside NuGet package before bumping |
| Unbounded `PrefetchCount` / `ConnectionLimit` | OOM, lock expiry, or Postgres/SQL Server `max_connections` exhaustion | Set explicit `ConcurrentMessageLimit` / `PrefetchCount` / `SqlTransportOptions.ConnectionLimit` |

## 2. Licensing Verification Checklist

The upstream repository snapshot inspected for this skill (`MassTransit/MassTransit`, `develop @ 42e2867`) carries **Apache-2.0** in its root `LICENSE` file. Because licensing policies can change across major releases of open-source messaging frameworks:

- [ ] Pin exact package versions in `Directory.Packages.props` (avoid floating `*` or unreviewed minor/major bumps).
- [ ] Before upgrading MassTransit, inspect the `LICENSE` / package metadata (`license` field in `.nuspec`) of the **exact** target NuGet release.
- [ ] Document approved version ranges and legal review status in your repo's `THIRD_PARTY_NOTICES.md` or SBOM gate.

## 3. Bad-to-Good Hardening Diffs

### A. Misordered `ConfigureEndpoints` & Missing Redelivery

```csharp
// [-] BAD: ConfigureEndpoints runs before retry policy; long immediate retry stalls consumer threads
x.UsingRabbitMq((context, cfg) =>
{
    cfg.ConfigureEndpoints(context);
    cfg.UseMessageRetry(r => r.Interval(10, TimeSpan.FromSeconds(30)));
});

// [+] GOOD: short immediate retries, delayed redelivery for outages, ConfigureEndpoints last
x.UsingRabbitMq((context, cfg) =>
{
    cfg.UseDelayedRedelivery(r => r.Intervals(
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)));
    cfg.UseMessageRetry(r =>
    {
        r.Ignore<ArgumentException>();
        r.Interval(3, TimeSpan.FromSeconds(1));
    });
    cfg.ConfigureEndpoints(context);
});
```

### B. Blocking Sync-Over-Async & Missing `CancellationToken`

```csharp
// [-] BAD: starves ThreadPool under load and ignores host shutdown cancellation
public Task Consume(ConsumeContext<GenerateReport> context)
{
    var data = _repo.GetDataAsync(context.Message.Id).Result;
    _mailer.SendAsync(data).Wait();
    return Task.CompletedTask;
}

// [+] GOOD: fully async with propagated CancellationToken
public async Task Consume(ConsumeContext<GenerateReport> context)
{
    var data = await _repo.GetDataAsync(context.Message.Id, context.CancellationToken);
    await _mailer.SendAsync(data, context.CancellationToken);
}
```

### C. Static Broker Keys vs Managed Identity / Vault

```csharp
// [-] BAD: static Root SAS key embedded in source/appsettings
cfg.Host("Endpoint=sb://prod.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=REDACTED");

// [+] GOOD: passwordless Azure Identity
cfg.Host("prod.servicebus.windows.net", h =>
{
    h.TokenCredential = new DefaultAzureCredential();
});
```

## 4. Pre-Production Review Checklist & Source Attribution

- [+] Outbox/Inbox enabled for every consumer and HTTP endpoint performing DB writes + publishes.
- [+] Zero `.InMemoryRepository` or `UsingInMemory` in production configuration.
- [+] `ConfigureEndpoints(context)` is the final statement inside `Using*`.
- [+] No `Task.Result` / `.Wait` / `CancellationToken.None` inside consumers or activities.
- [+] Dead-letter (`_error`) queue depth alerts and OTel `DiagnosticHeaders.DefaultListenerName` + `InstrumentationOptions.MeterName` exported.
- [+] Exact pinned NuGet release license verified before deployment or upgrade.
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, `LICENSE`: Apache-2.0). Always verify the exact NuGet release version license before upgrading.
