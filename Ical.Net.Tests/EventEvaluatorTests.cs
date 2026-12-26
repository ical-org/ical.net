//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class EventEvaluatorTests
{
    private static Occurrence[] Occurrences(CalendarEvent evt)
        => evt.GetOccurrences(NodaTime.DateTimeZone.Utc).Take(5).ToArray();

    [Test]
    public void DateOnlyStartWithTimedEndUsesExactDuration()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 1),
            End = new CalDateTime(2025, 1, 1, 12, 0, 0),
            RecurrenceRule = new("FREQ=DAILY;COUNT=2")
        };

        var hours = Occurrences(evt).Select(o => (o.End.ToInstant() - o.Start.ToInstant()).TotalHours);

        Assert.That(hours, Is.EqualTo(new[] { 12, 12 }));
    }

    [Test]
    public void EndBeforeStartThrows()
    {
        var timed = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 2, 9, 0, 0, CalDateTime.UtcTzId),
            End = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId)
        };
        var dateOnly = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 2),
            End = new CalDateTime(2025, 1, 1)
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => Occurrences(timed), Throws.InvalidOperationException.With.Message.EqualTo("DtEnd is before DtStart"));
            Assert.That(() => Occurrences(dateOnly), Throws.InvalidOperationException.With.Message.EqualTo("DtEnd is before DtStart"));
        }
    }

    [Test]
    public void EventWithoutStartHasNoOccurrences()
        => Assert.That(Occurrences(new CalendarEvent { Duration = Duration.FromHours(1) }), Is.Empty);
}
