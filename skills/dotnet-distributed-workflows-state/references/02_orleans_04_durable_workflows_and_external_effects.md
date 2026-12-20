# `DurableWorkflows`, `ExternalEffects`, and Aspire `AppHost`

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/DurableWorkflows/DurableWorkflows.Service/Program.cs`, `WorkflowGrain.cs`, `ExternalEffects.cs`, `ActivityGrains.cs`, `WorkflowEndpoints.cs`, and `DurableWorkflows.AppHost/Program.cs`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. Aspire `AppHost` Orchestration (`AddOrleans`)](#1-aspire-apphost-orchestration-addorleans)
- [2. Silo Wiring for `AddJournaling`, `UseAzureBlobDurableJobs`, and `AddDurableTasks`](#2-silo-wiring-for-addjournaling-useazureblobdurablejobs-and-adddurabletasks)
- [3. Replay-Safe `DurableGrain` Saga with `WhenAllCompleted` and `Shielded`](#3-replay-safe-durablegrain-saga-with-whenallcompleted-and-shielded)
- [4. `ExternalEffects` Pattern for Irreversible Side Effects](#4-externaleffects-pattern-for-irreversible-side-effects)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use Orleans `DurableGrain` and `DurableTask<T>` when orchestrating multi-step business workflows, human approval waits (`DurableSignal<T>`), fan-out/fan-in steps, or compensating sagas that must survive deactivation and silo crashes. Pair irreversible HTTP/email/payment calls with the `ExternalEffects` pattern.

## 1. Aspire `AppHost` Orchestration (`AddOrleans`)

Wire Redis clustering and Azure Blob durable storage once in the Aspire `AppHost` so replicated silos share clustering and journal state automatically.

```csharp
using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var redis = builder.AddRedis("clustering");
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(cfg => cfg.WithLifetime(ContainerLifetime.Persistent));
var blobs = storage.AddBlobs("durable-state");

var orleans = builder.AddOrleans("default")
    .WithClustering(redis);

builder.AddProject<Projects.MyWorkflow_Service>("service")
    .WithReference(orleans)
    .WithReference(blobs)
    .WaitFor(redis)
    .WaitFor(blobs)
    .WithReplicas(2)
    .WithExternalHttpEndpoints();

builder.Build().Run();
```

## 2. Silo Wiring for `AddJournaling`, `UseAzureBlobDurableJobs`, and `AddDurableTasks`

Share the `AzureBlobJournalStorage` provider between grain journals and Durable Jobs so every replica recovers identical task state and delays.

```csharp
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Durable.Journaling;
using Orleans.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.AddKeyedRedisClient("clustering");
builder.AddAzureBlobServiceClient("durable-state");

builder.UseOrleans(siloBuilder =>
{
    siloBuilder
        .AddJournaling()
        .UseAzureBlobDurableJobs(options => options.ContainerName = "durable-workflows")
        .Configure<JournaledStateManagerOptions>(options => options.JournalFormatKey = "orleans-binary")
        .AddDurableTasks(options => options.ResultRetentionPeriod = TimeSpan.FromHours(24));
});

builder.Services.AddOptions<AzureBlobJournalStorageOptions>()
    .Configure<BlobServiceClient>((options, client) => options.BlobServiceClient = client);
```

## 3. Replay-Safe `DurableGrain` Saga with `WhenAllCompleted` and `Shielded`

Every child step uses a stable `.WithId(...)` beneath the workflow root. Use `DurableTask.Current.UtcNow` for deadlines, and `.Shielded` for compensation steps that must finish even when cancellation is requested.

```csharp
using Orleans;
using Orleans.Durable.Journaling;
using Orleans.Durable.Tasks;

public interface IOrderSagaGrain : IGrainWithStringKey
{
    DurableTask<bool> RunAsync(TimeSpan holdPeriod);
}

public interface IInventoryStepGrain : IGrainWithStringKey
{
    DurableTask ReserveAsync(string operationId);
    DurableTask ReleaseAsync(string operationId);
}

internal sealed class OrderSagaGrain : DurableGrain, IOrderSagaGrain
{
    public async DurableTask<bool> RunAsync(TimeSpan holdPeriod)
    {
        var orderId = this.GetPrimaryKeyString();
        var inventory = GrainFactory.GetGrain<IInventoryStepGrain>(orderId);

        var prepared = await DurableTask.WhenAllCompleted(
            [inventory.ReserveAsync($"{orderId}:reserve")])
            .WithId("prepare");
        var reserve = prepared[0];

        try
        {
            await reserve;
            await DurableTask.Delay(holdPeriod).WithId("hold");
            return true;
        }
        catch (OperationCanceledException) when (DurableTask.Current.IsTaskCancellationRequested)
        {
            if (reserve.Status is DurableTaskStatus.CompletedSuccessfully)
            {
                // Shielded child completes compensation despite workflow cancellation.
                await inventory.ReleaseAsync($"{orderId}:release")
                    .WithId("release")
                    .Shielded();
            }

            return false;
        }
    }
}
```

## 4. `ExternalEffects` Pattern for Irreversible Side Effects

Treat external gateways (payments, emails) as separate durable state machines keyed by a deterministic hash of `(owner, ExecutionId, Incarnation, OperationId, Occurrence)`. Classify every outcome explicitly as `Applied`, `Rejected`, `ProvenNoEffect`, or `Unknown`, and reconcile `Unknown` outcomes before retrying non-idempotent actions (`Email`).

```csharp
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orleans.Durable.Tasks;

[GenerateSerializer]
public sealed record DeterministicEffectKey(
    [property: Id(0)] string ExecutionId,
    [property: Id(1)] Guid Incarnation,
    [property: Id(2)] string OperationId,
    [property: Id(3)] int Occurrence)
{
    public static DeterministicEffectKey Capture(string operationId, int occurrence = 0) =>
        new(DurableTask.Current.Id.ToString(), DurableTask.Current.Incarnation, operationId, occurrence);

    public string ComputeProviderKey(string owner) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new[]
            {
                owner,
                ExecutionId,
                Incarnation.ToString("N"),
                OperationId,
                Occurrence.ToString(System.Globalization.CultureInfo.InvariantCulture)
            }))));
}
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: Non-deterministic clock + missing WithId + unshielded compensation.
var deadline = DateTimeOffset.UtcNow.AddHours(1); // Different on every replay!
await inventory.ReleaseAsync($"{orderId}:release"); // Skipped when workflow is canceled!

// GOOD: Durable clock + stable WithId + Shielded compensation.
var deadline = DurableTask.Current.UtcNow.AddHours(1);
await inventory.ReleaseAsync($"{orderId}:release").WithId("release").Shielded();
```

## Checklist

- [ ] Every child `DurableTask`, signal wait, and delay assigns an explicit, branch-stable `.WithId(...)`.
- [ ] All workflow deadlines derive from `DurableTask.Current.UtcNow`, never `DateTimeOffset.UtcNow`.
- [ ] Compensation steps executed inside cancellation handlers call `.Shielded`.
- [ ] External irreversible side effects record deterministic provider keys and distinguish `Unknown` from `ProvenNoEffect`.
