# Time, `NodaTime`, `TimeProvider`, Globalization & i18n

## Contents

- [1. `StringComparison.Ordinal*` & the Turkish-I Hazard](#1-stringcomparisonordinal--the-turkish-i-hazard)
- [2. Invariant Wire Formatting & `ISpanFormattable`](#2-invariant-wire-formatting--ispanformattable)
- [3. `TimeProvider` & `FakeTimeProvider` (BCL)](#3-timeprovider--faketimeprovider-bcl)
- [4. `NodaTime` Core Types, IANA TZDB & DST Resolvers](#4-nodatime-core-types-iana-tzdb--dst-resolvers)
- [5. Deterministic Testing with `IClock` & `FakeClock`](#5-deterministic-testing-with-iclock--fakeclock)
- [6. `Humanizer` Presentation Formatting](#6-humanizer-presentation-formatting)
- [7. `Jeffijoe.MessageFormat` (ICU Pluralization & Select)](#7-jeffijoemessageformat-icu-pluralization--select)
- [8. BCL vs. `NodaTime` Matrix & Checklist](#8-bcl-vs-nodatime-matrix--checklist)

## 1. `StringComparison.Ordinal*` & the Turkish-I Hazard

Under `tr-TR` and `az-Latn-AZ` locales, lowercasing `'I'` yields dotless
U+0131 instead of ASCII `'i'`. Calling `header.ToLower() == "bearer"` fails
silently, causes auth bypasses, and allocates a new string.

- Always pass `StringComparison.Ordinal` or `StringComparison.OrdinalIgnoreCase`
  on spans and strings for protocol tokens, identifiers, config keys, and paths.
- Always pass `StringComparer.Ordinal` or `OrdinalIgnoreCase` to
  `Dictionary`, `HashSet`, `FrozenDictionary`, and `FrozenSet`.
- Enforce `CA1304`, `CA1309`, and `MA0074` in `.editorconfig`.

```csharp
internal static class ProtocolChecks
{
    internal static bool IsBearerScheme(ReadOnlySpan<char> scheme) =>
        scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase);

    internal static bool MatchesConfigKey(ReadOnlySpan<char> key, ReadOnlySpan<char> expected) =>
        key.Equals(expected, StringComparison.Ordinal);
}
```

## 2. Invariant Wire Formatting & `ISpanFormattable`

| Context | Culture | Example |
| --- | --- | --- |
| JSON, CSV, SQL, URLs, logs, config | `CultureInfo.InvariantCulture` | `1234.56` |
| End-user display UI | Explicit request `CultureInfo` | `1.234,56` (`de-DE`) |

Implement `ISpanFormattable` on `readonly record struct` domain values so
interpolated string handlers and structured loggers write straight into
stack/pooled buffers with zero intermediate string allocations.

```csharp
using System.Globalization;

internal readonly record struct MetricSample(int SensorId, double Value) : ISpanFormattable
{
    public bool TryFormat(
        Span<char> destination,
        out int charsWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        IFormatProvider active = provider ?? CultureInfo.InvariantCulture;
        if (!SensorId.TryFormat(destination, out int w1, format, active) || destination.Length <= w1)
        {
            charsWritten = 0;
            return false;
        }

        destination[w1] = ':';
        if (!Value.TryFormat(destination[(w1 + 1)..], out int w2, "G", active))
        {
            charsWritten = 0;
            return false;
        }

        charsWritten = w1 + 1 + w2;
        return true;
    }

    public string ToString(string? format, IFormatProvider? formatProvider) =>
        string.Create(formatProvider ?? CultureInfo.InvariantCulture, $"{SensorId}:{Value}");
}
```

## 3. `TimeProvider` & `FakeTimeProvider` (BCL)

Inject `System.TimeProvider` (`.NET 8+`) everywhere wall-clock reads, delays,
or timers occur. Register `TimeProvider.System` once at composition root.
`TimeProvider` supports:
- `GetUtcNow()` / `GetLocalNow()`
- `GetTimestamp()` / `GetElapsedTime(long start)` (monotonic, immune to NTP jumps)
- `CreateTimer(...)`

In tests, substitute `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`)
and call `fakeTime.Advance(...)` to verify expirations, retries, and timers
deterministically without `Task.Delay` or `Thread.Sleep`.

## 4. `NodaTime` Core Types, IANA TZDB & DST Resolvers

`NodaTime` (Apache-2.0) separates timeline instants from calendar concepts at
the type level:

| Type | Meaning |
| --- | --- |
| `Instant` | Absolute point on global UTC timeline (logs, audit, storage) |
| `LocalDate` / `LocalTime` / `LocalDateTime` | Wall-clock date/time without zone |
| `DateTimeZone` | Zone rules (`DateTimeZoneProviders.Tzdb["America/New_York"]`) |
| `ZonedDateTime` | `LocalDateTime` anchored to a specific `DateTimeZone` + `Offset` |
| `Duration` / `Period` | Exact elapsed time vs. calendar units (`1 month`) |

**Never assume every local day has 24 hours.** Advancing a recurring schedule
across spring-forward gaps or fall-back overlaps requires advancing the
`LocalDate` and resolving with an explicit `ZoneLocalMappingResolver` (for
example `Resolvers.LenientResolver` or a custom strict/skip/earlier policy):

```csharp
using NodaTime;
using NodaTime.TimeZones;

internal static class ScheduleMath
{
    private static readonly ZoneLocalMappingResolver JobPolicy =
        Resolvers.CreateMappingResolver(Resolvers.ReturnLater, Resolvers.ReturnEndOfIntervalBefore);

    internal static ZonedDateTime ResolveNextDaily(ZonedDateTime current, DateTimeZone zone)
    {
        LocalDateTime nextLocal = current.LocalDateTime.Date.PlusDays(1).At(current.LocalDateTime.TimeOfDay);
        return zone.ResolveLocal(nextLocal, JobPolicy);
    }
}
```

Persist the IANA zone ID (`Europe/Berlin`) plus `LocalDateTime` for future
recurring events so TZDB government rule updates apply cleanly.

## 5. Deterministic Testing with `IClock` & `FakeClock`

Register `services.AddSingleton<IClock>(SystemClock.Instance);` once in DI
startup; inject `IClock` into domain policies. Never call
`SystemClock.Instance.GetCurrentInstant()` directly inside services. Test with
`new FakeClock(Instant.FromUtc(...))` covering exact boundary instants,
spring-forward gaps, fall-back overlaps, and leap days (`2024-02-29`).

## 6. `Humanizer` Presentation Formatting

Use `Humanizer` (MIT) **strictly in presentation layers** to render natural
language relative times (`past.Humanize()`), durations
(`duration.Humanize(precision: 2)`), casing (`Pascalize`, `Kebaberize`),
quantities (`"item".ToQuantity(count)`), ordinals, and enum display labels.
Never persist humanized strings or use them as wire identifiers or cache keys;
pass an explicit `CultureInfo` when localizing outside the current UI thread.

## 7. `Jeffijoe.MessageFormat` (ICU Pluralization & Select)

Use `Jeffijoe.MessageFormat` (MIT) when `.resx` interpolation cannot express
locale-specific plural categories (`zero`, `one`, `two`, `few`, `many`, `other`
-- critical for Polish, Russian, Arabic) or nested `select` (gender/role)
patterns.

```csharp
// Pattern stored in localized resource bundle:
// "{count, plural, one {You have # pending invoice.} other {You have # pending invoices.}}"
// Nested select + plural:
// "{role, select, admin {{count, plural, one {Admin approved # item.} other {Admin approved # items.}}} other {{count, plural, one {Approved # item.} other {Approved # items.}}}}"
```

Store patterns in `.resx` or translation bundles portable across Android, iOS,
and web. Do not build MessageFormat pattern strings dynamically from untrusted
user text (treat patterns as trusted developer/translator assets).

## 8. BCL vs. `NodaTime` Matrix & Checklist

| Concept | BCL (`.NET 8--10`) | `NodaTime` | Recommendation |
| --- | --- | --- | --- |
| UTC event/audit timestamp | `DateTimeOffset` (offset 0) | `Instant` | Either; avoid `DateTime.Kind.Local` |
| Date-only / time-only | `DateOnly` / `TimeOnly` | `LocalDate` / `LocalTime` | BCL is great when no zone math needed |
| Recurring zoned schedule | `DateTimeOffset` + `TimeZoneInfo` | `ZonedDateTime` + `Resolvers` | Prefer `NodaTime` |
| Clock abstraction | `TimeProvider` / `FakeTimeProvider` | `IClock` / `FakeClock` | Pick one per bounded context |

- [ ] Zero `ToLower`/`ToUpper` used for protocol/key equality (`Ordinal*` enforced).
- [ ] Wire/log formatting passes `CultureInfo.InvariantCulture`.
- [ ] Zero `DateTime.Now` / `DateTime.UtcNow` inside domain services (inject `TimeProvider` or `IClock`).
- [ ] Recurring local schedules advance calendar dates + explicit `ZoneLocalMappingResolver` (never `+ 24h`).
- [ ] `Humanizer` output is UI-only; ICU MessageFormat handles multi-category plurals.
