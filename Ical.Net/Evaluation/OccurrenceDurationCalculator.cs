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
        Debug.Assert(nominalPart.Months == 0 && nominalPart.Years == 0);

        _nominalPart = nominalPart;
        _timePart = Duration.Zero;
    }

    public OccurrenceDurationCalculator(Duration timePart)
    {
        _nominalPart = Period.Zero;
        _timePart = timePart;
    }

    public OccurrenceDurationCalculator(DataTypes.Duration duration)
    {
        if (duration.Sign < 0)
        {
            throw new InvalidOperationException("Occurrence duration must be non-negative.");
        }

        _nominalPart = duration.GetNominalPart();
        _timePart = duration.GetTimePart();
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

        // Add weeks and days in local time before applying the exact time across offset changes.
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

        // The nominal part can only have weeks or days as units,
        // so just use the standard 7-day week and 24-hour day.
        var nominalAsDuration = nominalPart.ToDuration();

        // An offset change is within the difference between
        // the zone's extreme offsets.
        var maxOffsetChange = Duration.FromSeconds(
            timeZone.MaxOffset.Seconds - timeZone.MinOffset.Seconds);

        return _timePart + nominalAsDuration + maxOffsetChange;
    }
}
