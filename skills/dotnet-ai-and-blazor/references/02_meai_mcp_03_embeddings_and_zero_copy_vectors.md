# 03. `IEmbeddingGenerator` & Zero-Copy `ReadOnlyMemory<float>` Vectors

## Contents

- [1. Generating Embeddings Without `.ToArray` Copies](#1-generating-embeddings-without-toarray-copies)
- [2. Zero-Copy Cosine Similarity with `TensorPrimitives`](#2-zero-copy-cosine-similarity-with-tensorprimitives)
- [3. Batching & Rate Limiting Embedding Calls](#3-batching--rate-limiting-embedding-calls)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/ai-samples` (`main @ b4933e6`, MIT) `TextEmbedding.cs` (L7--L13);.

## 1. Generating Embeddings Without `.ToArray` Copies

`Embedding<float>.Vector` is already a **`ReadOnlyMemory<float>`**. Calling `.Vector.ToArray` (seen in `TextEmbedding.cs` ) allocates a redundant heap copy on every single RAG chunk or query. Pass `.Vector` (or `.Vector.Span`) straight through!

```csharp
using Microsoft.Extensions.AI;

internal sealed class EmbeddingService(IEmbeddingGenerator<string, Embedding<float>> generator)
{
    internal async Task<ReadOnlyMemory<float>> EmbedAsync(string text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ReadOnlyMemory<float>.Empty;

        Embedding<float> embedding = await generator.GenerateAsync(text, cancellationToken: ct);
        return embedding.Vector; // Zero copy (do NOT call .ToArray()!)
    }
}
```

## 2. Zero-Copy Cosine Similarity with `TensorPrimitives`

On `.NET 8 / 9 / 10`, `System.Numerics.Tensors.TensorPrimitives.CosineSimilarity` dispatches hardware-accelerated SIMD (`AVX2`/`AVX-512`/`NEON`) directly over `ReadOnlySpan<float>` with zero heap allocations:

```csharp
using System.Numerics.Tensors;

internal static class VectorSimilarity
{
    internal static float Score(ReadOnlyMemory<float> left, ReadOnlyMemory<float> right)
    {
        if (left.Length == 0 || left.Length != right.Length)
            throw new ArgumentException("Vectors must be non-empty and equal length.");

        return TensorPrimitives.CosineSimilarity(left.Span, right.Span);
    }
}
```

## 3. Batching & Rate Limiting Embedding Calls

- Use `generator.GenerateAsync(IReadOnlyList<string> inputs,...)` in bounded chunks (for example `64--128` chunks per call) to maximize throughput while staying under provider token/request limits.
- Validate returned vector dimensions match the target `[VectorStoreVector(dimensions)]` schema before upserting.
- Never log raw document chunks or embedding float arrays into standard structured logs.

## 4. Checklist

- `[+]` Keep embedding vectors as `ReadOnlyMemory<float>` / `ReadOnlySpan<float>` end-to-end.
- `[+]` Use `TensorPrimitives.CosineSimilarity` for in-process scoring.
- `[+]` Batch document ingestion in bounded chunks and check expected vector dimensions.
- `[-]` Avoid `.Vector.ToArray` on hot ingestion or query paths.
