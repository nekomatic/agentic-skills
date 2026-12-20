// Licensed under the MIT License. Original .NET 8-10 example skeleton.

namespace Example.Perf.ChannelsWorker;

internal sealed record WorkItem
{
    public required string Id { get; init; }
    public required string Category { get; init; }
    public required DateTimeOffset EnqueuedUtc { get; init; }
    public required ReadOnlyMemory<byte> Payload { get; init; }
}
