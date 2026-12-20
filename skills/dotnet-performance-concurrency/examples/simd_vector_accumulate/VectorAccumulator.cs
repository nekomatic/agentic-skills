// Licensed under the MIT License. Original .NET 8-10 example skeleton.

using System.Diagnostics;
using System.Numerics;
using System.Numerics.Tensors;

namespace Example.Perf.SimdAccumulate;

internal sealed class VectorAccumulator
{
    private const int MaxElements = 1_048_576;

    internal NumericSummary SummarizePair(
        ReadOnlySpan<float> values,
        ReadOnlySpan<float> weights)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Length, MaxElements);
        ArgumentOutOfRangeException.ThrowIfNotEqual(values.Length, weights.Length);

        if (values.IsEmpty)
        {
            return new NumericSummary(0, 0f, 0f, 0f, 0f);
        }

        float sum = SumPortable(values);
        float dot = TensorPrimitives.Dot(values, weights);
        float min = TensorPrimitives.Min(values);
        float max = TensorPrimitives.Max(values);

        Debug.Assert(min <= max);
        return new NumericSummary(values.Length, sum, dot, min, max);
    }

    internal float SumPortable(ReadOnlySpan<float> values)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Length, MaxElements);

        int i = 0;
        float total = 0f;

        if (Vector.IsHardwareAccelerated && values.Length >= Vector<float>.Count)
        {
            Vector<float> acc = Vector<float>.Zero;
            int vectorLimit = values.Length - Vector<float>.Count;

            for (; i <= vectorLimit; i += Vector<float>.Count)
            {
                var chunk = new Vector<float>(values.Slice(i, Vector<float>.Count));
                acc += chunk;
            }

            total = Vector.Sum(acc);
        }

        // Scalar tail covers remaining elements (values.Length % Vector<float>.Count).
        for (; i < values.Length; i++)
        {
            total += values[i];
        }

        return total;
    }

    internal float CosineSimilarityBounded(
        ReadOnlySpan<float> left,
        ReadOnlySpan<float> right)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(left.Length, MaxElements);
        ArgumentOutOfRangeException.ThrowIfNotEqual(left.Length, right.Length);

        if (left.IsEmpty)
        {
            return 0f;
        }

        return TensorPrimitives.CosineSimilarity(left, right);
    }
}
