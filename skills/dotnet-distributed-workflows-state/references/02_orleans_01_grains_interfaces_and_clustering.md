# Grains, Interfaces, Transactions, and Clustering

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/HelloWorld/`, `samples/BasicClustering/`, `samples/BankAccount/`. Target frameworks capped at `.NET 8/9/10` (post-.NET 10 preview target excluded).

## Contents

- [When to Apply](#when-to-apply)
- [1. Silo Host Wiring (`UseOrleans`) and Cluster Identity](#1-silo-host-wiring-useorleans-and-cluster-identity)
- [2. Grain Interface, `[GenerateSerializer]`, and `[Transaction]` State](#2-grain-interface-generateserializer-and-transaction-state)
- [3. External Client Wiring (`UseOrleansClient`)](#3-external-client-wiring-useorleansclient)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference when modeling virtual actors (`IGrainWithStringKey`, `IGrainWithGuidKey`), defining source-generated contracts (`[GenerateSerializer]`), coordinating multi-grain ACID updates with `[Transaction]` and `ITransactionalState<T>`, or configuring silo/client clustering.

## 1. Silo Host Wiring (`UseOrleans`) and Cluster Identity

Always set stable `ClusterOptions.ClusterId` and `ServiceId`. Use `UseLocalhostClustering` **only** in local development; swap to Redis, Azure Table, DynamoDB, Firestore, ADO .NET, or Kubernetes membership in deployed environments.

```csharp
using Microsoft.Extensions.Hosting;
using Orleans.Configuration;
using Orleans.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.UseOrleans((ctx, siloBuilder) =>
{
    siloBuilder.Configure<ClusterOptions>(options =>
    {
        options.ClusterId = ctx.Configuration["Orleans:ClusterId"] ?? "orders-prod";
        options.ServiceId = ctx.Configuration["Orleans:ServiceId"] ?? "orders-service";
    });

    if (ctx.HostingEnvironment.IsDevelopment())
    {
        siloBuilder
            .UseLocalhostClustering()
            .AddMemoryGrainStorageAsDefault()
            .UseTransactions();
    }
    else
    {
        // Configure HA membership (e.g., Redis/DynamoDB/Firestore/ADO .NET/Azure Table)
        // and durable grain storage before enabling production transactions.
        throw new InvalidOperationException("Configure HA clustering and durable storage for non-dev environments.");
    }
});

await builder.Build().RunAsync();
```

## 2. Grain Interface, `[GenerateSerializer]`, and `[Transaction]` State

Mark all DTOs and state classes with `[GenerateSerializer]` and explicit `[Id(n)]` field tags. Use `TransactionOption.Create`, `Join`, or `CreateOrJoin` to enlist multiple grains atomically.

```csharp
using Orleans;
using Orleans.Concurrency;
using Orleans.Transactions.Abstractions;

[GenerateSerializer]
internal sealed class AccountBalance
{
    // Mutable setter required by Orleans ITransactionalState<T>.PerformUpdate.
    [Id(0)]
    public decimal Value { get; set; }
}

public interface IAccountGrain : IGrainWithStringKey
{
    [Transaction(TransactionOption.Join)]
    Task DepositAsync(decimal amount);

    [Transaction(TransactionOption.Join)]
    Task WithdrawAsync(decimal amount);

    [Transaction(TransactionOption.CreateOrJoin)]
    Task<decimal> GetBalanceAsync();
}

public interface ITransferGrain : IGrainWithGuidKey
{
    [Transaction(TransactionOption.Create)]
    Task TransferAsync(string fromAccountId, string toAccountId, decimal amount);
}

internal sealed class AccountGrain(
    [TransactionalState("balance")] ITransactionalState<AccountBalance> balance)
    : Grain, IAccountGrain
{
    public Task DepositAsync(decimal amount) =>
        balance.PerformUpdate(state =>
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
            state.Value += amount;
        });

    public Task WithdrawAsync(decimal amount) =>
        balance.PerformUpdate(state =>
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
            if (state.Value < amount)
            {
                throw new InvalidOperationException("Insufficient balance.");
            }
            state.Value -= amount;
        });

    public Task<decimal> GetBalanceAsync() =>
        balance.PerformRead(state => state.Value);
}

internal sealed class TransferGrain : Grain, ITransferGrain
{
    public async Task TransferAsync(string fromAccountId, string toAccountId, decimal amount)
    {
        var source = GrainFactory.GetGrain<IAccountGrain>(fromAccountId);
        var target = GrainFactory.GetGrain<IAccountGrain>(toAccountId);
        await Task.WhenAll(source.WithdrawAsync(amount), target.DepositAsync(amount));
    }
}
```

## 3. External Client Wiring (`UseOrleansClient`)

Separate API/gateway processes connect via `UseOrleansClient` and resolve `IClusterClient` to invoke grains. Co-hosted ASP.NET Core silos can inject `IGrainFactory` directly without a separate client hop.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orleans;
using Orleans.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.UseOrleansClient(client =>
{
    client.UseLocalhostClustering();
});

using var host = builder.Build();
await host.StartAsync();

var client = host.Services.GetRequiredService<IClusterClient>();
var transfer = client.GetGrain<ITransferGrain>(Guid.NewGuid());
await transfer.TransferAsync("checking-1", "savings-2", 50.00m);
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Unstable implicit defaults, missing [Id(n)] on serialized record, memory storage in prod.
public sealed record BadTransfer(string From, string To, decimal Amount); // Missing [GenerateSerializer]!
builder.UseOrleans(s => s.UseLocalhostClustering().AddMemoryGrainStorageAsDefault()); // Single-node volatile!

// GOOD: Explicit [GenerateSerializer] + [Id(n)], environment-gated HA clustering, durable transactional store.
[GenerateSerializer]
public sealed record GoodTransfer(
    [property: Id(0)] string From,
    [property: Id(1)] string To,
    [property: Id(2)] decimal Amount);
```

## Checklist

- [ ] `ClusterOptions.ClusterId` and `ServiceId` configured explicitly and identically across all silos/clients.
- [ ] Every DTO/state type carries `[GenerateSerializer]` and stable, non-reused `[Id(n)]` properties.
- [ ] `UseLocalhostClustering` and `AddMemoryGrainStorage*` are gated strictly to local dev/tests.
- [ ] Transactional methods annotate `TransactionOption` accurately and avoid non-transactional side effects inside `PerformUpdate`.
