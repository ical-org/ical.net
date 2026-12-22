//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using Ical.Net.CalendarComponents;
using NodaTime;

namespace Ical.Net.Evaluation;

/// <summary>
/// Evaluates a <see cref="CalendarEvent"/> to determine the dates and times for which the event occurs.
/// </summary>
internal class EventEvaluator : RecurringEvaluator
{
    protected CalendarEvent CalendarEvent => (CalendarEvent) Recurrable;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventEvaluator"/> class.
    /// </summary>
    /// <param name="evt"></param>
    public EventEvaluator(CalendarEvent evt) : base(evt) { }

    protected override IDateTimeZoneProvider TimeZoneProvider => CalendarEvent.CalendarTimeZoneProvider;

    protected override EvaluationPeriod EvaluateRDate(
        DataTypes.Period rdate,
        DateTimeZone referenceTimeZone,
        OccurrenceDurationCalculator durationCalculator)
    {
        var start = rdate.StartTime
            .ToZonedOrDefault(referenceTimeZone, TimeZoneProvider);

        ZonedDateTime end;
        if (rdate.Duration is { } duration)
        {
            if (!rdate.StartTime.HasTime && duration.HasTime)
            {
                throw new EvaluationException($"Unable to add time to date-only RDATE {rdate}");
            }

            end = start.LocalDateTime
                .Plus(duration.GetNominalPart())
                .InZoneRelativeTo(start)
                .Plus(duration.GetTimePart());
        }
        else if (rdate.EndTime is { } dtEnd)
        {
            var exactDuration = dtEnd
                .ToZonedOrDefault(referenceTimeZone, TimeZoneProvider).ToInstant() - start.ToInstant();

            ValidateDtEndDuration(exactDuration);

            end = start.Plus(exactDuration);
        }
        else
        {
            if (!rdate.StartTime.HasTime
                && CalendarEvent.Duration is { } eventDuration
                && eventDuration.HasTime)
            {
                throw new EvaluationException($"Unable to add time to date-only RDATE {rdate}");
            }

            // Use event
            end = durationCalculator.GetEnd(start);
        }

        return new EvaluationPeriod(start, end);
    }

    protected override OccurrenceDurationCalculator GetDurationCalculator(
        DateTimeZone evaluationTimeZone)
    {
        var calendarEvent = CalendarEvent;

        if (calendarEvent.Duration is { } duration)
        {
            ValidateDuration(duration);

            return new(duration.GetNominalPart(), duration.GetTimePart());
        }

        if (calendarEvent.DtStart is not { } dtStart)
        {
            throw new InvalidOperationException("DtStart must be set.");
        }

        if (calendarEvent.DtEnd is not { } dtEnd)
        {
            if (!dtStart.HasTime)
            {
                // Spec says to assume duration is one day date only (nominal, not 24 hours)
                return new(Period.FromDays(1));
            }

            // Event ends as it starts, so duration is zero.
            return OccurrenceDurationCalculator.Zero;
        }

        // The spec says specifying DTEND results in exact time,
        // but tests say that all day events should be treated
        // as a nominal duration.
        if (!dtStart.HasTime && !dtEnd.HasTime)
        {
            // Calculate nominal duration between dates. Only weeks and days
            // can be used since that is all that is allowed by the DURATION
            // value type. Since weeks are always 7 days, just get days between.
            var nominalDuration = Period.Between(dtStart.Date, dtEnd.Date, PeriodUnits.Days);

            // Check for a negative duration. Days are the only units
            // being set, so those are the only units that need to be checked.
            if (nominalDuration.Days < 0)
            {
                ThrowDtEndIsBeforeDtStart();
            }

            return new(nominalDuration);
        }

        // The spec says DtEnd MUST be the same type as DtStart.
        // Some cases can be reasonably handled though.

        // Assume a floating end is in the time zone of the event.
        ZonedDateTime zonedEnd;
        var timeZoneProvider = TimeZoneProvider;
        if (dtStart.TzId != null && dtEnd.TzId == null && dtEnd.Time != null)
        {
            var tz = timeZoneProvider[dtStart.TzId];
            zonedEnd = tz.AtLeniently(dtEnd.ToLocalDateTime());
        }
        else
        {
            zonedEnd = dtEnd.ToZonedOrDefault(evaluationTimeZone, timeZoneProvider);
        }

        var zonedStart = dtStart.ToZonedOrDefault(evaluationTimeZone, timeZoneProvider);

        var exactDuration = zonedEnd.ToInstant() - zonedStart.ToInstant();

        ValidateDtEndDuration(exactDuration);

        return new(exactDuration);
    }
}
