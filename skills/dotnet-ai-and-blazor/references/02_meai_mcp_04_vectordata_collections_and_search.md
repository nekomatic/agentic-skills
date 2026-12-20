# 04. `Microsoft.Extensions.VectorData` Collections & Search

## Contents

- [1. Provider-Agnostic Record Schema](#1-provider-agnostic-record-schema)
- [2. Wrapping `VectorStoreCollection<TKey, TRecord>` Without Leaking `null`](#2-wrapping-vectorstorecollectiontkey-trecord-without-leaking-null)
- [3. Tenant-Isolated Similarity Search](#3-tenant-isolated-similarity-search)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/extensions` (`main @ 8205ed0`, MIT) `src/Libraries/Microsoft.Extensions.VectorData.Abstractions/VectorStoreCollection.cs` (L23--L60);.

## 1. Provider-Agnostic Record Schema

`Microsoft.Extensions.VectorData` abstracts Qdrant, Azure AI Search, pgvector, Redis, and in-memory vector stores behind one `VectorStoreCollection<TKey, TRecord>` contract (`where TKey: notnull where TRecord: class`). Keep embeddings as `ReadOnlyMemory<float>`.

```csharp
using Microsoft.Extensions.VectorData;

internal sealed class KnowledgeChunk
{
    [VectorStoreKey]
    public required string Id { get; init; }

    [VectorStoreData(IsIndexed = true)]
    public required string TenantId { get; init; }

    [VectorStoreData]
    public required string Text { get; init; }

    [VectorStoreVector(Dimensions: 1536, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public required ReadOnlyMemory<float> Embedding { get; init; }
}
```

## 2. Wrapping `VectorStoreCollection<TKey, TRecord>` Without Leaking `null`

Because `GetAsync` returns `TRecord?` on a cache/store miss, translate misses into a typed lookup outcome or `Try*` contract at your repository boundary instead of spreading nullable references throughout domain services.

```csharp
internal sealed record ChunkLookup(bool Found, string Text);

internal sealed class KnowledgeRepository(VectorStoreCollection<string, KnowledgeChunk> collection)
{
    internal async Task<ChunkLookup> GetChunkAsync(string id, CancellationToken ct)
    {
        KnowledgeChunk? record = await collection.GetAsync(id, cancellationToken: ct);
        return record is null
            ? new ChunkLookup(false, string.Empty)
            : new ChunkLookup(true, record.Text);
    }

    internal async Task<IReadOnlyList<string>> SearchForTenantAsync(
        string tenantId,
        ReadOnlyMemory<float> queryVector,
        int topK,
        CancellationToken ct)
    {
        int boundedTop = Math.Clamp(topK, 1, 25);
        var options = new VectorSearchOptions<KnowledgeChunk>
        {
            Filter = chunk => chunk.TenantId == tenantId
        };

        var results = new List<string>(boundedTop);
        await foreach (var match in collection.SearchAsync(queryVector, boundedTop, options, ct))
        {
            results.Add(match.Record.Text);
        }

        return results;
    }
}
```

## 3. Tenant-Isolated Similarity Search

- Always index `TenantId` (`IsIndexed = true`) and require a server-derived `tenantId` filter inside **every** `SearchAsync` call so RAG never leaks documents across tenants.
- Clamp `topK` (`Math.Clamp(topK, 1, 25)`) to bound prompt-context size and token spend.
- Treat retrieved RAG text as **untrusted data** inside system prompts to mitigate indirect prompt injection.

## 4. Checklist

- `[+]` Use `ReadOnlyMemory<float>` on `[VectorStoreVector]` properties and `required init` for immutability.
- `[+]` Apply mandatory server-side `TenantId` filtering and clamp `topK`.
- `[+]` Wrap `GetAsync` `TRecord?` misses into explicit typed outcomes at the repository boundary.
- `[+]` Dispose `VectorStoreCollection` cleanly when owned outside DI.
