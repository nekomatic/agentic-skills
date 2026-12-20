// Licensed under the MIT License. Original .NET 8-10 example skeleton.

namespace Example.Perf.R3Lifetimes;

internal sealed record StreamSnapshot
{
    public required long Sequence { get; init; }
    public required string Key { get; init; }
    public required double Value { get; init; }
    public required DateTimeOffset CapturedUtc { get; init; }
}
