# Cloud Hosting: AWS DynamoDB, Google Firestore, Blazor, and `ShoppingCart`

> **Upstream attribution**: Patterns distilled from `dotnet/orleans` (MIT, `main @ 5fed23e`): `samples/AWS/`, `samples/GoogleFirestore/`, `samples/Blazor/`, `samples/ShoppingCart/`. Target frameworks capped at `.NET 8/9/10`.

## Contents

- [When to Apply](#when-to-apply)
- [1. AWS Hosting with DynamoDB Clustering & Grain Storage](#1-aws-hosting-with-dynamodb-clustering--grain-storage)
- [2. Google Cloud Hosting with Firestore Clustering & Directory](#2-google-cloud-hosting-with-firestore-clustering--directory)
- [3. Co-Hosted Blazor Server with `IGrainFactory` / Services](#3-co-hosted-blazor-server-with-igrainfactory--services)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)

## When to Apply

Use this reference when deploying Orleans silos onto AWS (`DynamoDB`), Google Cloud (`Firestore`), or co-hosting an ASP.NET Core / Blazor Server frontend (`ShoppingCart` / `BlazorServer` architecture) inside the silo process.

## 1. AWS Hosting with DynamoDB Clustering & Grain Storage

Pair `UseDynamoDBClustering` with `AddDynamoDBGrainStorageAsDefault` (and a dedicated `"PubSubStore"` if using streams). Let the AWS SDK resolve credentials from IAM task/instance roles rather than hardcoded access keys.

```csharp
using Microsoft.Extensions.Hosting;
using Orleans.Configuration;
using Orleans.Hosting;

internal static class AwsOrleansHost
{
    public static IHostApplicationBuilder AddAwsOrleansSilo(this IHostApplicationBuilder builder)
    {
        var region = builder.Configuration["AWS:Region"] ?? throw new InvalidOperationException("AWS:Region is required.");

        builder.UseOrleans(siloBuilder =>
        {
            siloBuilder
                .Configure<ClusterOptions>(options =>
                {
                    options.ClusterId = builder.Configuration["Orleans:ClusterId"] ?? "shop-aws";
                    options.ServiceId = builder.Configuration["Orleans:ServiceId"] ?? "shop-service";
                })
                .UseDynamoDBClustering(options =>
                {
                    options.Service = region;
                    options.TableName = builder.Configuration["Orleans:ClusteringTable"] ?? "OrleansCluster";
                })
                .AddDynamoDBGrainStorageAsDefault(options =>
                {
                    options.Service = region;
                    options.TableName = builder.Configuration["Orleans:StateTable"] ?? "OrleansState";
                })
                .AddDynamoDBGrainStorage("PubSubStore", options =>
                {
                    options.Service = region;
                    options.TableName = builder.Configuration["Orleans:PubSubTable"] ?? "OrleansPubSub";
                });
        });

        return builder;
    }
}
```

## 2. Google Cloud Hosting with Firestore Clustering & Directory

On GCP, `UseFirestoreClustering` and `UseFirestoreGrainDirectoryAsDefault` provide durable membership and grain directory lookups. Gate `EmulatorHost` strictly to local development.

```csharp
using System.Net;
using Microsoft.Extensions.Hosting;
using Orleans.Configuration;
using Orleans.Hosting;

internal static class FirestoreOrleansHost
{
    public static IHostApplicationBuilder AddFirestoreOrleansSilo(this IHostApplicationBuilder builder)
    {
        var projectId = builder.Configuration["GoogleCloud:ProjectId"]
            ?? throw new InvalidOperationException("GoogleCloud:ProjectId is required.");
        var rootCollection = builder.Configuration["GoogleCloud:RootCollectionName"] ?? "OrleansCluster";
        var emulatorHost = builder.Environment.IsDevelopment()
            ? builder.Configuration["GoogleCloud:EmulatorHost"]
            : null;

        builder.UseOrleans(siloBuilder =>
        {
            siloBuilder
                .Configure<ClusterOptions>(options =>
                {
                    options.ClusterId = "shop-gcp";
                    options.ServiceId = "shop-service";
                })
                .Configure<EndpointOptions>(options => options.AdvertisedIPAddress = IPAddress.Loopback)
                .UseFirestoreClustering(options =>
                {
                    options.ProjectId = projectId;
                    options.RootCollectionName = rootCollection;
                    options.EmulatorHost = emulatorHost;
                })
                .UseFirestoreGrainDirectoryAsDefault(options =>
                {
                    options.ProjectId = projectId;
                    options.RootCollectionName = rootCollection;
                    options.EmulatorHost = emulatorHost;
                });
        });

        return builder;
    }
}
```

Note: Replace `IPAddress.Loopback` with the container/pod advertised IP in multi-node Kubernetes/Cloud Run deployments.

## 3. Co-Hosted Blazor Server with `IGrainFactory` / Services

In the `BlazorServer` and `ShoppingCart` pattern, the ASP.NET Core host runs Orleans in-process via `builder.UseOrleans(...)`, and UI services inject `IGrainFactory` (no extra client network hop). Keep grain calls async and cancel-safe inside UI components.

```csharp
using Microsoft.Extensions.Logging;
using Orleans;

public interface ICartGrain : IGrainWithStringKey
{
    Task AddItemAsync(string sku, int quantity);
    Task<int> GetTotalItemsAsync();
}

internal sealed class CartFrontendService(
    IGrainFactory grainFactory,
    ILogger<CartFrontendService> logger)
{
    public async Task AddAsync(string userId, string sku, int quantity)
    {
        var cart = grainFactory.GetGrain<ICartGrain>(userId);
        await cart.AddItemAsync(sku, quantity);
        logger.LogDebug("Added {Qty} x {Sku} to cart {UserId}", quantity, sku, userId);
    }

    public Task<int> GetCountAsync(string userId) =>
        grainFactory.GetGrain<ICartGrain>(userId).GetTotalItemsAsync();
}
```

For `BlazorWasm` clients, NEVER embed `Orleans.Client` in the browser; expose an authenticated ASP.NET Core HTTP/Minimal API BFF that translates requests to `IClusterClient` or `IGrainFactory` calls.

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: Hardcoded AWS secret key + AdvertisedIPAddress.Loopback in multi-pod cloud + named memory store in prod.
options.AccessKey = "AKIA..."; // Never embed static cloud credentials!
siloBuilder.Configure<EndpointOptions>(o => o.AdvertisedIPAddress = IPAddress.Loopback); // Pods cannot reach each other!
siloBuilder.AddMemoryGrainStorage("shopping-cart"); // Carts vanish on every rollout!

// GOOD: IAM/ADC workload identity, pod-resolvable AdvertisedIPAddress, durable cloud grain storage.
siloBuilder.AddDynamoDBGrainStorage("shopping-cart", o =>
{
    o.Service = region;
    o.TableName = tableName;
});
```

## Checklist

- [ ] Cloud credentials come from IAM roles, workload identity, or ADC -- never hardcoded keys.
- [ ] `EndpointOptions.AdvertisedIPAddress` is set to the routable pod/VM IP in multi-silo deployments (never `Loopback`).
- [ ] Named grain stores (e.g., `"shopping-cart"`, `"PubSubStore"`) are backed by durable cloud storage in staging/prod.
- [ ] Blazor WASM clients call an authenticated HTTP API layer, never direct Orleans gateway sockets.
