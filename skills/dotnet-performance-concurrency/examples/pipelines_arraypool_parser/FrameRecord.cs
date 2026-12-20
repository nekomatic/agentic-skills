// Licensed under the MIT License. Original .NET 8-10 example skeleton.

namespace Example.Perf.PipelinesParser;

internal readonly record struct FrameHeader(int PayloadLength, byte Flags);

internal sealed record FrameRecord
{
    public required long Sequence { get; init; }
    public required string Command { get; init; }
    public required int PayloadBytes { get; init; }
}
