// Licensed under the MIT License. Original .NET 8-10 example skeleton.

namespace Example.Perf.SimdAccumulate;

internal readonly record struct NumericSummary(
    int Count,
    float Sum,
    float DotProduct,
    float Min,
    float Max);
