using NodaTime;

namespace Example.TimeAndI18n;

// Bridges BCL TimeProvider (e.g., FakeTimeProvider in tests) to NodaTime IClock
// so a single injected clock drives both BCL and NodaTime components deterministically.
internal sealed class TimeProviderClockAdapter(TimeProvider timeProvider) : IClock
{
    public Instant GetCurrentInstant() =>
        Instant.FromDateTimeOffset(timeProvider.GetUtcNow());
}

internal static class ProtocolTokenChecks
{
    internal static bool IsCurrencyCodeMatch(ReadOnlySpan<char> candidate, ReadOnlySpan<char> expected) =>
        candidate.Equals(expected, StringComparison.Ordinal);

    internal static bool IsBearerScheme(ReadOnlySpan<char> headerScheme) =>
        headerScheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase);
}
