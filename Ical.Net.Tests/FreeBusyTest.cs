//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NodaTime;
using NUnit.Framework;
using Duration = Ical.Net.DataTypes.Duration;
using Period = Ical.Net.DataTypes.Period;

namespace Ical.Net.Tests;

[TestFixture]
public class FreeBusyTest
{
    /// <summary>
    /// Ensures that GetFreeBusyStatus() return the correct status for date/time arguments.
    /// </summary>
    [Test, Category("FreeBusy")]
    public void GetFreeBusyStatusByDateTime()
    {
        var cal = new Calendar();

        var evt = cal.Create<CalendarEvent>();
        evt.Summary = "Test event";
        evt.Start = new CalDateTime(2025, 10, 1, 8, 0, 0);
        evt.End = new CalDateTime(2025, 10, 1, 9, 0, 0);

        var tz = cal.TimeZoneProvider["America/New_York"];

        var freeBusy = cal.GetFreeBusy(
            tz,
            new CalDateTime(2025, 10, 1, 0, 0, 0),
            new CalDateTime(2025, 10, 7, 11, 59, 59))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(freeBusy.GetFreeBusyStatus(new CalDateTime(2025, 10, 1, 7, 59, 59, "America/New_York")),
                Is.EqualTo(FreeBusyStatus.Free));
            Assert.That(freeBusy.GetFreeBusyStatus(new CalDateTime(2025, 10, 1, 8, 0, 0, "America/New_York")),
                Is.EqualTo(FreeBusyStatus.Busy));
            Assert.That(freeBusy.GetFreeBusyStatus(new CalDateTime(2025, 10, 1, 8, 59, 59, "America/New_York")),
                Is.EqualTo(FreeBusyStatus.Busy));
            Assert.That(freeBusy.GetFreeBusyStatus(new CalDateTime(2025, 10, 1, 9, 0, 0, "America/New_York")),
                Is.EqualTo(FreeBusyStatus.Free));
        }
    }

    [Test, Category("FreeBusy")]
    public void GetFreeBusyStatusByPeriod()
    {
        var cal = new Calendar();

        var evt = cal.Create<CalendarEvent>();
        evt.Summary = "Test event";
        evt.Start = new CalDateTime(2025, 6, 1, 8, 0, 0);
        evt.End = new CalDateTime(2025, 6, 1, 10, 0, 0);

        var freeBusy = cal.GetFreeBusy(
            cal.TimeZoneProvider["UTC"],
            new CalDateTime(2025, 6, 1, 0, 0, 0, "UTC"),
            new CalDateTime(2025, 6, 7, 0, 0, 0, "UTC"))!;

        using (Assert.EnterMultipleScope())
        {
            // Period completely before the event (ends when event starts)
            var periodBefore = new Period(new CalDateTime(2025, 6, 1, 7, 0, 0, "UTC"),
                                          new CalDateTime(2025, 6, 1, 8, 0, 0, "UTC"));
            Assert.That(freeBusy.GetFreeBusyStatus(periodBefore),
                Is.EqualTo(FreeBusyStatus.Free));

            // Period entirely within the event (should be busy)
            var periodDuring = new Period(new CalDateTime(2025, 6, 1, 8, 0, 0, "UTC"),
                                          new CalDateTime(2025, 6, 1, 8, 59, 59, "UTC"));
            Assert.That(freeBusy.GetFreeBusyStatus(periodDuring),
                Is.EqualTo(FreeBusyStatus.Busy));

            // Period spanning before and into the event (should be busy)
            var periodSpanningStart = new Period(new CalDateTime(2025, 6, 1, 7, 59, 59, "UTC"),
                                                 new CalDateTime(2025, 6, 1, 8, 30, 0, "UTC"));
            Assert.That(freeBusy.GetFreeBusyStatus(periodSpanningStart),
                Is.EqualTo(FreeBusyStatus.Busy));

            // Period starting at the event's end (should be free)
            var periodAfter = new Period(new CalDateTime(2025, 6, 1, 10, 0, 0, "UTC"),
                                         new CalDateTime(2025, 6, 1, 12, 0, 0, "UTC"));
            Assert.That(freeBusy.GetFreeBusyStatus(periodAfter),
                Is.EqualTo(FreeBusyStatus.Free));
        }
    }

    [Test]
    public void Contains_Tests()
    {
        var start = NodaTime.Instant.FromUtc(2025, 1, 1, 0, 0);
        var dtBefore = start.InUtc().PlusSeconds(-1).ToInstant();
        var dtAtStart = start;
        var dtMid = start.InUtc().PlusMinutes(30).ToInstant();
        var dtAtEnd = start.InUtc().PlusHours(1).ToInstant();
        var dtAfter = start.InUtc().PlusHours(1).PlusSeconds(1).ToInstant();

        // Period with duration: effective end time = start + 1 hour (exclusive)
        var periodWithDuration = new FreeBusyEntry(new(start.InUtc().ToCalDateTime(), Duration.FromHours(1)), FreeBusyStatus.Free);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(periodWithDuration.Contains(dtBefore), Is.False, "Contains should return false if dt is before start.");
            Assert.That(periodWithDuration.Contains(dtAtStart), Is.True, "Contains should return true for dt equal to start.");
            Assert.That(periodWithDuration.Contains(dtMid), Is.True, "Contains should return true for dt in the middle.");
            Assert.That(periodWithDuration.Contains(dtAtEnd), Is.False, "Contains should return false for dt equal to effective end (exclusive).");
            Assert.That(periodWithDuration.Contains(dtAfter), Is.False, "Contains should return false for dt after effective end.");
        }
    }


    [Test, TestCaseSource(nameof(CollidesWithPeriodTestCases))]
    public void CollidesWithPeriod(Period period1, Period? period2, bool expected)
    {
        var f1 = new FreeBusyEntry(period1, FreeBusyStatus.Free);
        var f2 = period2 is null ? null : new FreeBusyEntry(period2, FreeBusyStatus.Free);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(f1.CollidesWith(f2), Is.EqualTo(expected));

            Assert.That(f2?.CollidesWith(f1) == true, Is.EqualTo(expected));
        }
    }

    private static IEnumerable<TestCaseData> CollidesWithPeriodTestCases
    {
        get
        {
            // Overlapping periods
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(2)),
                new Period(new CalDateTime(2025, 1, 1, 1, 0, 0, "UTC"), Duration.FromHours(2)),
                true
            ).SetName("Overlap: period1 and period2 overlap by 1 hour");

            // Contiguous periods (end of one is start of another, exclusive end)
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(1)),
                new Period(new CalDateTime(2025, 1, 1, 1, 0, 0, "UTC"), Duration.FromHours(1)),
                false
            ).SetName("Contiguous: period1 ends when period2 starts (no overlap)");

            // One inside another
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(4)),
                new Period(new CalDateTime(2025, 1, 1, 1, 0, 0, "UTC"), Duration.FromHours(1)),
                true
            ).SetName("Contained: period2 is inside period1");

            // Identical periods
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(2)),
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(2)),
                true
            ).SetName("Identical: periods are exactly the same");

            // Non-overlapping periods
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(1)),
                new Period(new CalDateTime(2025, 1, 1, 2, 0, 0, "UTC"), Duration.FromHours(1)),
                false
            ).SetName("NoOverlap: periods are completely separate");

            // This Duration is zero (point in time)
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.Zero),
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(1)),
                false
            ).SetName("NoOverlap: this duration is zero");

            // Other Duration is zero (point in time)
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(1)),
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.Zero),
                false
            ).SetName("NoOverlap: other duration is zero");

            // other period is null
            yield return new TestCaseData(
                new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC"), Duration.FromHours(1)),
                null,
                false
            ).SetName("NoOverlap: other period is null");

        }
    }

    [Test]
    public void PeriodCollidesWith_WhenNoDurationShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            _ = new FreeBusyEntry(new(new CalDateTime(2025, 1, 1, 0, 0, 0, "UTC")), FreeBusyStatus.Free));
    }

    [Test, Category("FreeBusy")]
    public void CreateReturnsBusyWhenAcceptedParticipantIsRequested()
    {
        var contacts = new[] { new Attendee("MAILTO:BUSY@EXAMPLE.COM") };
        var freeBusy = BuildFreeBusyWithContacts("mailto:busy@example.com", EventParticipationStatus.Accepted, contacts);

        Assert.That(freeBusy.Entries, Has.Count.EqualTo(1));
        Assert.That(freeBusy.Entries[0].Status, Is.EqualTo(FreeBusyStatus.Busy));
    }

    [Test, Category("FreeBusy")]
    public void CreateReturnsBusyTentativeWhenTentativeParticipantIsRequested()
    {
        var contacts = new[] { new Attendee("mailto:busy@example.com") };
        var freeBusy = BuildFreeBusyWithContacts("MAILTO:busy@example.com", EventParticipationStatus.Tentative, contacts);

        Assert.That(freeBusy.Entries, Has.Count.EqualTo(1));
        Assert.That(freeBusy.Entries[0].Status, Is.EqualTo(FreeBusyStatus.BusyTentative));
    }

    [Test, Category("FreeBusy")]
    public void CreateIgnoresParticipantsWithDeclinedStatus()
    {
        var contacts = new[] { new Attendee("MAILTO:BUSY@EXAMPLE.COM") };
        var freeBusy = BuildFreeBusyWithContacts("mailto:busy@example.com", EventParticipationStatus.Declined, contacts);

        Assert.That(freeBusy.Entries, Is.Empty);
    }

    [Test, Category("FreeBusy")]
    public void CreateFiltersOccurrencesByRequestAttendees()
    {
        var cal = new Calendar();

        var busyEvent = cal.Create<CalendarEvent>();
        busyEvent.Start = new CalDateTime(2025, 9, 1, 9, 0, 0);
        busyEvent.End = new CalDateTime(2025, 9, 1, 10, 0, 0);
        busyEvent.Attendees.Add(new Attendee("MAILTO:busy@example.com")
        {
            ParticipationStatus = EventParticipationStatus.Accepted
        });

        var otherEvent = cal.Create<CalendarEvent>();
        otherEvent.Start = new CalDateTime(2025, 9, 1, 11, 0, 0);
        otherEvent.End = new CalDateTime(2025, 9, 1, 12, 0, 0);
        otherEvent.Attendees.Add(new Attendee("MAILTO:friend@example.com")
        {
            ParticipationStatus = EventParticipationStatus.Accepted
        });

        var organizer = new Organizer("mailto:organizer@example.com");
        var contacts = new[] { new Attendee("mailto:busy@example.com ") };
        var freeBusy = cal.GetFreeBusy(
            DateTimeZone.Utc,
            organizer,
            contacts,
            new CalDateTime(2025, 9, 1, 0, 0, 0),
            new CalDateTime(2025, 9, 2, 0, 0, 0))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(freeBusy.Entries, Has.Count.EqualTo(1));
            Assert.That(freeBusy.Entries[0].Status, Is.EqualTo(FreeBusyStatus.Busy));
            Assert.That(freeBusy.Entries[0].StartTime, Is.EqualTo(new CalDateTime(2025, 9, 1, 9, 0, 0, "UTC")));
        }
    }

    // Helper method to build FreeBusy with specified attendee and contacts.
    private static FreeBusy BuildFreeBusyWithContacts(string eventAttendeeUri, string? participantStatus, IEnumerable<Attendee> contacts)
    {
        var calendar = new Calendar();
        var evt = calendar.Create<CalendarEvent>();
        evt.Start = new CalDateTime(2025, 9, 1, 9, 0, 0);
        evt.End = new CalDateTime(2025, 9, 1, 10, 0, 0);

        var attendee = new Attendee(eventAttendeeUri);
        if (participantStatus != null)
        {
            attendee.ParticipationStatus = participantStatus;
        }
        evt.Attendees.Add(attendee);

        var organizer = new Organizer("mailto:organizer@example.com");
        var freeBusy = calendar.GetFreeBusy(DateTimeZone.Utc, organizer, contacts, new(2025, 9, 1, 0, 0, 0), new(2025, 9, 2, 0, 0, 0));
        return freeBusy ?? throw new InvalidOperationException("GetFreeBusy returned null.");
    }

    [Test, Category("FreeBusy")]
    public void FreeBusyEntriesRoundTrip()
    {
        var start = new CalDateTime(2025, 6, 1, 8, 0, 0, "UTC");
        var freeBusy = new FreeBusy();
        freeBusy.Entries.Add(new FreeBusyEntry(new Period(start, Duration.FromHours(1)), FreeBusyStatus.Busy));
        freeBusy.Entries.Add(new FreeBusyEntry(new Period(start, Duration.FromHours(2)), FreeBusyStatus.BusyTentative));
        freeBusy.Entries.Add(new FreeBusyEntry(new Period(start, Duration.FromHours(3)), FreeBusyStatus.BusyUnavailable));
        freeBusy.Entries.Add(new FreeBusyEntry(new Period(start, Duration.FromHours(4)), FreeBusyStatus.Free));
        var cal = new Calendar();
        cal.Children.Add(freeBusy);

        var ics = CalendarSerializer.Serialize(cal)!;
        var deserialized = CalendarSerializer.Deserialize<Calendar>(ics)!.FreeBusy.Single();

        var merged = new FreeBusy();
        merged.MergeWith(deserialized);
        merged.MergeWith(deserialized);
        merged.MergeWith(new Calendar());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ics, Does.Contain("FREEBUSY;FBTYPE=BUSY-TENTATIVE:"));
            Assert.That(deserialized.Entries.Select(e => e.Status), Is.EqualTo(new[]
            {
                FreeBusyStatus.Busy, FreeBusyStatus.BusyTentative, FreeBusyStatus.BusyUnavailable, FreeBusyStatus.Free
            }));
            Assert.That(merged.Entries, Has.Count.EqualTo(4));
            Assert.That(freeBusy.GetFreeBusyStatus((Period?) null), Is.EqualTo(FreeBusyStatus.Free));
            Assert.That(freeBusy.GetFreeBusyStatus((CalDateTime?) null), Is.EqualTo(FreeBusyStatus.Free));
            Assert.That(() => freeBusy.GetFreeBusyStatus(new Period(new CalDateTime(2025, 6, 1, 8, 0, 0), Duration.FromHours(1))), Throws.ArgumentException);
            Assert.That(() => freeBusy.GetFreeBusyStatus(new Period(start, new CalDateTime(2025, 6, 1, 9, 0, 0))), Throws.ArgumentException);
            Assert.That(FreeBusy.Create(new CalendarProperty("X-A", "x"), DateTimeZone.Utc, FreeBusy.CreateRequest(start, start, null, null)), Is.Null);
        }
    }

    [Test, Category("FreeBusy")]
    public void InvalidFreeBusyValueThrows()
    {
        const string ics = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY:invalid
            END:VFREEBUSY
            END:VCALENDAR
            """;

        Assert.That(() => CalendarSerializer.Deserialize<Calendar>(ics), Throws.Exception);
    }

    [Test, Category("FreeBusy")]
    public void FreeBusyWithMultiplePeriodsParsesAllEntries()
    {
        const string ics = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY:19970308T160000Z/PT3H,19970308T200000Z/PT1H
            END:VFREEBUSY
            END:VCALENDAR
            """;

        var freeBusy = CalendarSerializer.Deserialize<Calendar>(ics)!.FreeBusy.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(freeBusy.Entries, Has.Count.EqualTo(2));
            Assert.That(
                freeBusy.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 17, 0, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.Busy));
            Assert.That(
                freeBusy.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 20, 30, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.Busy));
        }
    }

    [Test, Category("FreeBusy")]
    public void FreeBusyWithMultiplePeriodsAppliesFbTypeToAllEntries()
    {
        const string singleLineIcs = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY;FBTYPE=BUSY-TENTATIVE:19970308T160000Z/PT3H,
             19970308T200000Z/PT1H
            END:VFREEBUSY
            END:VCALENDAR
            """;
        const string separateLinesIcs = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY;FBTYPE=BUSY-TENTATIVE:19970308T160000Z/PT3H
            FREEBUSY;FBTYPE=BUSY-TENTATIVE:19970308T200000Z/PT1H
            END:VFREEBUSY
            END:VCALENDAR
            """;
        const string explicitEndTimesIcs = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY;FBTYPE=BUSY-UNAVAILABLE:19970308T160000Z/19970308T190000Z,19970308T200000Z/19970308T210000Z
            END:VFREEBUSY
            END:VCALENDAR
            """;

        var singleLine = CalendarSerializer.Deserialize<Calendar>(singleLineIcs)!.FreeBusy.Single();
        var separateLines = CalendarSerializer.Deserialize<Calendar>(separateLinesIcs)!.FreeBusy.Single();
        var explicitEnd = CalendarSerializer.Deserialize<Calendar>(explicitEndTimesIcs)!.FreeBusy.Single();
        var roundTripped = CalendarSerializer.Deserialize<Calendar>(
            CalendarSerializer.Serialize(new Calendar { Children = { singleLine } })!)!.FreeBusy.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(singleLine.Entries, Has.Count.EqualTo(2));
            Assert.That(singleLine.Entries.Select(e => e.Status), Is.EqualTo(new[]
            {
                FreeBusyStatus.BusyTentative, FreeBusyStatus.BusyTentative
            }));
            Assert.That(
                singleLine.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 20, 30, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.BusyTentative));
            Assert.That(separateLines.Entries, Has.Count.EqualTo(2));
            Assert.That(
                separateLines.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 20, 30, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.BusyTentative));
            Assert.That(explicitEnd.Entries, Has.Count.EqualTo(2));
            Assert.That(
                explicitEnd.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 20, 30, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.BusyUnavailable));
            Assert.That(roundTripped.Entries, Has.Count.EqualTo(2));
            Assert.That(
                roundTripped.GetFreeBusyStatus(new CalDateTime(1997, 3, 8, 20, 30, 0, "UTC")),
                Is.EqualTo(FreeBusyStatus.BusyTentative));
        }
    }

    [Test, Category("FreeBusy")]
    public void InvalidSecondFreeBusyPeriodThrows()
    {
        const string ics = """
            BEGIN:VCALENDAR
            BEGIN:VFREEBUSY
            FREEBUSY:19970308T160000Z/PT3H,invalid
            END:VFREEBUSY
            END:VCALENDAR
            """;

        Assert.That(() => CalendarSerializer.Deserialize<Calendar>(ics), Throws.TypeOf<System.Runtime.Serialization.SerializationException>());
    }
}
