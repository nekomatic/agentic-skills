# 07. Hosting, ASP.NET Core, AI, Search, and Vector

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Aspire AppHost Sidecar Wiring](#1-aspire-apphost-sidecar-wiring)
- [2. Secret Store Configuration Provider in ASP.NET Core](#2-secret-store-configuration-provider-in-aspnetcore)
- [3. Source-Generated Search and Vector Indexes](#3-source-generated-search-and-vector-indexes)
- [4. Microsoft.Extensions.AI Chat Client Bridge](#4-microsoftextensionsai-chat-client-bridge)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `CommunityToolkit.Aspire.Hosting.Dapr` for local multi-service orchestration
with sidecars. Use `Dapr.Extensions.Configuration` to bind Dapr secrets into
`IConfiguration`, `Dapr.Search` / `Dapr.Vector` for source-generated search and
embedding collections, and `Dapr.AI.Microsoft.Extensions` to expose Dapr
conversation components as `Microsoft.Extensions.AI.IChatClient`.

## 1. Aspire AppHost Sidecar Wiring

```csharp
using CommunityToolkit.Aspire.Hosting.Dapr;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddProject<Projects.BackendApp>("be")
    .WithDaprSidecar(new DaprSidecarOptions
    {
        AppPort = 5247,
        DaprHttpPort = 50001
    });

builder.AddProject<Projects.FrontendApp>("fe")
    .WithDaprSidecar(new DaprSidecarOptions
    {
        AppPort = 5054,
        DaprHttpPort = 50000
    });

builder.Build().Run();
```

## 2. Secret Store Configuration Provider in ASP.NET Core

Pass an explicit `DaprSecretDescriptor[]` allow-list instead of loading every
secret in the store, and specify a startup wait timeout for sidecar readiness.

```csharp
using Dapr.Client;
using Dapr.Extensions.Configuration;

var builder = WebApplication.CreateBuilder(args);
var daprClient = new DaprClientBuilder().Build();
builder.Services.AddSingleton(daprClient);

var descriptors = new[]
{
    new DaprSecretDescriptor("Payments:ApiKey"),
    new DaprSecretDescriptor("Database:ConnectionString")
};

builder.Configuration.AddDaprSecretStore("app-secrets", descriptors, daprClient, TimeSpan.FromSeconds(10));
```

## 3. Source-Generated Search and Vector Indexes

Use `IndexingMode.WaitForCompletion` with an explicit timeout when a write must
be immediately visible to subsequent queries, and always inspect `FailedItems`
even when `Ack == IndexAck.Completed`.

```csharp
using System.Text.Json;
using Dapr.Search;
using Dapr.Search.Extensions;
using Dapr.Vector;
using Dapr.Vector.Extensions;
using Microsoft.Extensions.DependencyInjection;

[SearchIndex("searchstore", "products-idx")]
public partial interface IProductSearch : IDaprSearchIndex<CatalogItem>;

[VectorCollection("vectorstore", "products-vec")]
public partial interface IProductVectors : IDaprVectorCollection<CatalogItem>;

public sealed record CatalogItem(string Title, decimal Price);

internal static class DiscoveryDemo
{
    public static void Register(IServiceCollection services)
    {
        services.AddDaprSearchClient().AddProductSearch();
        services.AddDaprVectorClient().AddProductVectors();
    }

    public static async Task<SearchResult<CatalogItem>> IndexAndFindAsync(IProductSearch search, CancellationToken ct)
    {
        var opts = new IndexingOptions
        {
            Mode = IndexingMode.WaitForCompletion,
            WaitTimeout = TimeSpan.FromSeconds(20),
            OnWaitTimeout = IndexingWaitTimeoutAction.FailRequest
        };
        var write = await search.IndexDocumentsAsync([new("1", new CatalogItem("Dapr guide", 29m))], opts, cancellationToken: ct);
        if (write.FailedItems.Count > 0 || write.Ack != IndexAck.Completed)
        {
            throw new InvalidOperationException($"Indexing incomplete: ack={write.Ack}, failures={write.FailedItems.Count}");
        }

        return await search.SearchAsync(new SearchQuery { Text = "Dapr", IncludeContent = true }, cancellationToken: ct);
    }

    public static async Task<VectorQueryResult<CatalogItem>> QueryNearestAsync(IProductVectors vectors, float[] embedding, CancellationToken ct)
    {
        var filter = JsonSerializer.Deserialize<JsonElement>("""{"category":{"$eq":"books"}}""");
        return await vectors.QueryVectorsAsync(new VectorQuery { Vector = embedding, TopK = 5, IncludePayload = true, Filter = filter }, ct);
    }
}
```

## 4. Microsoft.Extensions.AI Chat Client Bridge

```csharp
using Dapr.AI.Conversation.Extensions;
using Dapr.AI.Microsoft.Extensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

// Registration:
// services.AddDaprConversationClient();
// services.AddDaprChatClient(opt => { opt.ConversationComponentName = "conversation"; });

internal sealed class SupportResponder(IChatClient chatClient)
{
    public async Task<string> ReplyAsync(string prompt, CancellationToken ct)
    {
        var response = await chatClient.GetResponseAsync([new ChatMessage(ChatRole.User, prompt)], cancellationToken: ct);
        return string.Join(Environment.NewLine, response.Messages.Select(m => m.Text));
    }
}
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: ignores per-item failures after Search/Vector batch upsert and loads all vault secrets indiscriminately.
// await search.IndexDocumentsAsync(docs);
// builder.Configuration.AddDaprSecretStore("app-secrets", daprClient);

// GOOD: asserts FailedItems.Count == 0 + IndexAck.Completed and scopes secret descriptors.
// var res = await search.IndexDocumentsAsync(docs, opts, cancellationToken: ct);
// if (res.FailedItems.Count > 0) throw new InvalidOperationException("Partial failure");
// builder.Configuration.AddDaprSecretStore("app-secrets", descriptors, daprClient, TimeSpan.FromSeconds(10));
```

## Checklist

- [+] Scope `AddDaprSecretStore` with explicit `DaprSecretDescriptor[]` allow-lists in production.
- [+] Use distinct `AppPort` / `DaprHttpPort` values per service inside Aspire `AppHost`.
- [+] Inspect `FailedItems` on both `IndexDocumentsAsync` and `UpsertVectorsAsync` responses.
- [+] Give cleanup calls (such as `DeleteIndexAsync`) their own bounded `CancellationTokenSource`.
- [+] Pass `JsonSerializerContext.Options` to `AddDaprVectorClient` when targeting Native AOT.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Hosting/Aspire/ServiceInvocationDemo/ServiceInvocationDemo.AppHost/AppHost.cs`,
`examples/AspNetCore/SecretStoreConfigurationProviderSample/Program.cs`,
`examples/Search/SearchExample/IProductSearch.cs`,
`examples/Search/SearchExample/Program.cs`,
`examples/Vector/VectorExample/IProductVectors.cs`,
`examples/Vector/VectorExample/Program.cs`, and
`examples/AI/MicrosoftAiExtensionsDemo/Program.cs`.
