//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.Serialization;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using Ical.Net.Proxies;
using Ical.Net.Utility;
using NodaTime;

namespace Ical.Net.CalendarComponents;

/// <summary>
/// An iCalendar component that recurs.
/// </summary>
/// <remarks>
/// This component automatically handles
/// RRULEs, RDATE, and EXDATEs, as well as the DTSTART
/// for the recurring item (all recurring items must have a DTSTART).
/// </remarks>
public abstract class RecurringComponent : UniqueComponent, IRecurringComponent
{
    public static IEnumerable<IRecurringComponent> SortByDate(IEnumerable<IRecurringComponent> list) => SortByDate<IRecurringComponent>(list);

    public static IEnumerable<TRecurringComponent> SortByDate<TRecurringComponent>(IEnumerable<TRecurringComponent> list) => list.OrderBy(d => d);

    public virtual IList<Attachment> Attachments
    {
        get => Properties.GetMany<Attachment>("ATTACH");
        set => Properties.Set("ATTACH", value);
    }

    public virtual IList<string> Categories
    {
        get => Properties.GetMany<string>("CATEGORIES");
        set => Properties.Set("CATEGORIES", value);
    }

    public virtual string? Class
    {
        get => Properties.Get<string>("CLASS");
        set => Properties.Set("CLASS", value);
    }

    public virtual IList<string> Contacts
    {
        get => Properties.GetMany<string>("CONTACT");
        set => Properties.Set("CONTACT", value);
    }

    public virtual CalDateTime? Created
    {
        get => Properties.Get<CalDateTime>("CREATED");
        set => Properties.Set("CREATED", value);
    }

    public virtual string? Description
    {
        get => Properties.Get<string>("DESCRIPTION");
        set => Properties.Set("DESCRIPTION", value);
    }

    /// <summary>
    /// The start date/time of the component.
    /// </summary>
    public virtual CalDateTime? DtStart
    {
        get => Properties.Get<CalDateTime>("DTSTART");
        set => Properties.Set("DTSTART", value);
    }

    internal IList<PeriodList> ExceptionDatesPeriodLists
    {
        get => Properties.GetMany<PeriodList>("EXDATE");
        set => Properties.Set("EXDATE", value);
    }

    public virtual ExceptionDates ExceptionDates { get; internal set; } = null!;

    public virtual CalDateTime? LastModified
    {
        get => Properties.Get<CalDateTime>("LAST-MODIFIED");
        set => Properties.Set("LAST-MODIFIED", value);
    }

    public virtual int Priority
    {
        get => Properties.Get<int>("PRIORITY");
        set => Properties.Set("PRIORITY", value);
    }

    internal virtual IList<PeriodList> RecurrenceDatesPeriodLists
    {
        get => Properties.GetMany<PeriodList>("RDATE");
        set => Properties.Set("RDATE", value);
    }

    public virtual RecurrenceDates RecurrenceDates { get; internal set; } = null!;

    public virtual RecurrenceRule? RecurrenceRule
    {
        get => Properties.Get<RecurrenceRule>("RRULE");
        set => Properties.Set("RRULE", value);
    }

    /// <summary>
    /// Gets or sets the recurrence identifier for a specific instance of a recurring event.
    /// <para/>
    /// The <see cref="RecurrenceIdentifier.Range"/> sets the scope of the recurrence instance:
    /// With <see cref="RecurrenceRange.ThisInstance"/>, the instance is limited to the specific
    /// occurrence identified by the <see cref="RecurrenceIdentifier.StartTime"/>.<br/>
    /// With <see cref="RecurrenceRange.ThisAndFuture"/>, the instance applies to the specified
    /// <see cref="RecurrenceIdentifier.StartTime"/> and all future occurrences.
    /// </summary>
    public virtual RecurrenceIdentifier? RecurrenceIdentifier
    {
        get
        {
            // Some clients write 0001-01-01 as a placeholder for "no recurrence id".
            var value = Properties.Get<RecurrenceIdentifier>("RECURRENCE-ID");
            return value?.StartTime is { Year: 1, Month: 1, Day: 1 } ? null : value;
        }
        set => Properties.Set("RECURRENCE-ID", value);
    }

    public virtual IList<string> RelatedComponents
    {
        get => Properties.GetMany<string>("RELATED-TO");
        set => Properties.Set("RELATED-TO", value);
    }

    public virtual int Sequence
    {
        get => Properties.Get<int>("SEQUENCE");
        set => Properties.Set("SEQUENCE", value);
    }

    /// <summary>
    /// An alias to the DTStart field (i.e. start date/time).
    /// </summary>
    public virtual CalDateTime? Start
    {
        get => DtStart;
        set => DtStart = value;
    }

    public virtual string? Summary
    {
        get => Properties.Get<string>("SUMMARY");
        set => Properties.Set("SUMMARY", value);
    }

    /// <summary>
    /// A list of <see cref="Alarm"/>s for this recurring component.
    /// </summary>
    public virtual ICalendarObjectList<Alarm> Alarms => new CalendarObjectListProxy<Alarm>(Children);

    public abstract IEvaluator? Evaluator { get; }

    protected RecurringComponent()
    {
        Initialize();
        EnsureProperties();
    }

    protected RecurringComponent(string name) : base(name)
    {
        Initialize();
        EnsureProperties();
    }

    private void Initialize()
    {
        ExceptionDates = new ExceptionDates(ExceptionDatesPeriodLists);
        RecurrenceDates = new RecurrenceDates(RecurrenceDatesPeriodLists);
    }

    private void EnsureProperties()
    {
        if (!Properties.ContainsKey("SEQUENCE"))
        {
            Sequence = 0;
        }
    }

    protected override void OnDeserializing(StreamingContext context)
    {
        base.OnDeserializing(context);

        Initialize();
    }

    public virtual IEnumerable<Occurrence> GetOccurrences(ZonedDateTime startTime, EvaluationOptions? options = null)
        => RecurrenceUtil.GetOccurrences(this, startTime.Zone, startTime.ToInstant(), options);

    public virtual IEnumerable<Occurrence> GetOccurrences(DateTimeZone timeZone, Instant? startTime = null, EvaluationOptions? options = null)
    {
        return RecurrenceUtil.GetOccurrences(this, timeZone, startTime, options);
    }

    /// <summary>
    /// Gets a streaming sequence of <see cref="AlarmOccurrence"/>s for all <see cref="Alarms"/>
    /// on this component, with fire times in the range [<paramref name="startTime"/>, <paramref name="endTime"/>).
    /// </summary>
    /// <param name="timeZone">The time zone used to evaluate component occurrences.</param>
    /// <param name="startTime">Lower bound (inclusive) on alarm fire times, or <c>null</c> for no lower bound.</param>
    /// <param name="endTime">Upper bound (exclusive) on alarm fire times, or <c>null</c> for no upper bound.</param>
    /// <remarks>
    /// Component occurrences are evaluated once and shared across all alarms.
    /// When <paramref name="endTime"/> is <c>null</c> and the component has an unbounded recurrence rule,
    /// evaluation will continue indefinitely; callers must apply their own termination condition.
    /// </remarks>
    public virtual IEnumerable<AlarmOccurrence> GetAlarmOccurrences(DateTimeZone timeZone, Instant? startTime = null, Instant? endTime = null, EvaluationOptions? options = null)
    {
        if (Alarms.Count == 0)
        {
            yield break;
        }

        // Handle absolute and relative alarms separately because
        // absolute alarms do not require event evaluation.
        var (absoluteAlarms, relativeAlarms) = GetAbsoluteAndRelativeAlarms();

        // If all alarms are invalid then quit
        if (absoluteAlarms.Count == 0 && relativeAlarms.Count == 0)
        {
            yield break;
        }

        // Generate all absolute alarm occurrences
        var absoluteOccurrences = GetAbsoluteAlarmOccurrences(absoluteAlarms, startTime, endTime);

        // If there are no relative alarms, yield all absolute alarms and quit
        if (relativeAlarms.Count == 0)
        {
            foreach (var alarm in absoluteOccurrences)
            {
                yield return alarm;
            }

            yield break;
        }

        // Queue absolute alarms so they can be merged with relative alarms
        var alarmQueue = new Queue<AlarmOccurrence>(absoluteOccurrences);

        foreach (var occurrence in GetOccurrences(timeZone, startTime, options))
        {
            var alarmStartLowerBound = GetRelativeAlarmStartLowerBound(relativeAlarms, occurrence);

            if (endTime != null && alarmStartLowerBound >= endTime)
            {
                break;
            }

            // Output alarm times until the next set of alarms starts overlapping
            while (alarmQueue.Count > 0 && alarmQueue.Peek().Start.ToInstant() <= alarmStartLowerBound)
            {
                yield return alarmQueue.Dequeue();
            }

            var alarms = GetRelativeAlarmOccurrences(relativeAlarms, occurrence, startTime, endTime);

            if (alarms.Count == 0)
            {
                continue;
            }

            // Queue the next set of alarms, merging with queue if needed
            if (alarmQueue.Count == 0)
            {
                foreach (var alarm in alarms)
                {
                    alarmQueue.Enqueue(alarm);
                }
            }
            else
            {
                alarmQueue = new(alarmQueue.OrderedMerge(alarms));
            }
        }

        // Output the remaining alarm occurrences
        while (alarmQueue.Count > 0)
        {
            yield return alarmQueue.Dequeue();
        }
    }

    private static IEnumerable<ZonedDateTime> GetRelativeAlarmStart(Alarm alarm, Occurrence occurrence)
    {
        var relatedTime = string.Equals(alarm.Trigger!.Related, TriggerRelation.End, TriggerRelation.Comparison)
            ? occurrence.End : occurrence.Start;

        return alarm.GetFireTimes(GetTriggerTime(alarm, relatedTime));
    }

    /// <summary>
    /// Gets a time no relative alarm of this or any later occurrence can fire before.
    /// Triggers related to the end are measured from the start, because a later
    /// occurrence (e.g. an RDATE period with its own duration) can end before
    /// this one, but never starts before it.
    /// </summary>
    private static Instant GetRelativeAlarmStartLowerBound(List<Alarm> relativeAlarms, Occurrence occurrence)
        => relativeAlarms.Min(alarm => GetTriggerTime(alarm, occurrence.Start).ToInstant());

    private static ZonedDateTime GetTriggerTime(Alarm alarm, ZonedDateTime relatedTime)
    {
        Debug.Assert(alarm.Trigger != null);
        Debug.Assert(alarm.Trigger.Duration != null);

        var duration = alarm.Trigger.Duration!.Value;

        return relatedTime.LocalDateTime
            .Plus(duration.GetNominalPart())
            .InZoneLeniently(relatedTime.Zone)
            .Plus(duration.GetTimePart());
    }

    private (List<Alarm> absolute, List<Alarm> relative) GetAbsoluteAndRelativeAlarms()
    {
        var absoluteAlarms = new List<Alarm>();
        var relativeAlarms = new List<Alarm>();

        foreach (var alarm in Alarms)
        {
            if (alarm.Trigger == null)
            {
                continue;
            }

            if (alarm.Trigger.DateTime != null)
            {
                absoluteAlarms.Add(alarm);
            }
            else if (alarm.Trigger.Duration != null)
            {
                relativeAlarms.Add(alarm);
            }
        }

        return (absoluteAlarms, relativeAlarms);
    }

    private List<AlarmOccurrence> GetAbsoluteAlarmOccurrences(
        List<Alarm> absoluteAlarms,
        Instant? startTime = null,
        Instant? endTime = null)
    {
        var absoluteOccurrences = new List<AlarmOccurrence>();
        foreach (var alarm in absoluteAlarms)
        {
            var baseFireTime = alarm.Trigger!.DateTime!.ToZonedDateTime(CalendarTimeZoneProvider);

            foreach (var start in alarm.GetFireTimes(baseFireTime))
            {
                var alarmStart = start.ToInstant();

                if ((startTime == null || startTime <= alarmStart)
                    && (endTime == null || endTime > alarmStart))
                {
                    absoluteOccurrences.Add(new AlarmOccurrence(alarm, start, this));
                }
            }
        }

        absoluteOccurrences.Sort();

        return absoluteOccurrences;
    }

    private List<AlarmOccurrence> GetRelativeAlarmOccurrences(
        List<Alarm> relativeAlarms,
        Occurrence occurrence,
        Instant? startTime = null,
        Instant? endTime = null)
    {
        return relativeAlarms
            .Select(alarm => GetRelativeAlarmStart(alarm, occurrence)
                .Where(start =>
                {
                    var alarmStart = start.ToInstant();

                    return (startTime == null || startTime <= alarmStart)
                        && (endTime == null || endTime > alarmStart);
                })
                .Select(start => new AlarmOccurrence(alarm, start, this)))
            .OrderedMergeMany()
            .ToList();
    }
}
