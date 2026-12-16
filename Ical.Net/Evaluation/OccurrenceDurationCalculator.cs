//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Diagnostics;
using NodaTime;

namespace Ical.Net.Evaluation;

internal readonly struct OccurrenceDurationCalculator
{
    private readonly Period? _nominalPart;

    private readonly Duration _timePart;

    public static OccurrenceDurationCalculator Zero => default;

    public OccurrenceDurationCalculator(Period nominalPart)
    {
        Debug.Assert(!nominalPart.HasTimeComponent);

        _nominalPart = nominalPart;
        _timePart = Duration.Zero;
    }

    public OccurrenceDurationCalculator(Duration timePart)
    {
        _nominalPart = Period.Zero;
        _timePart = timePart;
    }

    public OccurrenceDurationCalculator(Period nominalPart, Duration timePart)
    {
        Debug.Assert(!nominalPart.HasTimeComponent);

        _nominalPart = nominalPart;
        _timePart = timePart;
    }

    public ZonedDateTime GetEnd(ZonedDateTime start)
    {
        var nominalPart = _nominalPart ?? Period.Zero;

        // Skip nominal part if it is zero to skip
        // time zone conversion.
        if (nominalPart == Period.Zero)
        {
            return start.Plus(_timePart);
        }

        var end = start.LocalDateTime
            .Plus(nominalPart)
            .InZoneRelativeTo(start)
            .Plus(_timePart);

        if (end.ToInstant() < start.ToInstant())
        {
            throw new InvalidOperationException("Calculated end is before start.");
        }

        return end;
    }

    /// <summary>
    /// Get the largest duration possible in the specified time zone.
    /// </summary>
    public Duration GetMaxDuration(DateTimeZone timeZone)
    {
        var nominalPart = _nominalPart ?? Period.Zero;
        if (nominalPart == Period.Zero)
        {
            return _timePart;
        }

        // Get the maximum possible duration of the nominal part.
        // A month has up to 31 days, a year up to 366, and days can be longer across
        // an offset change (e.g. daylight saving). An offset change is within the
        // difference between the zone's extreme offsets.
        var maxNominal = Duration.FromDays((nominalPart.Years * 366)
            + (nominalPart.Months * 31) + (nominalPart.Weeks * 7) + nominalPart.Days);

        var maxOffsetChange = Duration.FromSeconds(
            timeZone.MaxOffset.Seconds - timeZone.MinOffset.Seconds);

        return _timePart + maxNominal + maxOffsetChange;
    }
}
