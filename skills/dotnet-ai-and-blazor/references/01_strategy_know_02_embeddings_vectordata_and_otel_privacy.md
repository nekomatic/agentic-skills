# 02. Embeddings, `VectorData` & OpenTelemetry Privacy (.NET 8--10)

## Contents

- [Zero-Copy Embeddings (`ReadOnlyMemory<float>`)](#zero-copy-embeddings-readonlymemoryfloat)
- [`Microsoft.Extensions.VectorData` (`VectorStoreCollection`)](#microsoftextensionsvectordata-vectorstorecollection)
- [OpenTelemetry Privacy & Cardinality Rules](#opentelemetry-privacy--cardinality-rules)
- [Verification Checklist](#verification-checklist)

## Zero-Copy Embeddings (`ReadOnlyMemory<float>`)

Attributed to `dotnet/ai-samples @ b4933e6` (`TextEmbedding.cs` L7-L13):

- `embedding.Vector` is already **`ReadOnlyMemory<float>`** -- never call
 `.Vector.ToArray` on hot RAG pipelines!
- Pass `.Vector` directly to vector stores or `.Vector.Span` directly to
 `TensorPrimitives.CosineSimilarity`:

```csharp
internal static class EmbeddingScorer
{
    internal static float Score(Embedding<float> left, Embedding<float> right) =>
        System.Numerics.Tensors.TensorPrimitives.CosineSimilarity(
            left.Vector.Span, right.Vector.Span);
}
```

## `Microsoft.Extensions.VectorData` (`VectorStoreCollection`)

Attributed to `dotnet/extensions @ 8205ed0`
(`Microsoft.Extensions.VectorData.Abstractions/VectorStoreCollection.cs` L23-L60):

- `VectorStoreCollection<TKey, TRecord>` enforces `where TKey: notnull where TRecord: class`
 with provider-agnostic `GetAsync`, `UpsertAsync`, `DeleteAsync`,
 `SearchAsync`, and `EnsureCollectionExistsAsync`.
- Annotate models with `[VectorStoreKey]`, `[VectorStoreData(IsIndexed = true)]`,
 and `[VectorStoreVector(dimensions:..., DistanceFunction = DistanceFunction.CosineSimilarity)]`.
- **Null-hygiene boundary**: `GetAsync` returns `TRecord?` on miss -- convert
 immediately to `Option<TRecord>` or `ErrorOr<TRecord>` at your repository
 boundary instead of propagating raw `null` through services.
- Always apply tenant filter predicates in `VectorSearchOptions` on
 multi-tenant RAG queries to prevent cross-tenant document leakage!

## OpenTelemetry Privacy & Cardinality Rules

Attributed to `dotnet/ai-samples @ b4933e6` (`OpenTelemetry.cs` L10-L21) and
`modelcontextprotocol/csharp-sdk @ 09dafc9` (`AspNetCoreMcpServer/Program.cs`
L39-L46):

- `[-]` **Never ship `o.EnableSensitiveData = true`** in production -- it dumps
 raw user prompts, secrets, tool args, and LLM completions into trace stores.
- `[-]` **Never use `Guid.NewGuid.ToString`** as an `ActivitySource` name
 or leave `TracerProvider` undisposed.
- `[-]` **Never call `.AddSource("*")` or `.AddMeter("*")`** -- wildcard
 subscriptions cause massive collector cost and cardinality explosions.

## Verification Checklist

- `[ ]` Embedding pipelines consume `ReadOnlyMemory<float>` / `.Span` with zero `.ToArray` copies.
- `[ ]` Multi-tenant vector searches always filter by authenticated tenant ID.
- `[ ]` `VectorStoreCollection.GetAsync` misses wrap into `Option<T>` / `ErrorOr<T>`.
- `[ ]` OTel registers explicit source/meter names with `EnableSensitiveData = false`.
