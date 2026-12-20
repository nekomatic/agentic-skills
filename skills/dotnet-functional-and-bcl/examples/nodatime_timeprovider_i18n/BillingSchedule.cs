using NodaTime;
using NodaTime.TimeZones;

namespace Example.TimeAndI18n;

internal sealed record BillingAnchor(string IanaZoneId, LocalTime RunTime);

internal static class BillingSchedule
{
    // Spring-forward gap -> shift forward to first valid instant after gap.
    // Fall-back overlap -> run on the earlier offset before the clock repeats.
    private static readonly ZoneLocalMappingResolver PolicyResolver =
        Resolvers.CreateMappingResolver(Resolvers.ReturnEarlier, Resolvers.ReturnStartOfIntervalAfter);

    internal static bool TryResolveNextRun(
        BillingAnchor anchor,
        Instant nowUtc,
        out ZonedDateTime nextRun)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(anchor.IanaZoneId);

        DateTimeZone? zone = DateTimeZoneProviders.Tzdb.GetZoneOrNull(anchor.IanaZoneId);
        if (zone is null)
        {
            nextRun = default;
            return false;
        }

        ZonedDateTime localNow = nowUtc.InZone(zone);
        LocalDate candidateDate = localNow.LocalDateTime.TimeOfDay < anchor.RunTime
            ? localNow.Date
            : localNow.Date.PlusDays(1);

        // Advance by calendar date (never +24 hours) so DST transitions preserve wall-clock intent.
        LocalDateTime candidateLocal = candidateDate.At(anchor.RunTime);
        nextRun = zone.ResolveLocal(candidateLocal, PolicyResolver);
        return true;
    }
}
