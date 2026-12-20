// Original .NET 8--10 MIT illustration (not a standalone compilable project).
// Pair with generated protobuf stubs matching Telemetry.TelemetryBase / Telemetry.TelemetryClient.

namespace Example.Realtime.Grpc;

internal sealed record MetricSampleDto(
    string DeviceId,
    long Sequence,
    double Value,
    DateTimeOffset RecordedAtUtc);

internal readonly record struct MetricAckDto(long Sequence, bool Accepted);

internal sealed record TelemetrySummaryDto(long MessagesProcessed, long BytesReceived);
