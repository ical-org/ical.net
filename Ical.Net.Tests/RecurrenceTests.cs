//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using Ical.Net.Serialization;
using Ical.Net.Tests.TestHelpers;
using NodaTime;
using NodaTime.Extensions;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using Duration = Ical.Net.DataTypes.Duration;
using Period = Ical.Net.DataTypes.Period;

namespace Ical.Net.Tests;

[TestFixture(SerializerVersion.Current)]
[TestFixture(SerializerVersion.Obsolete)]
public class RecurrenceTests(SerializerVersion serializerVersion)
{
    private const string _tzid = "US-Eastern";

    private readonly SerializerSwitch _serializerSwitch = new(serializerVersion);

    private void EventOccurrenceTest(
        Calendar cal,
        CalDateTime? fromDate,
        CalDateTime? toDate,
        Period[] expectedPeriods,
        int eventIndex,
        string? timeZone = null
    ) => OccurrenceTester.AssertOccurrences(cal, fromDate, toDate, expectedPeriods, eventIndex, timeZone);

    private void EventOccurrenceTest(
        Calendar cal,
        CalDateTime? fromDate,
        CalDateTime? toDate,
        Period[] expectedPeriods,
        string? timeZone = null
    ) => OccurrenceTester.AssertOccurrences(cal, fromDate, toDate, expectedPeriods, 0, timeZone);

    private static readonly TestCaseData[] EventOccurrenceTestCases =
    [
        new("""
            DTSTART;TZID=Europe/Amsterdam:20201024T023000
            DURATION:PT5M
            RRULE:FREQ=DAILY;UNTIL=20201025T010000Z
            """,
            (string[])
            [
                "20201024T023000/PT5M",
                "20201025T023000/PT5M"
            ]
        )
    ];

    [Test, Category("Recurrence")]
    [TestCaseSource(nameof(EventOccurrenceTestCases))]
    public void EventOccurrenceTest(
        string eventIcal,
        string[] expectedPeriods)
    {
        var calendarIcalStr = $"""
                               BEGIN:VCALENDAR
                               VERSION:2.0
                               BEGIN:VEVENT
                               {eventIcal}
                               END:VEVENT
                               END:VCALENDAR
                               """;

        var cal = _serializerSwitch.Deserialize<Calendar>(calendarIcalStr)!;
        var tzid = cal.Events.Single().Start!.TzId;

        var periods = expectedPeriods
            .Select(p => Period.TryParse(p, null, out var period) ? period! : null!)
            .Select(p =>
                p.Duration is null
                    ? new Period(p.StartTime.ToLocalDateTime().ToCalDateTime(tzid), p.EndTime)
                    : new Period(p.StartTime.ToLocalDateTime().ToCalDateTime(tzid), p.Duration.Value))
            .ToArray();

        EventOccurrenceTest(cal, null, null, periods, 0);
    }

    /// <summary>
    /// See Page 45 of RFC 2445 - RRULE:FREQ=YEARLY;INTERVAL=2;BYMONTH=1;BYDAY=SU;BYHOUR=8,9;BYMINUTE=30
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyComplex1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyComplex1)!;
        ProgramTest.TestCal(iCal);
        var evt = iCal.Events.First();

        var start = new CalDateTime(2006, 1, 1).ToZonedDateTime(_tzid);
        var occurrences = evt.GetOccurrences(start)
            .TakeWhileBefore(new CalDateTime(2011, 1, 1).ToZonedDateTime(_tzid).ToInstant())
            .ToList();

        var dt = new CalDateTime(2007, 1, 1, 8, 30, 0).ToLocalDateTime();
        var i = 0;

        while (dt.Year < 2011)
        {
            if (dt > evt.Start!.ToLocalDateTime() &&
                (dt.Year % 2 == 1) && // Every-other year from 2005
                (dt.Month == 1) &&
                (dt.DayOfWeek.ToDayOfWeek() == DayOfWeek.Sunday))
            {
                var expectedStart = dt.InZoneLeniently(start.Zone);
                var dt1 = dt.PlusHours(1).InZoneLeniently(start.Zone);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(occurrences[i].Start, Is.EqualTo(expectedStart), "Event should occur at " + expectedStart);
                    Assert.That(occurrences[i + 1].Start, Is.EqualTo(dt1), "Event should occur at " + dt1);
                }
                i += 2;
            }

            dt = dt.PlusDays(1);
        }
    }

    /// <summary>
    /// See Page 118 of RFC 2445 - RRULE:FREQ=DAILY;COUNT=10;INTERVAL=2
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyCount1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyCount1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2006, 7, 1),
            new CalDateTime(2006, 9, 1),
            [
                new(new CalDateTime(2006, 07, 18, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 20, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 22, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 24, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 26, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 28, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 07, 30, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 08, 01, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 08, 03, 10, 00, 00, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(2006, 08, 05, 10, 00, 00, _tzid), Duration.FromHours(1))
            ]
        );
    }

    /// <summary>
    /// See Page 118 of RFC 2445 - RRULE:FREQ=DAILY;UNTIL=19971224T000000Z
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyUntil1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyUntil1)!;
        ProgramTest.TestCal(iCal);
        var evt = iCal.Events.First();

        var tz = iCal.TimeZoneProvider[_tzid];

        var occurrences = evt.GetOccurrences(
            new LocalDate(1997, 9, 1).AtStartOfDayInZone(tz))
            .TakeWhileBefore(new LocalDate(1998, 1, 1).AtStartOfDayInZone(tz).ToInstant())
            .ToList();

        var dt = new LocalDateTime(1997, 9, 2, 9, 0, 0).InZoneStrictly(tz);
        var i = 0;
        while (dt.Year < 1998)
        {
            if (dt.ToInstant() >= evt.Start!.ToZonedDateTime(iCal.TimeZoneProvider).ToInstant() &&
                dt.ToInstant() < new LocalDate(1997, 12, 24).AtStartOfDayInZone(tz).ToInstant())
            {
                Assert.That(occurrences[i].Start, Is.EqualTo(dt), "Event should occur at " + dt);

                i++;
            }

            dt = dt.LocalDateTime
                .PlusDays(1)
                .InZoneLeniently(tz);
        }
    }

    /// <summary>
    /// See Page 118 of RFC 2445 - RRULE:FREQ=DAILY;INTERVAL=2
    /// </summary>
    [Test, Category("Recurrence")]
    public void Daily1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Daily1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1997, 12, 4),
            [
                new(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 21, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 3, 9, 0, 0, _tzid), Duration.FromHours(1))
            ]
        );
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=DAILY;INTERVAL=10;COUNT=5
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyCount2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyCount2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1998, 1, 1),
            [
                new(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 12, 9, 0, 0, _tzid), Duration.FromHours(1))
            ]
        );
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=DAILY;UNTIL=20000131T090000Z;BYMONTH=1
    /// </summary>
    [Test, Category("Recurrence")]
    public void ByMonth1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.ByMonth1)!;
        ProgramTest.TestCal(iCal);
        var evt = iCal.Events.First();

        var tz = iCal.TimeZoneProvider[_tzid];

        var occurrences = evt.GetOccurrences(
            new LocalDate(1998, 1, 1).AtStartOfDayInZone(tz))
            .TakeWhileBefore(new LocalDate(2000, 12, 31).AtStartOfDayInZone(tz).ToInstant())
            .ToList();

        var dt = new LocalDateTime(1998, 1, 1, 9, 0).InZoneStrictly(tz);
        var i = 0;
        while (dt.Year < 2001)
        {
            if (dt.ToInstant() >= evt.Start!.ToZonedOrDefault(tz, iCal.TimeZoneProvider).ToInstant() &&
                dt.Month == 1 &&
                dt.ToInstant() <= new LocalDateTime(2000, 1, 31, 9, 0).InZoneStrictly(tz).ToInstant())
            {
                Assert.That(occurrences[i].Start, Is.EqualTo(dt), "Event should occur at " + dt);
                i++;
            }

            dt = dt.LocalDateTime
                .PlusDays(1)
                .InZoneLeniently(tz);
        }
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=YEARLY;UNTIL=20000131T150000Z;BYMONTH=1;BYDAY=SU,MO,TU,WE,TH,FR,SA
    /// <note>
    ///     The example was slightly modified to fix a suspected flaw in the design of
    ///     the example RRULEs.  UNTIL is always UTC time, but it expected the actual
    ///     time to correspond to other time zones.  Odd.
    /// </note>        
    /// </summary>
    [Test, Category("Recurrence")]
    public void ByMonth2()
    {
        var iCal1 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.ByMonth1)!;
        var iCal2 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.ByMonth2)!;
        ProgramTest.TestCal(iCal1);
        ProgramTest.TestCal(iCal2);
        var evt1 = iCal1.Events.First();
        var evt2 = iCal2.Events.First();

        var evt1Occurrences = evt1.GetOccurrences(new CalDateTime(1997, 9, 1))
            .TakeWhileBefore(new CalDateTime(2000, 12, 31)).ToList();
        var evt2Occurrences = evt2.GetOccurrences(new CalDateTime(1997, 9, 1))
            .TakeWhileBefore(new CalDateTime(2000, 12, 31)).ToList();
        Assert.That(evt1Occurrences.Count, Is.EqualTo(evt2Occurrences.Count),
            "ByMonth1 does not match ByMonth2 as it should");
        for (var i = 0; i < evt1Occurrences.Count; i++)
            Assert.That(evt2Occurrences[i].Period, Is.EqualTo(evt1Occurrences[i].Period),
                "PERIOD " + i + " from ByMonth1 (" + evt1Occurrences[i] + ") does not match PERIOD " + i +
                " from ByMonth2 (" + evt2Occurrences[i] + ")");
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=WEEKLY;COUNT=10
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyCount1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyCount1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1998, 1, 1),
            [
                new(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 21, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 4, 9, 0, 0, _tzid), Duration.FromHours(1))
            ]
        );
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=WEEKLY;UNTIL=19971224T000000Z
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyUntil1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyUntil1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1999, 1, 1),
            [
                new(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 21, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 10, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 11, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new(new CalDateTime(1997, 12, 23, 9, 0, 0, _tzid), Duration.FromHours(1))
            ]
        );
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=WEEKLY;INTERVAL=2;WKST=SU
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyWkst1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyWkst1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1998, 1, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 20, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 119 of RFC 2445 - RRULE:FREQ=WEEKLY;UNTIL=19971007T000000Z;WKST=SU;BYDAY=TU,TH
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyUntilWkst1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyUntilWkst1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 2, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=WEEKLY;COUNT=10;WKST=SU;BYDAY=TU,TH
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyCountWkst1()
    {
        var iCal1 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyUntilWkst1)!;
        var iCal2 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyCountWkst1)!;
        ProgramTest.TestCal(iCal1);
        ProgramTest.TestCal(iCal2);
        var evt1 = iCal1.Events.First();
        var evt2 = iCal2.Events.First();

        var evt1Occ = evt1.GetOccurrences(new CalDateTime(1997, 9, 1)).TakeWhileBefore(new CalDateTime(1999, 1, 1))
            .ToList();
        var evt2Occ = evt2.GetOccurrences(new CalDateTime(1997, 9, 1)).TakeWhileBefore(new CalDateTime(1999, 1, 1))
            .ToList();
        Assert.That(evt2Occ, Has.Count.EqualTo(evt1Occ.Count),
            "WeeklyCountWkst1() does not match WeeklyUntilWkst1() as it should");
        for (var i = 0; i < evt1Occ.Count; i++)
        {
            Assert.That(evt2Occ[i].Period, Is.EqualTo(evt1Occ[i].Period),
                "PERIOD " + i + " from WeeklyUntilWkst1 (" + evt1Occ[i].Period + ") does not match PERIOD " + i +
                " from WeeklyCountWkst1 (" + evt2Occ[i].Period + ")");
        }
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=WEEKLY;INTERVAL=2;UNTIL=19971224T000000Z;WKST=SU;BYDAY=MO,WE,FR
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyUntilWkst2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyUntilWkst2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 22, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Tests to ensure FREQUENCY=WEEKLY with INTERVAL=2 works when starting evaluation from an "off" week
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyUntilWkst2_1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyUntilWkst2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 9),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 22, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=WEEKLY;INTERVAL=2;COUNT=8;WKST=SU;BYDAY=TU,TH
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyCountWkst2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyCountWkst2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 16, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=MONTHLY;COUNT=10;BYDAY=1FR
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 4, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 5, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=MONTHLY;UNTIL=19971224T000000Z;BYDAY=1FR
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyUntilByDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyUntilByDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 5, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 120 of RFC 2445 - RRULE:FREQ=MONTHLY;INTERVAL=2;COUNT=10;BYDAY=1SU,-1SU
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByDay2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByDay2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 31, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 121 of RFC 2445 - RRULE:FREQ=MONTHLY;COUNT=6;BYDAY=-2MO
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByDay3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByDay3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 16, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 121 of RFC 2445 - RRULE:FREQ=MONTHLY;BYMONTHDAY=-3
    /// </summary>
    [Test, Category("Recurrence")]
    public void ByMonthDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.ByMonthDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1, 0, 0, 0, _tzid),
            new CalDateTime(1998, 3, 1, 0, 0, 0, _tzid),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 26, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 121 of RFC 2445 - RRULE:FREQ=MONTHLY;COUNT=10;BYMONTHDAY=2,15
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByMonthDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByMonthDay1)!;

        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 3, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 15, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 121 of RFC 2445 - RRULE:FREQ=MONTHLY;COUNT=10;BYMONTHDAY=1,-1
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByMonthDay2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByMonthDay2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 3, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 1, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 121 of RFC 2445 - RRULE:FREQ=MONTHLY;INTERVAL=18;COUNT=10;BYMONTHDAY=10,11,12,13,14,15
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyCountByMonthDay3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyCountByMonthDay3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2000, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 13, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 122 of RFC 2445 - RRULE:FREQ=MONTHLY;INTERVAL=2;BYDAY=TU
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyByDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyByDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 4, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 31, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 122 of RFC 2445 - RRULE:FREQ=YEARLY;COUNT=10;BYMONTH=6,7
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByMonth1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByMonth1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2002, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2001, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2001, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 122 of RFC 2445 - RRULE:FREQ=YEARLY;INTERVAL=2;COUNT=10;BYMONTH=1,2,3
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyCountByMonth1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyCountByMonth1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2003, 4, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 1, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 2, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2001, 1, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2001, 2, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2001, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 1, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 2, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 3, 10, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 122 of RFC 2445 - RRULE:FREQ=YEARLY;INTERVAL=3;COUNT=10;BYYEARDAY=1,100,200
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyCountByYearDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyCountByYearDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2007, 1, 1),
            new[]
            {
                new Period(new CalDateTime(1997, 1, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 4, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 1, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 4, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 7, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 1, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 4, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2003, 7, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2006, 1, 1, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 123 of RFC 2445 - RRULE:FREQ=YEARLY;BYDAY=20MO
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 5, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Ordering of byweekno should not matter
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeekNoOrderingShouldNotMatter()
    {
        var start = new CalDateTime(2019, 1, 1);
        var end = new CalDateTime(2019, 12, 31);

        var recurringPeriods1 = new RecurrenceRule(
            "FREQ=YEARLY;WKST=MO;BYDAY=MO;BYWEEKNO=1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47,49,51,53")
            .Evaluate(start, start)
            .TakeWhileBefore(end)
            .ToList();

        var recurringPeriods2 = new RecurrenceRule(
            "FREQ=YEARLY;WKST=MO;BYDAY=MO;BYWEEKNO=53,51,49,47,45,43,41,39,37,35,33,31,29,27,25,23,21,19,17,15,13,11,9,7,5,3,1")
            .Evaluate(start, start)
            .TakeWhileBefore(end)
            .ToList();

        Assert.That(recurringPeriods2, Has.Count.EqualTo(recurringPeriods1.Count));
    }

    /// <summary>
    /// See Page 123 of RFC 2445 - RRULE:FREQ=YEARLY;BYWEEKNO=20;BYDAY=MO
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByWeekNo1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByWeekNo1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 5, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// DTSTART;TZID=US-Eastern:19970512T090000
    /// RRULE:FREQ=YEARLY;BYWEEKNO=20
    /// Includes Monday in week 20 (since 19970512 is a Monday)
    /// of each year.
    /// See http://lists.calconnect.org/pipermail/caldeveloper-l/2010-April/000042.html
    /// and related threads for a fairly in-depth discussion about this topic.
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByWeekNo2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByWeekNo2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 5, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// DTSTART;TZID=US-Eastern:20020101T100000
    /// RRULE:FREQ=YEARLY;BYWEEKNO=1
    /// Ensures that 20021230 part of week 1 in 2002.
    /// See http://lists.calconnect.org/pipermail/caldeveloper-l/2010-April/000042.html
    /// and related threads for a fairly in-depth discussion about this topic.
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByWeekNo3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByWeekNo3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2001, 1, 1),
            new CalDateTime(2003, 1, 31),
            new[]
            {
                new Period(new CalDateTime(2002, 1, 1, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 12, 31, 10, 0, 0, _tzid), Duration.FromMinutes(30))
            }
        );
    }

    /// <summary>
    /// RRULE:FREQ=YEARLY;BYWEEKNO=20;BYDAY=MO,TU,WE,TH,FR,SA,SU
    /// Includes every day in week 20.
    /// See http://lists.calconnect.org/pipermail/caldeveloper-l/2010-April/000042.html
    /// and related threads for a fairly in-depth discussion about this topic.
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByWeekNo4()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByWeekNo4)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 5, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 5, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 21, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 5, 23, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// DTSTART;TZID=US-Eastern:20020101T100000
    /// RRULE:FREQ=YEARLY;BYWEEKNO=1;BYDAY=MO,TU,WE,TH,FR,SA,SU
    /// Ensures that 20021230 and 20021231 are in week 1.
    /// Also ensures 20011231 is NOT in the result.
    /// See http://lists.calconnect.org/pipermail/caldeveloper-l/2010-April/000042.html
    /// and related threads for a fairly in-depth discussion about this topic.
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByWeekNo5()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByWeekNo5)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2001, 1, 1),
            new CalDateTime(2003, 1, 31),
            new[]
            {
                new Period(new CalDateTime(2002, 1, 1, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 1, 2, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 1, 3, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 1, 4, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 1, 5, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 1, 6, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 12, 30, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2002, 12, 31, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2003, 1, 1, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2003, 1, 2, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2003, 1, 3, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2003, 1, 4, 10, 0, 0, _tzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2003, 1, 5, 10, 0, 0, _tzid), Duration.FromMinutes(30))
            }
        );
    }

    /// <summary>
    /// See Page 123 of RFC 2445 - RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=TH
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByMonth2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByMonth2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 3, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 3, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 3, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 3, 25, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 123 of RFC 2445 - RRULE:FREQ=YEARLY;BYDAY=TH;BYMONTH=6,7,8
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByMonth3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByMonth3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1999, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 6, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 6, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 6, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 6, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 7, 31, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 14, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 21, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 28, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 18, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 25, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 16, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 23, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 7, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 8, 6, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 8, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 8, 20, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 8, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 6, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 6, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 6, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 6, 24, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 1, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 15, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 22, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 7, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 8, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 8, 12, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 8, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 8, 26, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 123 of RFC 2445:
    /// EXDATE;TZID=US-Eastern:19970902T090000
    /// RRULE:FREQ=MONTHLY;BYDAY=FR;BYMONTHDAY=13
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyByMonthDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyByMonthDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2000, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1998, 2, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 11, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1999, 8, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 10, 13, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 124 of RFC 2445 - RRULE:FREQ=MONTHLY;BYDAY=SA;BYMONTHDAY=7,8,9,10,11,12,13
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyByMonthDay2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyByMonthDay2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 6, 30),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 8, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 13, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 4, 11, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 5, 9, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 6, 13, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 124 of RFC 2445 - RRULE:FREQ=YEARLY;INTERVAL=4;BYMONTH=11;BYDAY=TU;BYMONTHDAY=2,3,4,5,6,7,8
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyByMonthDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyByMonthDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2004, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1996, 11, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2000, 11, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(2004, 11, 2, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 124 of RFC 2445 - RRULE:FREQ=MONTHLY;COUNT=3;BYDAY=TU,WE,TH;BYSETPOS=3
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyBySetPos1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyBySetPos1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(2004, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 4, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 7, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 6, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 124 of RFC 2445 - RRULE:FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-2
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyBySetPos2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyBySetPos2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 3, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 10, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 11, 27, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 12, 30, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 1, 29, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 2, 26, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1998, 3, 30, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=HOURLY;INTERVAL=3;UNTIL=19970902T170000Z        
    /// FIXME: The UNTIL time on this item has been altered to 19970902T190000Z to
    /// match the local EDT time occurrence of 3:00pm.  Is the RFC example incorrect?
    /// </summary>
    [Test, Category("Recurrence")]
    public void HourlyUntil1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.HourlyUntil1)!;
        EventOccurrenceTest(
            iCal,
            fromDate: new CalDateTime(1996, 1, 1),
            toDate: new CalDateTime(1998, 3, 31),
            expectedPeriods: new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 12, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 15, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 18, 0, 0, _tzid), Duration.FromHours(1)),
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=MINUTELY;INTERVAL=15;COUNT=6
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyCount1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyCount1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 2),
            new CalDateTime(1997, 9, 3),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 9, 15, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 9, 30, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 9, 45, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 15, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=MINUTELY;INTERVAL=90;COUNT=4
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyCount2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyCount2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 30, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 12, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 13, 30, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See https://sourceforge.net/projects/dday-ical/forums/forum/656447/topic/3827441
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyCount3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyCount3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2010, 8, 27),
            new CalDateTime(2010, 8, 28),
            new[]
            {
                new Period(new CalDateTime(2010, 8, 27, 11, 0, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 1, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 2, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 3, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 4, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 5, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 6, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 7, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 8, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 9, 0, _tzid), Duration.FromMinutes(3))
            }
        );
    }

    /// <summary>
    /// See https://sourceforge.net/projects/dday-ical/forums/forum/656447/topic/3827441
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyCount4()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyCount4)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2010, 8, 27),
            new CalDateTime(2010, 8, 28),
            new[]
            {
                new Period(new CalDateTime(2010, 8, 27, 11, 0, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 7, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 14, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 21, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 28, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 35, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 42, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 49, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 11, 56, 0, _tzid), Duration.FromMinutes(3)),
                new Period(new CalDateTime(2010, 8, 27, 12, 3, 0, _tzid), Duration.FromMinutes(3))
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=DAILY;BYHOUR=9,10,11,12,13,14,15,16;BYMINUTE=0,20,40
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyByHourMinute1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyByHourMinute1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1997, 9, 2),
            new CalDateTime(1997, 9, 4),
            new[]
            {
                new Period(new CalDateTime(1997, 9, 2, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 9, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 9, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 10, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 11, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 11, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 11, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 12, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 12, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 12, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 13, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 13, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 13, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 14, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 14, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 14, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 15, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 15, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 15, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 16, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 16, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 2, 16, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 9, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 9, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 10, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 10, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 10, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 11, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 11, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 11, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 12, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 12, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 12, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 13, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 13, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 13, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 14, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 14, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 14, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 15, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 15, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 15, 40, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 16, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 16, 20, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 9, 3, 16, 40, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=MINUTELY;INTERVAL=20;BYHOUR=9,10,11,12,13,14,15,16
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyByHour1()
    {
        var iCal1 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyByHourMinute1)!;
        var iCal2 = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyByHour1)!;
        ProgramTest.TestCal(iCal1);
        ProgramTest.TestCal(iCal2);
        var evt1 = iCal1.Events.First();
        var evt2 = iCal2.Events.First();

        var evt1Occ = evt1.GetOccurrences(new CalDateTime(1997, 9, 1)).TakeWhileBefore(new CalDateTime(1997, 9, 3))
            .ToList();
        var evt2Occ = evt2.GetOccurrences(new CalDateTime(1997, 9, 1)).TakeWhileBefore(new CalDateTime(1997, 9, 3))
            .ToList();
        Assert.That(evt1Occ.Count == evt2Occ.Count, Is.True,
            "MinutelyByHour1() does not match DailyByHourMinute1() as it should");
        for (var i = 0; i < evt1Occ.Count; i++)
            Assert.That(evt2Occ[i].Period, Is.EqualTo(evt1Occ[i].Period),
                "PERIOD " + i + " from DailyByHourMinute1 (" + evt1Occ[i].Period + ") does not match PERIOD " + i +
                " from MinutelyByHour1 (" + evt2Occ[i].Period + ")");
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=WEEKLY;INTERVAL=2;COUNT=4;BYDAY=TU,SU;WKST=MO
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyCountWkst3()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyCountWkst3)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 8, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 10, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 24, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// See Page 125 of RFC 2445 - RRULE:FREQ=WEEKLY;INTERVAL=2;COUNT=4;BYDAY=TU,SU;WKST=SU
    /// This is the same as WeeklyCountWkst3, except WKST is SU, which changes the results.
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyCountWkst4()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyCountWkst4)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(1996, 1, 1),
            new CalDateTime(1998, 12, 31),
            new[]
            {
                new Period(new CalDateTime(1997, 8, 5, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 17, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 19, 9, 0, 0, _tzid), Duration.FromHours(1)),
                new Period(new CalDateTime(1997, 8, 31, 9, 0, 0, _tzid), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Tests WEEKLY Frequencies to ensure that those with an INTERVAL > 1
    /// are correctly handled.  See Bug #1741093 - WEEKLY frequency eval behaves strangely.
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug1741093()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug1741093)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 7, 1),
            new CalDateTime(2007, 8, 1),
            new[]
            {
                new Period(new CalDateTime(2007, 7, 2, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 3, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 4, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 5, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 6, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 16, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 17, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 18, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 19, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 20, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 30, 8, 0, 0, _tzid), Duration.FromHours(9)),
                new Period(new CalDateTime(2007, 7, 31, 8, 0, 0, _tzid), Duration.FromHours(9))
            }
        );
    }

    [Test, Category("Recurrence")]
    public void Secondly_DefinedNumberOfOccurrences_ShouldSucceed()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Secondly1)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];
        var start = new LocalDateTime(2007, 6, 21, 8, 0).InZoneStrictly(tz);
        var end = new LocalDateTime(2007, 6, 21, 8, 1).InZoneStrictly(tz);

        var periods = new List<Period>();
        for (var dt = start; dt.ToInstant() < end.ToInstant(); dt = dt.PlusSeconds(1))
        {
            periods.Add(new Period(CalDateTime.FromZonedDateTime(dt), Duration.FromHours(9)));
        }

        var calStart = CalDateTime.FromZonedDateTime(start);
        var calEnd = CalDateTime.FromZonedDateTime(end); // End period is exclusive, not inclusive.

        EventOccurrenceTest(iCal, calStart, calEnd, periods.ToArray());
    }

    [Test, Category("Recurrence")]
    public void Minutely_DefinedNumberOfOccurrences_ShouldSucceed()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Minutely1)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];
        var start = new LocalDateTime(2007, 6, 21, 8, 0, 0).InZoneStrictly(tz);
        var end = new LocalDateTime(2007, 6, 21, 12, 0, 1).InZoneStrictly(tz); // End period is exclusive, not inclusive.

        var periods = new List<Period>();
        for (var dt = start; dt.ToInstant() < end.ToInstant(); dt = dt.PlusMinutes(1))
        {
            periods.Add(new Period(CalDateTime.FromZonedDateTime(dt), Duration.FromHours(9)));
        }

        var calStart = CalDateTime.FromZonedDateTime(start);
        var calEnd = CalDateTime.FromZonedDateTime(end);

        EventOccurrenceTest(iCal, calStart, calEnd, periods.ToArray());
    }

    [Test, Category("Recurrence")]
    public void Hourly_DefinedNumberOfOccurrences_ShouldSucceed()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Hourly1)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];
        var start = new LocalDateTime(2007, 6, 21, 8, 0, 0).InZoneStrictly(tz);
        var end = new LocalDateTime(2007, 6, 25, 8, 0, 1).InZoneStrictly(tz); // End period is exclusive, not inclusive.

        var periods = new List<Period>();
        for (var dt = start; dt.ToInstant() < end.ToInstant(); dt = dt.PlusHours(1))
        {
            periods.Add(new Period(CalDateTime.FromZonedDateTime(dt), Duration.FromHours(9)));
        }

        var calStart = CalDateTime.FromZonedDateTime(start);
        var calEnd = CalDateTime.FromZonedDateTime(end);

        EventOccurrenceTest(iCal, calStart, calEnd, periods.ToArray());
    }

    /// <summary>
    /// Ensures that "off-month" calculation works correctly
    /// </summary>
    [Test, Category("Recurrence")]
    public void MonthlyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MonthlyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2008, 1, 1, 7, 0, 0, _tzid),
            new CalDateTime(2008, 2, 29, 7, 0, 0, _tzid),
            new[]
            {
                new Period(new CalDateTime(2008, 2, 11, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2008, 2, 12, 7, 0, 0, _tzid), Duration.FromHours(24))
            }
        );
    }

    /// <summary>
    /// Ensures that "off-year" calculation works correctly
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2005, 1, 11, 7, 0, 0, _tzid),
            new CalDateTime(2010, 1, 31, 7, 0, 0, _tzid),
            [
                new Period(new CalDateTime(2005, 4, 11, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2005, 4, 12, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2007, 4, 9, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2007, 4, 10, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2009, 4, 13, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2009, 4, 14, 7, 0, 0, _tzid), Duration.FromHours(24))
            ]
        );
    }

    /// <summary>
    /// Ensures that "off-day" calculation works correctly
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 4, 11, 7, 0, 0, _tzid),
            new CalDateTime(2007, 4, 16, 7, 0, 0, _tzid),
            new[]
            {
                new Period(new CalDateTime(2007, 4, 12, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2007, 4, 15, 7, 0, 0, _tzid), Duration.FromHours(24))
            }
        );
    }

    /// <summary>
    /// Ensures that "off-hour" calculation works correctly
    /// </summary>
    [Test, Category("Recurrence")]
    public void HourlyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.HourlyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 4, 9, 10, 0, 0, _tzid),
            new CalDateTime(2007, 4, 10, 20, 0, 0, _tzid),
            new[]
            {
                // NOTE: this instance is included in the result set because it ends
                // after the start of the evaluation period.
                // See bug #3007244.
                // https://sourceforge.net/tracker/?func=detail&aid=3007244&group_id=187422&atid=921236
                new Period(new CalDateTime(2007, 4, 9, 7, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2007, 4, 10, 1, 0, 0, _tzid), Duration.FromHours(24)),
                new Period(new CalDateTime(2007, 4, 10, 19, 0, 0, _tzid), Duration.FromHours(24))
            }
        );
    }

    /// <summary>
    /// Ensures that the following recurrence functions properly.
    /// The desired result is "The last Weekend-day of September for the next 10 years."
    /// This specifically tests the BYSETPOS=-1 to accomplish this.
    /// </summary>
    [Test, Category("Recurrence")]
    public void YearlyBySetPos1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.YearlyBySetPos1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 1, 1, 0, 0, 0, _tzid),
            new CalDateTime(2020, 1, 1, 0, 0, 0, _tzid),
            new[]
            {
                new Period(new CalDateTime(2009, 9, 27, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 9, 26, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2011, 9, 25, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2012, 9, 30, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2013, 9, 29, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2014, 9, 28, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2015, 9, 27, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2016, 9, 25, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2017, 9, 30, 5, 30, 0), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2018, 9, 30, 5, 30, 0), Duration.FromMinutes(30))
            }
        );
    }

    /// <summary>
    /// Ensures that GetOccurrences() always returns a single occurrence
    /// for a non-recurring event.
    /// </summary>
    [Test, Category("Recurrence")]
    public void Empty1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Empty1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 1, 1, 0, 0, 0, _tzid),
            new CalDateTime(2010, 1, 1, 0, 0, 0, _tzid),
            new[]
            {
                new Period(new CalDateTime(2009, 9, 27, 5, 30, 0), new Duration(days: 3, minutes: 30))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for an HOURLY frequency.
    /// </summary>
    [Test, Category("Recurrence")]
    public void HourlyInterval2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.HourlyInterval2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 4, 9, 7, 0, 0),
            new CalDateTime(2007, 4, 10, 23, 0, 1), // End time is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 4, 9, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 11, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 15, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 19, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 23, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 3, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 11, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 15, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 19, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 10, 23, 0, 0), Duration.FromDays(1))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for an MINUTELY frequency.
    /// </summary>
    [Test, Category("Recurrence")]
    public void MinutelyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.MinutelyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 4, 9, 7, 0, 0),
            new CalDateTime(2007, 4, 9, 12, 0, 1), // End time is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 4, 9, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 7, 30, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 8, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 8, 30, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 9, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 9, 30, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 10, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 10, 30, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 11, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 11, 30, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 9, 12, 0, 0), Duration.FromDays(1))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for an DAILY frequency with an INTERVAL.
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyInterval2()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyInterval2)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 4, 9, 7, 0, 0),
            new CalDateTime(2007, 4, 27, 7, 0, 1), // End time is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 4, 9, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 11, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 13, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 15, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 17, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 19, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 21, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 23, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 25, 7, 0, 0), Duration.FromDays(1)),
                new Period(new CalDateTime(2007, 4, 27, 7, 0, 0), Duration.FromDays(1))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for an DAILY frequency with a BYDAY value.
    /// </summary>
    [Test, Category("Recurrence")]
    public void DailyByDay1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.DailyByDay1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 9, 10, 7, 0, 0),
            new CalDateTime(2007, 9, 27, 7, 0, 1), // End time is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 13, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 17, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 20, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 24, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 27, 7, 0, 0), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Ensures that DateUtil.AddWeeks works properly when week number is for previous year for selected date.
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyWeekStartsLastYear()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyWeekStartsLastYear)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2012, 1, 1, 7, 0, 0),
            new CalDateTime(2012, 1, 15, 11, 59, 59),
            new[]
            {
                new Period(new CalDateTime(2012, 1, 2, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 3, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 4, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 5, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 6, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 9, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 10, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 11, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 12, 7, 0, 0), Duration.Zero),
                new Period(new CalDateTime(2012, 1, 13, 7, 0, 0), Duration.Zero)
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for a WEEKLY frequency with an INTERVAL.
    /// </summary>
    [Test, Category("Recurrence")]
    public void WeeklyInterval1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.WeeklyInterval1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 9, 10, 7, 0, 0),
            new CalDateTime(2007, 12, 31, 11, 59, 59),
            new[]
            {
                new Period(new CalDateTime(2007, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 9, 24, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 10, 8, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 10, 22, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 11, 5, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 11, 19, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 12, 3, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 12, 17, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 12, 31, 7, 0, 0), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for a MONTHLY frequency.
    /// </summary>
    [Test, Category("Recurrence")]
    public void Monthly1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Monthly1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 9, 10, 7, 0, 0),
            new CalDateTime(2008, 9, 10, 7, 0, 1), // Period end is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 10, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 11, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2007, 12, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 1, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 2, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 3, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 4, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 5, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 6, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 7, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 8, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 9, 10, 7, 0, 0), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Ensures that RecurrencePattern.GetNextOccurrence() functions properly for a YEARLY frequency.
    /// </summary>
    [Test, Category("Recurrence")]
    public void Yearly1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Yearly1)!;
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2007, 9, 10, 7, 0, 0),
            new CalDateTime(2020, 9, 10, 7, 0, 1), // Period end is exclusive, not inclusive
            new[]
            {
                new Period(new CalDateTime(2007, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2008, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2009, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2010, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2011, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2012, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2013, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2014, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2015, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2016, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2017, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2018, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2019, 9, 10, 7, 0, 0), Duration.FromHours(1)),
                new Period(new CalDateTime(2020, 9, 10, 7, 0, 0), Duration.FromHours(1))
            }
        );
    }

    /// <summary>
    /// Tests a bug with WEEKLY recurrence values used with UNTIL.
    /// https://sourceforge.net/tracker/index.php?func=detail&aid=2912657&group_id=187422&atid=921236
    /// Sourceforge.net bug #2912657
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug2912657()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug2912657)!;
        var localTzid = iCal.Events.First().Start!.TzId;

        // Daily recurrence
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 12, 4, 0, 0, 0, localTzid),
            new CalDateTime(2009, 12, 12, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2009, 12, 4, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 5, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 6, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 7, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 8, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 9, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 10, 2, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            0,
            "America/New_York"
        );

        // Weekly with UNTIL value
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 12, 4, 0, 0, 0, localTzid),
            new CalDateTime(2009, 12, 10, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2009, 12, 4, 2, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            1,
            "America/New_York"
        );

        // Weekly with COUNT=2
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 12, 4, 0, 0, 0, localTzid),
            new CalDateTime(2009, 12, 12, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2009, 12, 4, 2, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2009, 12, 11, 2, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            2,
            "America/New_York"
        );
    }

    /// <summary>
    /// Tests a bug with WEEKLY recurrence values that cross year boundaries.
    /// https://sourceforge.net/tracker/?func=detail&aid=2916581&group_id=187422&atid=921236
    /// Sourceforge.net bug #2916581
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug2916581()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug2916581)!;
        var localTzid = iCal.TimeZones[0]!.TzId!;

        // Weekly across year boundary
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 12, 25, 0, 0, 0, localTzid),
            new CalDateTime(2010, 1, 3, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2009, 12, 25, 11, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 1, 1, 11, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            0
        );

        // Weekly across year boundary
        EventOccurrenceTest(
            iCal,
            new CalDateTime(2009, 12, 25, 0, 0, 0, localTzid),
            new CalDateTime(2010, 1, 3, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2009, 12, 26, 11, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 1, 2, 11, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            1
        );
    }

    /// <summary>
    /// Tests a bug with WEEKLY recurrence values
    /// https://sourceforge.net/tracker/?func=detail&aid=2959692&group_id=187422&atid=921236
    /// Sourceforge.net bug #2959692
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug2959692()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug2959692)!;
        var localTzid = iCal.TimeZones[0]!.TzId!;

        EventOccurrenceTest(
            iCal,
            new CalDateTime(2008, 1, 1, 0, 0, 0, localTzid),
            new CalDateTime(2008, 4, 1, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2008, 1, 3, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 1, 17, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 1, 31, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 2, 14, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 2, 28, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 3, 13, 17, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2008, 3, 27, 17, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            0
        );
    }

    /// <summary>
    /// Tests a bug with DAILY recurrence values
    /// https://sourceforge.net/tracker/?func=detail&aid=2966236&group_id=187422&atid=921236
    /// Sourceforge.net bug #2966236
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug2966236()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug2966236)!;
        var localTzid = iCal.TimeZones[0]!.TzId;

        EventOccurrenceTest(
            iCal,
            new CalDateTime(2010, 1, 1, 0, 0, 0, localTzid),
            new CalDateTime(2010, 3, 1, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2010, 1, 19, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 1, 26, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 2, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 9, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 16, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 23, 8, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            0
        );

        EventOccurrenceTest(
            iCal,
            new CalDateTime(2010, 2, 1, 0, 0, 0, localTzid),
            new CalDateTime(2010, 3, 1, 0, 0, 0, localTzid),
            new[]
            {
                new Period(new CalDateTime(2010, 2, 2, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 9, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 16, 8, 00, 00, localTzid), Duration.FromMinutes(30)),
                new Period(new CalDateTime(2010, 2, 23, 8, 00, 00, localTzid), Duration.FromMinutes(30))
            },
            0
        );
    }

    /// <summary>
    /// Tests a bug with events that span a very long period of time. (i.e. weeks, months, etc.)
    /// https://sourceforge.net/tracker/?func=detail&aid=3007244&group_id=187422&atid=921236
    /// Sourceforge.net bug #3007244
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug3007244()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Bug3007244)!;

        // date only cannot have a time zone
        EventOccurrenceTest(
            cal: iCal,
            fromDate: new CalDateTime(2010, 7, 18),
            toDate: new CalDateTime(2010, 7, 26),
            expectedPeriods: new[] { new Period(new CalDateTime(2010, 05, 23), Duration.FromDays(102)) },
            eventIndex: 0
        );

        // date only cannot have a time zone
        EventOccurrenceTest(
            cal: iCal,
            fromDate: new CalDateTime(2011, 7, 18),
            toDate: new CalDateTime(2011, 7, 26),
            expectedPeriods: new[] { new Period(new CalDateTime(2011, 05, 23), Duration.FromDays(102)) },
            eventIndex: 0
        );
    }

    [Test, Category("Recurrence")]
    // If duaration is specified via DTEND or time-only, then the ducation is exact.
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DTEND;TZID=Europe/Vienna:20241020T040000",
        "20241020T010000/PT3H", "20241027T010000/PT3H", "20241103T010000/PT3H")]
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:PT3H", "20241020T010000/PT3H",
        "20241027T010000/PT3H", "20241103T010000/PT3H")]

    // specified via DTEND: exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DTEND;TZID=Europe/Vienna:20241021T040000",
        "20241020T010000/PT27H", "20241027T010000/PT27H", "20241103T010000/PT27H")]
    // First days are applied nominal, then time exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:P1DT3H", "20241020T010000/P1DT3H",
        "20241027T010000/P1DT3H", "20241103T010000/P1DT3H")]
    // Exact, because duration is time-only
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:PT27H", "20241020T010000/PT27H",
        "20241027T010000/PT27H", "20241103T010000/PT27H")]

    // specified via DTEND: exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DTEND;TZID=Europe/Vienna:20241027T040000",
        "20241020T010000/PT172H", "20241027T010000/PT172H", "20241103T010000/PT172H")]
    // First days are applied nominal, then time exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:P7DT3H", "20241020T010000/P7DT3H",
        "20241027T010000/P7DT3H", "20241103T010000/P7DT3H")]
    // Exact, because duration is time-only
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:PT171H", "20241020T010000/PT171H",
        "20241027T010000/PT171H", "20241103T010000/PT171H")]

    // specified via DTEND: exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DTEND;TZID=Europe/Vienna:20241020T023000",
        "20241020T010000/PT1H30M", "20241027T010000/PT1H30M", "20241103T010000/PT1H30M")]
    // First days are applied nominal, then time exact
    [TestCase("DTSTART;TZID=Europe/Vienna:20241020T010000", "DURATION:PT1H30M", "20241020T010000/PT1H30M",
        "20241027T010000/PT1H30M", "20241103T010000/PT1H30M")]

    // The following cases cover cases where DTSTART or DTEND are nonexistent.
    //
    // There seems to be a conflicting specification in RFC 5545 section 3.3.10 regarding nonexistent recurrences.
    //
    // 1)
    // Recurrence rules may generate recurrence instances with an invalid
    // date (e.g., February 30) or nonexistent local time (e.g., 1:30 AM
    // on a day where the local time is moved forward by an hour at 1:00
    // AM).  Such recurrence instances MUST be ignored and MUST NOT be
    // counted as part of the recurrence set.
    //
    // 2)
    // If the computed local start time of a recurrence instance does not
    // exist, or occurs more than once, for the specified time zone, the
    // time of the recurrence instance is interpreted in the same manner
    // as an explicit DATE-TIME value describing that date and time, as
    // specified in Section 3.3.5.
    //
    // see https://github.com/ical-org/ical.net/issues/681
    [TestCase("DTSTART;TZID=Europe/Vienna:20250316T023000", "DTEND;TZID=Europe/Vienna:20250323T023000",
        "20250316T023000/PT168H", "20250323T023000/PT168H", "20250330T033000/PT168H")]
    [TestCase("DTSTART;TZID=Europe/Vienna:20250316T023000", "DURATION:P1W", "20250316T023000/P1W",
        "20250323T023000/P1W", "20250330T033000/P1W")]
    [TestCase("DTSTART;TZID=Europe/Vienna:20250316T023000", "DURATION:P7D", "20250316T023000/P7D",
        "20250323T023000/P7D", "20250330T033000/P7D")]

    public void DurationOfRecurrencesOverDst(string dtStart, string dtEnd, string? d1, string? d2, string? d3)
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>($"""
                                  BEGIN:VCALENDAR
                                  BEGIN:VEVENT
                                  {dtStart}
                                  {dtEnd}
                                  RRULE:FREQ=WEEKLY;COUNT=3
                                  END:VEVENT
                                  END:VCALENDAR
                                  """)!;

        var start = iCal.Events.First().Start;

        var expectedPeriods =
            new[] { d1, d2, d3 }
                .Where(x => x != null)
                .Select(x => Period.TryParse(x, null, out var period) ? period! : null!)
                .ToArray();

        for (var index = 0; index < expectedPeriods.Length; index++)
        {
            var p = expectedPeriods[index];
            var newStart = p.StartTime.ToLocalDateTime().ToCalDateTime(start!.TzId);

            if (p.EndTime is not null)
            {
                expectedPeriods[index] = new Period(newStart, p.EndTime.ToLocalDateTime().ToCalDateTime(start!.TzId));
            }
            else
            {
                expectedPeriods[index] = new Period(newStart, p.Duration!.Value);
            }
        }

        // date only cannot have a time zone
        EventOccurrenceTest(
            cal: iCal,
            fromDate: null,
            toDate: null,
            expectedPeriods: expectedPeriods,
            eventIndex: 0,
            // The above tests use nominal values as expected
            // results, so the time zone must be set.
            timeZone: "Europe/Vienna"
        );
    }

    /// <summary>
    /// Tests bug BYWEEKNO not working
    /// </summary>
    [Test, Category("Recurrence")]
    public void BugByWeekNoNotWorking()
    {
        var start = new CalDateTime(2019, 1, 1);
        var end = new CalDateTime(2019, 12, 31);

        var occurrences = new RecurrenceRule("FREQ=YEARLY;BYDAY=MO;BYWEEKNO=2")
            .Evaluate(start, start.ToZonedDateTime(_tzid)).TakeWhileBefore(end).ToList();

        Assert.That(occurrences, Has.Count.EqualTo(1));
        Assert.That(occurrences.First(), Is.EqualTo(new CalDateTime(2019, 1, 7).ToZonedDateTime(_tzid)));
    }

    /// <summary>
    /// Tests bug BYMONTH while FREQ=WEEKLY not working
    /// </summary>
    [Test, Category("Recurrence")]
    public void BugByMonthWhileFreqIsWeekly()
    {
        var start = new CalDateTime(2020, 1, 1);
        var end = new CalDateTime(2020, 12, 31);

        var occurrences = new RecurrenceRule("FREQ=WEEKLY;BYDAY=MO;BYMONTH=1")
            .Evaluate(start, start.ToZonedDateTime(_tzid)).TakeWhileBefore(end).ToList();

        Assert.That(occurrences, Has.Count.EqualTo(4));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences[0], Is.EqualTo(new CalDateTime(2020, 1, 6).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[1], Is.EqualTo(new CalDateTime(2020, 1, 13).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[2], Is.EqualTo(new CalDateTime(2020, 1, 20).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[3], Is.EqualTo(new CalDateTime(2020, 1, 27).ToZonedDateTime(_tzid)));
        }
    }

    [Test, Category("Recurrence")]
    public void ReccurenceRule_MaxDate_StopsOnCount()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2018, 1, 1, 12, 0, 0),
            Duration = Duration.FromHours(1),
            RecurrenceRule = new(FrequencyType.Daily)
            {
                Count = 10
            }
        };

        var occurrences = evt.GetOccurrences(new CalDateTime(2018, 1, 1))
            .TakeWhileBefore(CalDateTime.FromDateTimeDate(DateTime.MaxValue)).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(10), "There should be 10 occurrences of this event.");
    }

    /// <summary>
    /// Tests bug BYMONTH while FREQ=MONTHLY not working
    /// </summary>
    [Test, Category("Recurrence")]
    public void BugByMonthWhileFreqIsMonthly()
    {
        var start = new CalDateTime(2020, 1, 1);
        var end = new CalDateTime(2020, 12, 31);

        var occurrences = new RecurrenceRule("FREQ=MONTHLY;BYDAY=MO;BYMONTH=1")
            .Evaluate(start, start.ToZonedDateTime(_tzid)).TakeWhileBefore(end).ToList();

        Assert.That(occurrences, Has.Count.EqualTo(4));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences[0], Is.EqualTo(new CalDateTime(2020, 1, 6).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[1], Is.EqualTo(new CalDateTime(2020, 1, 13).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[2], Is.EqualTo(new CalDateTime(2020, 1, 20).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[3], Is.EqualTo(new CalDateTime(2020, 1, 27).ToZonedDateTime(_tzid)));
        }
    }

    /// <summary>
    /// Tests bug #3119920 - missing weekly occurences
    /// See https://sourceforge.net/tracker/?func=detail&aid=3119920&group_id=187422&atid=921236
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug3119920()
    {
        var rp = RecurrenceRule.Parse("FREQ=WEEKLY;UNTIL=20251126T120000;INTERVAL=1;BYDAY=MO");
        var start = new CalDateTime(2010, 11, 27, 9, 0, 0);

        var lastOccurrence = rp.Evaluate(start, start.ToZonedDateTime(_tzid))
            .TakeWhileBefore(rp.Until!)
            .Last();

        Assert.That(lastOccurrence, Is.EqualTo(new CalDateTime(2025, 11, 24, 9, 0, 0).ToZonedDateTime(_tzid)));
    }

    /// <summary>
    /// Tests bug #3178652 - 29th day of February in recurrence problems
    /// See https://sourceforge.net/tracker/?func=detail&aid=3178652&group_id=187422&atid=921236
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug3178652()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2011, 1, 29, 11, 0, 0),
            Duration = Duration.FromMinutes(90),
            Summary = "29th February Test",
            RecurrenceRule = new(FrequencyType.Monthly)
            {
                Until = new CalDateTime(2011, 12, 25, 0, 0, 0, CalDateTime.UtcTzId),
                FirstDayOfWeek = DayOfWeek.Sunday,
                ByMonthDay = [29]
            }
        };

        var occurrences = evt.GetOccurrences(new CalDateTime(2011, 1, 1)).TakeWhileBefore(new CalDateTime(2012, 1, 1))
            .ToList();
        Assert.That(occurrences, Has.Count.EqualTo(10),
            "There should be 10 occurrences of this event, one for each month except February and December.");
    }

    /// <summary>
    /// Tests bug #3292737 - Google Repeating Task Until Time  Bug
    /// See https://sourceforge.net/tracker/?func=detail&aid=3292737&group_id=187422&atid=921236
    /// </summary>
    [Test, Category("Recurrence")]
    public void Bug3292737()
    {
        var rp = RecurrenceRule.Parse("FREQ=WEEKLY;UNTIL=20251126");

        Assert.That(rp, Is.Not.Null);
        Assert.That(rp.Until, Is.EqualTo(new CalDateTime(2025, 11, 26)));
    }

    /// <summary>
    /// Tests Issue #432
    /// See https://github.com/rianjs/ical.net/issues/432
    /// </summary>
    [Test, Category("Recurrence")]
    public void Issue432()
    {
        var vEvent = new CalendarEvent
        {
            Start = new CalDateTime(2019, 1, 4, 8, 0, 0, "UTC"),
            RecurrenceRule = new(FrequencyType.Daily)
            {
                Until = new(2019, 5, 4, 8, 0, 0, "UTC")
            }
        };

        //Testing on both the first day and the next, results used to be different
        for (var i = 0; i <= 1; i++)
        {
            var checkTime = new CalDateTime(2019, 01, 04, 08, 00, 00).ToZonedDateTime("UTC");
            checkTime = checkTime.LocalDateTime.PlusDays(i).InZoneLeniently(checkTime.Zone);
            //Valid asking for the exact moment
            var occurrences = vEvent.GetOccurrences(checkTime).TakeWhile(p => p.Start == checkTime).ToList();
            Assert.That(occurrences, Has.Count.EqualTo(1));

            //Valid if asking for a range starting at the same moment
            occurrences = vEvent.GetOccurrences(checkTime).TakeWhileBefore(checkTime.PlusSeconds(1).ToInstant()).ToList();
            Assert.That(occurrences, Has.Count.EqualTo(1));

            //Valid if asking for a range starting before and ending after
            occurrences = vEvent.GetOccurrences(checkTime.PlusSeconds(-1))
                .TakeWhileBefore(checkTime.PlusSeconds(1).ToInstant())
                .ToList();
            Assert.That(occurrences, Has.Count.EqualTo(1));

            //Not valid if asking for a range starting before but ending at the same moment
            occurrences = vEvent.GetOccurrences(checkTime.PlusSeconds(-1)).TakeWhileBefore(checkTime.ToInstant()).ToList();
            Assert.That(occurrences.Count, Is.EqualTo(0));
        }
    }

    [Test, Category("Recurrence")]
    public void Issue432_AllDay()
    {
        var vEvent = new CalendarEvent
        {
            Start = CalDateTime.FromDateTime(DateTime.Parse("2020-01-11",
                CultureInfo.InvariantCulture)), // no time means all day
            End = CalDateTime.FromDateTime(DateTime.Parse("2020-01-11T00:00", CultureInfo.InvariantCulture)),
        };

        var occurrences = vEvent.GetOccurrences(new CalDateTime(2020, 01, 10, 0, 0, 0))
            .TakeWhileBefore(new CalDateTime(2020, 01, 11, 00, 00, 00));
        Assert.That(occurrences.Count, Is.EqualTo(0));
    }

    /// <summary>
    /// Tests the iCal holidays downloaded from apple.com
    /// </summary>
    [Test, Category("Recurrence")]
    public void UsHolidays()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.UsHolidays);
        Assert.That(iCal, Is.Not.Null, "iCalendar was not loaded.");
        var items = new Dictionary<string, CalDateTime>
        {
            { "Christmas", new CalDateTime(2006, 12, 25) },
            { "Thanksgiving", new CalDateTime(2006, 11, 23) },
            { "Veteran's Day", new CalDateTime(2006, 11, 11) },
            { "Halloween", new CalDateTime(2006, 10, 31) },
            { "Daylight Saving Time Ends", new CalDateTime(2006, 10, 29) },
            { "Columbus Day", new CalDateTime(2006, 10, 9) },
            { "Labor Day", new CalDateTime(2006, 9, 4) },
            { "Independence Day", new CalDateTime(2006, 7, 4) },
            { "Father's Day", new CalDateTime(2006, 6, 18) },
            { "Flag Day", new CalDateTime(2006, 6, 14) },
            { "John F. Kennedy's Birthday", new CalDateTime(2006, 5, 29) },
            { "Memorial Day", new CalDateTime(2006, 5, 29) },
            { "Mother's Day", new CalDateTime(2006, 5, 14) },
            { "Cinco de Mayo", new CalDateTime(2006, 5, 5) },
            { "Earth Day", new CalDateTime(2006, 4, 22) },
            { "Easter", new CalDateTime(2006, 4, 16) },
            { "Tax Day", new CalDateTime(2006, 4, 15) },
            { "Daylight Saving Time Begins", new CalDateTime(2006, 4, 2) },
            { "April Fool's Day", new CalDateTime(2006, 4, 1) },
            { "St. Patrick's Day", new CalDateTime(2006, 3, 17) },
            { "Washington's Birthday", new CalDateTime(2006, 2, 22) },
            { "President's Day", new CalDateTime(2006, 2, 20) },
            { "Valentine's Day", new CalDateTime(2006, 2, 14) },
            { "Lincoln's Birthday", new CalDateTime(2006, 2, 12) },
            { "Groundhog Day", new CalDateTime(2006, 2, 2) },
            { "Martin Luther King, Jr. Day", new CalDateTime(2006, 1, 16) },
            { "New Year's Day", new CalDateTime(2006, 1, 1) },
        };

        var occurrences = iCal.GetOccurrences(
            new CalDateTime(2006, 1, 1).ToZonedDateTime("US/Eastern"))
            .TakeWhileBefore(new CalDateTime(2006, 12, 31))
            .ToList();

        Assert.That(occurrences, Has.Count.EqualTo(items.Count), "The number of holidays did not evaluate correctly.");
        foreach (var o in occurrences)
        {
            var evt = o.Source as CalendarEvent;
            Assert.That(evt, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(items.ContainsKey(evt.Summary!), Is.True,
                    "Holiday text '" + evt.Summary + "' did not match known holidays.");
                Assert.That(o.Start, Is.EqualTo(items[evt.Summary!].ToZonedDateTime(_tzid)),
                    "Date/time of holiday '" + evt.Summary + "' did not match.");
            }
        }
    }

    /// <summary>
    /// Ensures that the StartTime and EndTime of periods have
    /// HasTime set to true if the beginning time had HasTime set
    /// to false.
    /// </summary>
    [Category("Recurrence")]
    [TestCase("SECONDLY", 1, true)]
    [TestCase("MINUTELY", 60, true)]
    [TestCase("HOURLY", 3600, true)]
    [TestCase("DAILY", 24 * 3600, false)]
    public void Evaluate1(string freq, int secsPerInterval, bool hasTime)
    {
        var cal = new Calendar();

        var evt = cal.Create<CalendarEvent>();
        evt.Summary = "Event summary";

        // Start at midnight, UTC time
        evt.Start = CalDateTime.FromDateTimeDate(DateTime.UtcNow);

        // This case (DTSTART of type DATE and FREQ=MINUTELY) is undefined in RFC 5545.
        // ical.net handles the case by pretending DTSTART has the time set to midnight.
        evt.RecurrenceRule = new($"FREQ={freq};INTERVAL=10;COUNT=5");

        var occurrences = evt.GetOccurrences(evt.Start.ToLocalDateTime().InUtc().PlusHours(-24))
            .TakeWhileBefore(evt.Start.Date.PlusDays(100).AtMidnight().InUtc().ToInstant())
            .ToList();

        var startDates = occurrences.Select(x => x.Start.ToInstant()).ToList();

        var expectedStartDates = Enumerable.Range(0, 5)
            .Select(i => DateTime.UtcNow.Date.AddSeconds(i * secsPerInterval * 10))
            .Select(x => x.ToInstant())
            .ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Select(x => x.End.ToInstant() > x.Start.ToInstant()), Is.All.True);
            Assert.That(startDates, Is.EqualTo(expectedStartDates));
        }
    }

    [Test, Category("Recurrence")]
    public void RecurrenceRule1()
    {
        // NOTE: evaluators are not generally meant to be used directly like this.
        // However, this does make a good test to ensure they behave as they should.
        var pattern = new RecurrenceRule("FREQ=SECONDLY;INTERVAL=10");

        var startDate = new CalDateTime(2008, 3, 30, 23, 59, 40);
        var fromDate = startDate.ToZonedDateTime("US/Eastern");
        var toDate = new CalDateTime(2008, 3, 31, 0, 0, 11);

        var occurrences = pattern.Evaluate(startDate, fromDate)
            .TakeWhileBefore(toDate)
            .ToList();

        Assert.That(occurrences, Has.Count.EqualTo(4));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences[0], Is.EqualTo(new CalDateTime(2008, 3, 30, 23, 59, 40).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[1], Is.EqualTo(new CalDateTime(2008, 3, 30, 23, 59, 50).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[2], Is.EqualTo(new CalDateTime(2008, 3, 31, 00, 00, 00).ToZonedDateTime(_tzid)));
            Assert.That(occurrences[3], Is.EqualTo(new CalDateTime(2008, 3, 31, 00, 00, 10).ToZonedDateTime(_tzid)));
        }
    }

    [Test, Category("Recurrence")]
    public void RecurrenceRule2()
    {
        // NOTE: evaluators are generally not meant to be used directly like this.
        // However, this does make a good test to ensure they behave as they should.
        var pattern = new RecurrenceRule("FREQ=MINUTELY;INTERVAL=1");

        var us = new CultureInfo("en-US");

        var startDate = CalDateTime.FromDateTime(DateTime.Parse("3/31/2008 12:00:10 AM", us));
        var fromDate = CalDateTime.FromDateTime(DateTime.Parse("4/1/2008 10:08:10 AM", us));
        var toDate = CalDateTime.FromDateTime(DateTime.Parse("4/1/2008 10:43:23 AM", us));

        var occurrences = pattern.Evaluate(startDate, fromDate)
            .TakeWhileBefore(toDate);

        Assert.That(occurrences.Count, Is.Not.EqualTo(0));
    }

    [Test, Category("Recurrence")]
    public void GetOccurrences1()
    {
        var cal = new Calendar();
        var evt = cal.Create<CalendarEvent>();
        evt.Start = new CalDateTime(2009, 11, 18, 5, 0, 0);
        evt.End = new CalDateTime(2009, 11, 18, 5, 10, 0);
        evt.RecurrenceRule = new(FrequencyType.Daily);
        evt.Summary = "xxxxxxxxxxxxx";

        var previousDateAndTime = new CalDateTime(2009, 11, 17, 0, 15, 0);
        var previousDateOnly = new CalDateTime(2009, 11, 17, 23, 15, 0);
        var laterDateOnly = new CalDateTime(2009, 11, 19, 3, 15, 0);
        var laterDateAndTime = new CalDateTime(2009, 11, 19, 11, 0, 0);
        var end = new CalDateTime(2009, 11, 23, 0, 0, 0);

        var occurrences = evt.GetOccurrences(previousDateAndTime).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(5));

        occurrences = evt.GetOccurrences(previousDateOnly).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(5));

        occurrences = evt.GetOccurrences(laterDateOnly).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(4));

        occurrences = evt.GetOccurrences(laterDateAndTime).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(3));

        // Add ByHour "9" and "12"            
        evt.RecurrenceRule.ByHour.Add(9);
        evt.RecurrenceRule.ByHour.Add(12);

        occurrences = evt.GetOccurrences(previousDateAndTime).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(10));

        occurrences = evt.GetOccurrences(previousDateOnly).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(10));

        occurrences = evt.GetOccurrences(laterDateOnly).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(8));

        occurrences = evt.GetOccurrences(laterDateAndTime).TakeWhileBefore(end).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(7));
    }

    [Test, Category("Recurrence")]
    public void TryingToSetInvalidFrequency_ShouldThrow()
    {
        using (Assert.EnterMultipleScope())
        {
            // Using the constructor
            Assert.That(() => _ = new RecurrenceRule((FrequencyType) int.MaxValue, 1),
                Throws.TypeOf<ArgumentOutOfRangeException>());

            // Using the property
            Assert.That(() => _ = new RecurrenceRule { Frequency = (FrequencyType) 9876543 },
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }

    [Test, Category("Recurrence")]
    public void Test2()
    {
        var cal = new Calendar();
        var evt = cal.Create<CalendarEvent>();
        evt.Summary = "Event summary";
        evt.Start = CalDateTime.FromDateTime(DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc));

        var recur = new RecurrenceRule();
        recur.Frequency = FrequencyType.Daily;
        recur.Count = 3;
        recur.ByDay.Add(new WeekDay(DayOfWeek.Monday));
        recur.ByDay.Add(new WeekDay(DayOfWeek.Wednesday));
        recur.ByDay.Add(new WeekDay(DayOfWeek.Friday));
        evt.RecurrenceRule = recur;

        Assert.That(
            string.Equals(recur.ToString(), "FREQ=DAILY;COUNT=3;BYDAY=MO,WE,FR", StringComparison.Ordinal),
            Is.True,
            "Serialized recurrence string is incorrect");
    }

    [Test, Category("Recurrence")]
    public void Test4()
    {
        var rpattern = new RecurrenceRule();
        rpattern.ByDay.Add(new WeekDay(DayOfWeek.Saturday));
        rpattern.ByDay.Add(new WeekDay(DayOfWeek.Sunday));

        rpattern.Frequency = FrequencyType.Weekly;

        var evtStart = new CalDateTime(2006, 12, 1);
        var evtEnd = new CalDateTime(2007, 1, 1);

        // Add the exception dates
        var occurrences = rpattern.Evaluate(evtStart, evtStart)
            .TakeWhileBefore(evtEnd)
            .ToList();

        Assert.That(occurrences, Has.Count.EqualTo(10));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences[0].Day, Is.EqualTo(2));
            Assert.That(occurrences[1].Day, Is.EqualTo(3));
            Assert.That(occurrences[2].Day, Is.EqualTo(9));
            Assert.That(occurrences[3].Day, Is.EqualTo(10));
            Assert.That(occurrences[4].Day, Is.EqualTo(16));
            Assert.That(occurrences[5].Day, Is.EqualTo(17));
            Assert.That(occurrences[6].Day, Is.EqualTo(23));
            Assert.That(occurrences[7].Day, Is.EqualTo(24));
            Assert.That(occurrences[8].Day, Is.EqualTo(30));
            Assert.That(occurrences[9].Day, Is.EqualTo(31));
        }
    }

    [Test]

    // RRULE and RDATE both exceed y10k when converted to UTC, which is done when
    // ordering the occurrences.
    [TestCase("""
              BEGIN:VCALENDAR
              BEGIN:VEVENT
              DTSTART;TZID=America/New_York:99991231T220000
              RRULE:FREQ=DAILY;BYHOUR=22,23;COUNT=2
              RDATE;TZID=America/Chicago:99991231T221000
              END:VEVENT
              END:VCALENDAR
              """, true)]

    // y10k exceeded due to the event duration. Start is valid, but End exceeds y10k.
    [TestCase("""
              BEGIN:VCALENDAR
              BEGIN:VEVENT
              DTSTART;TZID=America/New_York:99991230T220000
              DURATION:PT24H
              RRULE:FREQ=DAILY;BYHOUR=22,23;COUNT=2
              END:VEVENT
              END:VCALENDAR
              """, true)]

    // Events are merged in different places than individual RRULES of a single event
    [TestCase("""
              BEGIN:VCALENDAR
              BEGIN:VEVENT
              DTSTART;TZID=America/New_York:99991231T220000
              END:VEVENT
              BEGIN:VEVENT
              DTSTART;TZID=America/Chicago:99991231T221000
              END:VEVENT
              END:VCALENDAR
              """, true)]
    public void Recurrence_WithOutOfBoundsUtc_ShouldFailWithCorrectException(string ical, bool shouldThrow)
    {
        var cal = _serializerSwitch.Deserialize<Calendar>(ical)!;
        Assert.That(() => cal.GetOccurrences(CalendarTimeZoneProviders.TzdbWithAliases[_tzid]).ToList(),
            shouldThrow ? Throws.InstanceOf<EvaluationOutOfRangeException>() : Throws.Nothing);
    }

    // DTSTART matches the RRULE, but no later value exists before the end of
    // the supported date range, so the only occurrence is DTSTART. Evaluation
    // must stop at UNTIL instead of searching for a next value until it overflows.
    [TestCase("99960229T090000Z", "FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=29;UNTIL=99970101T000000Z")]
    [TestCase("20200101T090000Z", "FREQ=DAILY;INTERVAL=2000000;BYMONTH=1;BYMONTHDAY=1;UNTIL=20300101T000000Z")]
    [TestCase("99960229T090000Z", "FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=29;BYSETPOS=1;UNTIL=99970101T000000Z")]
    [TestCase("99960229T090000Z", "FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=29;BYSETPOS=-1;UNTIL=99970101T000000Z")]
    public void Recurrence_WithUntilAndNoLaterMatch_ShouldOnlyReturnDtStart(string dtStart, string rrule)
    {
        var ical = $"""
                    BEGIN:VCALENDAR
                    BEGIN:VEVENT
                    DTSTART:{dtStart}
                    RRULE:{rrule}
                    END:VEVENT
                    END:VCALENDAR
                    """;
        var cal = _serializerSwitch.Deserialize<Calendar>(ical);

        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).ToList(), Has.Count.EqualTo(1));
    }

    // Calendar-boundary rounding must preserve every occurrence through UNTIL.
    // A conservative seed limit beyond the supported date range must still
    // preserve the inclusive UNTIL boundary.
    [TestCase("20231231T090000Z", "FREQ=MONTHLY;BYMONTHDAY=31;UNTIL=20240130T235959Z", 1, "20231231T090000Z")]
    [TestCase("20200101T090000Z", "FREQ=YEARLY;BYMONTH=1;BYMONTHDAY=1;UNTIL=20241223T235959Z", 5, "20240101T090000Z")]
    [TestCase("99991229T090000Z", "FREQ=DAILY;UNTIL=99991230T090000Z", 2, "99991230T090000Z")]
    [TestCase("99981231T090000Z", "FREQ=YEARLY;UNTIL=99991222T090000Z", 1, "99981231T090000Z")]
    public void Recurrence_WithUntilAtCalendarBoundary_ShouldPreserveOccurrences(
        string dtStart, string rrule, int expectedCount, string lastStart)
    {
        var ical = $"""
                    BEGIN:VCALENDAR
                    BEGIN:VEVENT
                    DTSTART:{dtStart}
                    RRULE:{rrule}
                    END:VEVENT
                    END:VCALENDAR
                    """;
        var occurrences = _serializerSwitch.Deserialize<Calendar>(ical).GetOccurrences(DateTimeZone.Utc).ToList();

        Assert.That(occurrences, Has.Count.EqualTo(expectedCount));
        Assert.That(occurrences[occurrences.Count - 1].Period.Start.ToDateTimeUtc()
            .ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture), Is.EqualTo(lastStart));
    }

    [Test, Category("Recurrence")]
    public void ExDateShouldFilterOutAllPeriods()
    {
        //One-day event starting Aug 23 (inclusive), ending Aug 24 (exclusive), repeating daily until Aug 24 (exclusive).
        //I.e. an event that occupies all of Aug 23, and no more, with zero recurrences.
        //Then exclude Aug 23 and Aug 24 from the set of recurrences.
        const string ical = @"BEGIN:VCALENDAR
BEGIN:VEVENT
DTSTART;VALUE=DATE:20120823
DTEND;VALUE=DATE:20120824
RRULE:FREQ=DAILY;UNTIL=20120824
EXDATE;VALUE=DATE:20120824
EXDATE;VALUE=DATE:20120823
DTSTAMP:20131031T111655Z
CREATED:20120621T142631Z
TRANSP:TRANSPARENT
END:VEVENT
END:VCALENDAR";
        var calendar = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var firstEvent = calendar.Events.First();
        var startSearch = new CalDateTime(2010, 1, 1);
        var endSearch = new CalDateTime(2016, 12, 31);

        var occurrences = firstEvent.GetOccurrences(startSearch).TakeWhileBefore(endSearch).Select(o => o.Period)
            .ToList();
        Assert.That(occurrences.Count == 0, Is.True);
    }

    [Test, Category("Recurrence")]
    public void RDateShouldBeUnionedWithRecurrenceSet()
    {
        //Issues #118 and #107 on Github
        const string ical =
            @"BEGIN:VCALENDAR
PRODID:-//ddaysoftware.com//NONSGML DDay.iCal 1.0//EN
VERSION:2.0
BEGIN:VEVENT
DTSTART;TZID=US-Eastern:20160829T080000
DTEND;TZID=US-Eastern:20160829T090000
EXDATE;TZID=US-Eastern:20160830T080000
EXDATE;TZID=US-Eastern:20160831T080000
RDATE;TZID=US-Eastern:20160830T100000
RDATE;TZID=US-Eastern:20160831T100000
RRULE:FREQ=DAILY
UID:abab717c-1786-4efc-87dd-6859c2b48eb6
END:VEVENT
END:VCALENDAR";

        var calendar = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var firstEvent = calendar.Events.First();
        var startSearch = CalDateTime.FromDateTime(DateTime.Parse("2015-08-28T07:00:00", CultureInfo.InvariantCulture), _tzid)
            .ToZonedDateTime();
        var endSearch = CalDateTime.FromDateTime(DateTime.Parse("2016-08-28T07:00:00", CultureInfo.InvariantCulture).AddDays(7), _tzid)
            .ToZonedDateTime()
            .ToInstant();

        var occurrences = firstEvent.GetOccurrences(startSearch).TakeWhileBefore(endSearch)
            .Select(o => o.Period)
            .ToList();

        var firstExpectedOccurrence = CalDateTime.FromDateTime(DateTime.Parse("2016-08-29T08:00:00", CultureInfo.InvariantCulture), _tzid).ToZonedDateTime();
        Assert.That(occurrences.First().Start, Is.EqualTo(firstExpectedOccurrence));

        var firstExpectedRDate = CalDateTime.FromDateTime(DateTime.Parse("2016-08-30T10:00:00", CultureInfo.InvariantCulture), _tzid).ToZonedDateTime();
        Assert.That(occurrences[1].Start.Equals(firstExpectedRDate), Is.True);

        var secondExpectedRDate = CalDateTime.FromDateTime(DateTime.Parse("2016-08-31T10:00:00", CultureInfo.InvariantCulture), _tzid).ToZonedDateTime();
        Assert.That(occurrences[2].Start.Equals(secondExpectedRDate), Is.True);
    }

    [Test]
    public void OccurrenceMustBeCompletelyContainedWithinSearchRange()
    {
        //https://github.com/rianjs/ical.net/issues/121

        const string ical = @"BEGIN:VCALENDAR
PRODID:-//github.com/rianjs/ical.net//NONSGML ical.net 2.2//EN
VERSION:2.0
BEGIN:VEVENT
SUMMARY:This is an event
DTEND;TZID=UTC:20160801T080000
DTSTAMP:20160905T142724Z
DTSTART;TZID=UTC:20160801T070000
RRULE:FREQ=WEEKLY;INTERVAL=1;BYDAY=WE;UNTIL=20160831T070000
UID:abab717c-1786-4efc-87dd-6859c2b48eb6
END:VEVENT
END:VCALENDAR";

        var rrule = new RecurrenceRule(FrequencyType.Weekly, interval: 1)
        {
            Until = new CalDateTime("20160831T070000"),
            ByDay = new List<WeekDay> { new WeekDay(DayOfWeek.Wednesday) },
        };

        var start = DateTime.Parse("2016-08-01T07:00:00", CultureInfo.InvariantCulture);
        var end = start.AddHours(1);
        var e = new CalendarEvent
        {
            DtStart = CalDateTime.FromDateTime(start, "UTC"),
            DtEnd = CalDateTime.FromDateTime(end, "UTC"),
            RecurrenceRule = rrule,
            Summary = "This is an event",
            Uid = "abab717c-1786-4efc-87dd-6859c2b48eb6",
        };

        var deserializedCalendar = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var firstEvent = deserializedCalendar.Events.First();
        var calendar = new Calendar();
        calendar.Events.Add(e);

        Assert.That(firstEvent, Is.EqualTo(e));

        var startSearch = CalDateTime.FromDateTime(DateTime.Parse("2016-07-01T00:00:00", CultureInfo.InvariantCulture), "UTC");
        var endSearch = CalDateTime.FromDateTime(DateTime.Parse("2016-08-31T07:00:00", CultureInfo.InvariantCulture), "UTC");

        var lastExpected = CalDateTime.FromDateTime(DateTime.Parse("2016-08-31T07:00:00", CultureInfo.InvariantCulture), "UTC").ToZonedDateTime();
        var occurrences = firstEvent.GetOccurrences(startSearch.ToZonedDateTime())
            .TakeWhileBefore(endSearch.ToZonedDateTime().ToInstant())
            .Select(o => o.Period)
            .ToList();

        Assert.That(occurrences.Last().Start.Equals(lastExpected), Is.False);

        //Create 1 second of overlap
        endSearch = CalDateTime.FromDateTime(endSearch.ToDateTimeUnspecified().AddSeconds(1), "UTC");
        occurrences = firstEvent.GetOccurrences(startSearch.ToZonedDateTime()).TakeWhileBefore(endSearch.ToZonedDateTime().ToInstant())
            .Select(o => o.Period)
            .ToList();

        Assert.That(occurrences.Last().Start.Equals(lastExpected), Is.True);
    }

    [Test, Category("RECURRENCE-ID")]
    public void EventWithZonedRecurrenceId_Should_ReplaceOriginalEvent_Occurrence()
    {
        // This test goes back to issue #120
        const string ical = """
                            BEGIN:VCALENDAR
                            PRODID:-//Google Inc//Google Calendar 70.9054//EN
                            VERSION:2.0
                            CALSCALE:GREGORIAN
                            METHOD:PUBLISH
                            X-WR-CALNAME:Calendar 2
                            X-WR-TIMEZONE:Europe/Bucharest
                            BEGIN:VEVENT
                            DTSTART;TZID=Europe/Bucharest:20160829T110000
                            DTEND;TZID=Europe/Bucharest:20160829T163000
                            RRULE:FREQ=DAILY
                            DTSTAMP:20160901T104339Z
                            UID:someid@google.com
                            CREATED:20160901T104300Z
                            DESCRIPTION:
                            LAST-MODIFIED:20160901T104311Z
                            LOCATION:
                            SEQUENCE:1
                            STATUS:CONFIRMED
                            SUMMARY:Master Event
                            TRANSP:OPAQUE
                            END:VEVENT
                            BEGIN:VEVENT
                            DTSTART;TZID=Europe/Bucharest:20160901T163000
                            DTEND;TZID=Europe/Bucharest:20160901T220000
                            DTSTAMP:20160901T104339Z
                            UID:someid@google.com
                            RECURRENCE-ID;TZID=Europe/Bucharest:20160901T110000
                            CREATED:20160901T104300Z
                            DESCRIPTION:
                            LAST-MODIFIED:20160901T104314Z
                            LOCATION:
                            SEQUENCE:2
                            STATUS:CONFIRMED
                            SUMMARY:Override Event for Sept 1
                            TRANSP:OPAQUE
                            END:VEVENT
                            BEGIN:VEVENT
                            DTSTART;TZID=Europe/Bucharest:20160903T070000
                            DTEND;TZID=Europe/Bucharest:20160903T123000
                            DTSTAMP:20160901T104339Z
                            UID:someid@google.com
                            RECURRENCE-ID;TZID=Europe/Bucharest:20160903T110000
                            CREATED:20160901T104300Z
                            DESCRIPTION:
                            LAST-MODIFIED:20160901T104315Z
                            LOCATION:
                            SEQUENCE:2
                            STATUS:CONFIRMED
                            SUMMARY:Override Event for Sept 3
                            TRANSP:OPAQUE
                            END:VEVENT
                            END:VCALENDAR
                            """;

        var calendar = _serializerSwitch.Deserialize<Calendar>(ical)!;

        var tz = calendar.TimeZoneProvider["Europe/Bucharest"];

        var orderedOccurrences = calendar.GetOccurrences(tz)
            .Take(10)
            .ToList();

        var expectedSept1Start = new LocalDateTime(2016, 9, 1, 16, 30).InZoneStrictly(tz);
        var expectedSept1End = new LocalDateTime(2016, 9 ,1, 22, 0).InZoneStrictly(tz);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(orderedOccurrences[3].Start, Is.EqualTo(expectedSept1Start));
            Assert.That(orderedOccurrences[3].End, Is.EqualTo(expectedSept1End));
        }

        var expectedSept3Start = new LocalDateTime(2016, 9, 3, 7, 0).InZoneStrictly(tz);
        var expectedSept3End = new LocalDateTime(2016, 9, 3, 12, 30).InZoneStrictly(tz);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(orderedOccurrences[5].Start, Is.EqualTo(expectedSept3Start));
            Assert.That(orderedOccurrences[5].End, Is.EqualTo(expectedSept3End));
        }
    }

    [Test]
    public void AddExDateToEventAfterGetOccurrencesShouldRecomputeResult()
    {
        var searchStart = _now.ToLocalDateTime().PlusDays(-1).ToCalDateTime();
        var searchEnd = _now.ToLocalDateTime().PlusDays(7).ToCalDateTime();
        var e = GetEventWithRecurrenceRule();
        var occurrences = e.GetOccurrences(searchStart).TakeWhileBefore(searchEnd).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(5));

        var exDate = _now.ToLocalDateTime().PlusDays(1).ToCalDateTime();
        e.ExceptionDates.Add(exDate);
        occurrences = e.GetOccurrences(searchStart).TakeWhileBefore(searchEnd).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(4));

        //Specifying just a date should "black out" that date
        var excludeTwoDaysFromNow = new CalDateTime(_now.Date.PlusDays(2));
        e.ExceptionDates.Add(excludeTwoDaysFromNow);
        occurrences = e.GetOccurrences(searchStart).TakeWhileBefore(searchEnd).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(3));
    }

    private static readonly CalDateTime _now = new(2026, 2, 24, 11, 30, 21);
    private static readonly CalDateTime _later = _now.ToLocalDateTime().PlusHours(1).ToCalDateTime();

    private static CalendarEvent GetEventWithRecurrenceRule()
    {
        var calendarEvent = new CalendarEvent
        {
            Start = _now,
            End = _later,
            RecurrenceRule = new(FrequencyType.Daily, 1)
            {
                Count = 5,
            },
            Resources = ["Foo", "Bar", "Baz"],
        };
        return calendarEvent;
    }

    [Test]
    public void ExDatesShouldGetMergedInOutput()
    {
        var start = _now.ToLocalDateTime().PlusYears(-1).ToCalDateTime();
        var end = start.ToLocalDateTime().PlusHours(1).ToCalDateTime();
        var e = new CalendarEvent
        {
            DtStart = start,
            DtEnd = end,
            RecurrenceRule = new RecurrenceRule(FrequencyType.Daily)
            {
                Until = start.ToLocalDateTime().PlusYears(2).ToCalDateTime()
            }
        };

        var firstExclusion = start.ToLocalDateTime().PlusDays(4).ToCalDateTime();
        e.ExceptionDates.Add(firstExclusion);
        var serialized = _serializerSwitch.Serialize(e);
        Assert.That(Regex.Matches(serialized, "EXDATE:"), Has.Count.EqualTo(1));

        var secondExclusion = start.ToLocalDateTime().PlusDays(5).ToCalDateTime();
        e.ExceptionDates.Add(secondExclusion);
        serialized = _serializerSwitch.Serialize(e);
        Assert.That(Regex.Matches(serialized, "EXDATE:"), Has.Count.EqualTo(1));
    }

    [Test]
    public void ExDateTimeZone_Tests()
    {
        const string tzid = "Europe/Stockholm";

        var now = _now.ToLocalDateTime();
        var later = _later.ToLocalDateTime();

        var e = new CalendarEvent
        {
            DtStart = new CalDateTime(now, tzid),
            DtEnd = new CalDateTime(later, tzid),
            RecurrenceRule = new(FrequencyType.Daily, 1)
            {
                Count = 10
            }
        };

        e.ExceptionDates.Add(new CalDateTime(now.PlusDays(1), tzid));

        var serialized = _serializerSwitch.Serialize(e);
        const string expected = "TZID=Europe/Stockholm";
        Assert.That(Regex.Matches(serialized, expected), Has.Count.EqualTo(3));

        e.ExceptionDates.Add(new CalDateTime(now.PlusDays(2), tzid));
        serialized = _serializerSwitch.Serialize(e);
        Assert.That(Regex.Matches(serialized, expected), Has.Count.EqualTo(3));
    }

    [Test, Category("Recurrence")]
    public void OneDayRange()
    {
        var vEvent = new CalendarEvent
        {
            Start = CalDateTime.FromDateTime(DateTime.Parse("2019-06-07 0:00:00", CultureInfo.InvariantCulture)),
            End = CalDateTime.FromDateTime(DateTime.Parse("2019-06-08 00:00:00", CultureInfo.InvariantCulture))
        };

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];

        //Testing on both the first day and the next, results used to be different
        for (var i = 0; i <= 1; i++)
        {
            var checkTime = new LocalDate(2019, 6, 7)
                .PlusDays(i)
                .AtStartOfDayInZone(tz);

            //Valid if asking for a range starting at the same moment
            var occurrences = vEvent.GetOccurrences(checkTime)
                .TakeWhileBefore(checkTime.PlusHours(24).ToInstant())
                .ToList();

            Assert.That(occurrences, Has.Count.EqualTo(i == 0 ? 1 : 0));
        }
    }

    [Test, Category("Recurrence")]
    public void SpecificMinute()
    {
        var vEvent = new CalendarEvent
        {
            Start = CalDateTime.FromDateTime(DateTime.Parse("2009-01-01 09:00:00", CultureInfo.InvariantCulture)),
            End = CalDateTime.FromDateTime(DateTime.Parse("2009-01-01 17:00:00", CultureInfo.InvariantCulture)),
            RecurrenceRule = new(FrequencyType.Daily)
        };

        // Exactly on start time
        var testingTime = new CalDateTime(2019, 6, 7, 9, 0, 0).ToZonedDateTime(_tzid);

        var occurrences = vEvent.GetOccurrences(testingTime).TakeWhile(p => p.Start == testingTime).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(1));

        // One second before end time
        testingTime = new CalDateTime(2019, 6, 7, 16, 59, 59).ToZonedDateTime(_tzid);

        occurrences = vEvent.GetOccurrences(testingTime).TakeWhileBefore(testingTime.ToInstant()).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(1));

        // Exactly on end time
        testingTime = new CalDateTime(2019, 6, 7, 17, 0, 0).ToZonedDateTime(_tzid);

        occurrences = vEvent.GetOccurrences(testingTime).TakeWhileBefore(testingTime.ToInstant()).ToList();
        Assert.That(occurrences.Count, Is.EqualTo(0));
    }

    [TestCase(null, false)]
    [TestCase(CalDateTime.UtcTzId, false)]
    [TestCase("America/New_York", true)]
    public void DisallowedUntilShouldThrow(string? tzId, bool shouldThrow)
    {
        var dt = new CalDateTime(2025, 11, 08, 10, 30, 00, tzId);
        var recPattern = new RecurrenceRule(FrequencyType.Daily, 1);

        if (shouldThrow)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => recPattern.Until = dt);
        }
        else
        {
            recPattern.Until = dt;
            Assert.That(recPattern.Until, Is.EqualTo(dt));
        }
    }

    [Test]
    public void InclusiveRruleUntil()
    {
        const string icalText =
            """
            BEGIN:VCALENDAR
            BEGIN:VEVENT
            DTSTART;VALUE=DATE:20180101
            DTEND;VALUE=DATE:20180102
            RRULE:FREQ=WEEKLY;UNTIL=20180105;BYDAY=MO,TU,WE,TH,FR
            DTSTAMP:20170926T001103Z
            UID:5kvks79u4nurqopt7qv4fi1jo8@google.com
            CREATED:20170922T131958Z
            DESCRIPTION:
            LAST-MODIFIED:20170922T131958Z
            LOCATION:
            SEQUENCE:0
            STATUS:CONFIRMED
            SUMMARY:Holiday Break - No School
            TRANSP:TRANSPARENT
            END:VEVENT
            END:VCALENDAR
            """;
        const string timeZoneId = @"Eastern Standard Time";
        var calendar = _serializerSwitch.Deserialize<Calendar>(icalText)!;
        var firstEvent = calendar.Events.First();
        var startSearch =
            CalDateTime.FromDateTime(DateTime.Parse("2017-07-01T00:00:00", CultureInfo.InvariantCulture), timeZoneId);
        var endSearch =
            CalDateTime.FromDateTime(DateTime.Parse("2018-07-01T00:00:00", CultureInfo.InvariantCulture), timeZoneId);

        var occurrences = firstEvent.GetOccurrences(startSearch).TakeWhileBefore(endSearch).ToList();
        Assert.That(occurrences, Has.Count.EqualTo(5));
    }

    public enum RecurrenceTestExceptionStep
    {
        None,
        Construction,
        GetOccurrenceInvocation,
        Enumeration,
    }

    public class RecurrenceTestCase
    {
        public int LineNumber { get; set; }

        public string? RRule { get; set; }

        public CalDateTime? DtStart { get; set; }

        public Duration? Duration { get; internal set; }

        public CalDateTime? StartAt { get; set; }

        public IReadOnlyList<CalDateTime>? Instances { get; set; }

        public string? Exception { get; set; }

        public RecurrenceTestExceptionStep? ExceptionStep { get; set; }

        public override string ToString()
            => $"Line {LineNumber}: {DtStart}, {RRule}";
    }

    private static IEnumerable<RecurrenceTestCase> ParseTestCaseFile(string fileContent)
    {
        RecurrenceTestCase? current = null;

        var rd = new StringReader(fileContent);
        var lineNo = 0;

        for (var line = rd.ReadLine(); line != null; line = rd.ReadLine())
        {
            lineNo++;

            if (string.IsNullOrEmpty(line))
            {
                if (current != null)
                {
                    yield return current;
                    current = null;
                }

                continue;
            }

            if (line.StartsWith("#"))
                continue;

            current = current ?? new RecurrenceTestCase();

            var m = Regex.Match(line, @"^(?<h>[A-Z-]+):(?<v>.*)$");
            if (!m.Success)
                continue;

            var hdr = m.Groups["h"].Value;
            var val = m.Groups["v"].Value;

            switch (hdr)
            {
                case "RRULE":
                    current.RRule = val;
                    current.LineNumber = lineNo;
                    break;

                case "DTSTART":
                    current.DtStart = new CalDateTime(val, "UTC");
                    break;

                case "DURATION":
                    current.Duration = Duration.Parse(val);
                    break;

                case "START-AT":
                    current.StartAt = new CalDateTime(val, "UTC");
                    break;

                case "INSTANCES":
                    if (val.Trim() == "*** UNIMPLEMENTED: This feature has not been implemented")
                        current = null;
                    else
                        current.Instances = val.Split(',').Select(dt => new CalDateTime(dt, "UTC")).ToList();
                    break;

                case "EXCEPTION":
                    current.Exception = val;
                    current.ExceptionStep ??= RecurrenceTestExceptionStep.Construction;
                    break;

                case "EXCEPTION-STEP":
                    current.ExceptionStep =
                        (RecurrenceTestExceptionStep) Enum.Parse(typeof(RecurrenceTestExceptionStep), val);
                    break;
            }
        }

        if (current != null)
            yield return current;
    }

    private static IEnumerable<RecurrenceTestCase> TestLibicalTestCasesSource
        => ParseTestCaseFile(IcsFiles.LibicalIcalrecurTest);

    [TestCaseSource(nameof(TestLibicalTestCasesSource))]
    public void TestLibicalTestCases(RecurrenceTestCase testCase)
    {
        ExecuteRecurrenceTestCase(testCase);
    }

    private static IEnumerable<RecurrenceTestCase> TestFileBasedRecurrenceTestCaseSource
        => ParseTestCaseFile(IcsFiles.RecurrrenceTestCases);

    [TestCaseSource(nameof(TestFileBasedRecurrenceTestCaseSource))]
    public void TestFileBasedRecurrenceTestCase(RecurrenceTestCase testCase)
        => ExecuteRecurrenceTestCase(testCase);

    private void ExecuteRecurrenceTestCase(RecurrenceTestCase testCase, CalDateTime? deviatingDtStart = null, int instanceOffs = 0)
    {
        var cal = new Calendar();

        var evt = cal.Create<CalendarEvent>();
        evt.Summary = "Event summary";

        // Start at midnight, UTC time
        evt.Start = deviatingDtStart ?? testCase.DtStart!;
        evt.Duration = testCase.Duration;

        Type LoadType(string name) =>
            Type.GetType(name) ?? typeof(Calendar).Assembly.GetType(name) ?? throw new Exception();

        var exceptionType = (testCase.Exception == null) ? null : LoadType(testCase.Exception);
        IConstraint throwsConstraint = (exceptionType == null)
            ? Throws.InstanceOf(typeof(Exception))
            : Throws.InstanceOf(exceptionType);

        RecurrenceRule GetRule()
        {
            var rrule = new RecurrenceRule(testCase.RRule!);
            if (rrule.Count.HasValue)
                rrule.Count -= instanceOffs;

            return rrule;
        }

        if (testCase.ExceptionStep == RecurrenceTestExceptionStep.Construction)
        {
            Assert.That(() => GetRule(), throwsConstraint);
            return;
        }

        evt.RecurrenceRule = GetRule();

        // Evaluate all tests in UTC so that INSTANCES match
        // the local date and time of the expected values.
        var timeZone = CalendarTimeZoneProviders.TzdbWithAliases["UTC"];

        var startAt = testCase.StartAt?.ToZonedOrDefault(timeZone).ToInstant();

        IEnumerable<Occurrence> GetOccurrences() => evt.GetOccurrences(timeZone, startAt);

        if (testCase.ExceptionStep == RecurrenceTestExceptionStep.GetOccurrenceInvocation)
        {
            Assert.That(() => GetOccurrences(), throwsConstraint);
            return;
        }

        var occurrencesEnumerator = GetOccurrences();

        List<Occurrence> EnumerateOccurrences() => occurrencesEnumerator.ToList();

        if (testCase.ExceptionStep == RecurrenceTestExceptionStep.Enumeration)
        {
            Assert.That(() => EnumerateOccurrences().Last().End, throwsConstraint);
            return;
        }

        var occurrences = EnumerateOccurrences();
        var expectedInstances = testCase.Instances?.Skip(instanceOffs).ToList();

        if (testCase.StartAt != null)
            expectedInstances = expectedInstances?.Where(x => x.ToDateTimeUnspecified() >= testCase.StartAt.ToDateTimeUnspecified()).ToList();

        var startDates = occurrences.Select(x => x.Start).ToList();
        Assert.That(startDates, Is.EqualTo(expectedInstances?.Select(x => x.ToZonedOrDefault(timeZone)).ToList()));
    }

    private static IEnumerable<TestCaseData> GetTestFileBasedRecurrenceTestCasesWithIndividualDtStarts(RecurrenceTestCase testCase)
    {
        if (testCase.Instances is not { } instances)
            yield break;

        int i = 0;
        foreach (var instance in instances)
        {
            yield return new TestCaseData(testCase, instance, i);
            i++;
        }
    }

    private static IEnumerable<TestCaseData> TestFileBasedRecurrenceTestCaseWithIndividualDtStartTestCaseSource
        => TestFileBasedRecurrenceTestCaseSource.SelectMany(testCase => GetTestFileBasedRecurrenceTestCasesWithIndividualDtStarts(testCase));

    private static IEnumerable<TestCaseData> TestLibicalTestCasesSourceWithIndividualDtStartTestCaseSource
        => TestLibicalTestCasesSource.SelectMany(testCase => GetTestFileBasedRecurrenceTestCasesWithIndividualDtStarts(testCase));

    [TestCaseSource(nameof(TestLibicalTestCasesSourceWithIndividualDtStartTestCaseSource))]
    [TestCaseSource(nameof(TestFileBasedRecurrenceTestCaseWithIndividualDtStartTestCaseSource))]
    public void TestFileBasedRecurrenceTestCaseWithIndividualDtStart(RecurrenceTestCase testCase, CalDateTime dtStart, int instanceOffs)
        => ExecuteRecurrenceTestCase(testCase, dtStart, instanceOffs);

    [Test]
    // Reproducer from https://github.com/ical-org/ical.net/issues/629
    // Note: The original reproducer used DateTime.Parse(yyyy-MM-dd) to create a CalDateTime
    // which resolves to DateTime, with a Time part of 00:00:00.0000000.
    // It's important to always or never use the Time part in this unit test
    public void ShouldCreateARecurringYearlyEvent()
    {
        var springAdminEvent = new CalendarEvent
        {
            Start = new CalDateTime(2024, 04, 15),
            End = new CalDateTime(2024, 04, 15),
            RecurrenceRule = new(FrequencyType.Yearly, 1),
        };

        var calendar = new Calendar();
        calendar.Events.Add(springAdminEvent);
        var searchStart = new CalDateTime(2024, 04, 15);
        var searchEnd = new CalDateTime(2050, 05, 31);
        var occurrences = calendar.GetOccurrences(searchStart.ToZonedDateTime("US/Eastern")).TakeWhileBefore(searchEnd);
        Assert.That(occurrences.Count, Is.EqualTo(27));

        springAdminEvent.Start = new CalDateTime(2024, 04, 16);
        springAdminEvent.End = new CalDateTime(2024, 04, 16);
        springAdminEvent.RecurrenceRule = new(FrequencyType.Yearly, 1);

        searchStart = new CalDateTime(2024, 04, 16);
        searchEnd = new CalDateTime(2050, 05, 31);
        occurrences = calendar.GetOccurrences(searchStart.ToZonedDateTime("US/Eastern")).TakeWhileBefore(searchEnd);

        // occurrences are 26 here, omitting 4/16/2024
        Assert.That(occurrences.Count, Is.EqualTo(27));
    }

    [Test]
    public void GetOccurrenceShouldExcludeDtEndFloating()
    {
        var ical = """
                   BEGIN:VCALENDAR
                   VERSION:2.0
                   PRODID:-//github.com/ical-org/ical.net//NONSGML ical.net 5.0//EN
                   BEGIN:VEVENT
                   UID:123456
                   DTSTAMP:20240630T000000Z
                   DTSTART;VALUE=DATE:20241001
                   DTEND;VALUE=DATE:20241202
                   SUMMARY:Don't include the end date of this event
                   END:VEVENT
                   END:VCALENDAR
                   """;

        var calendar = _serializerSwitch.Deserialize<Calendar>(ical)!;
        // Set start date for occurrences to search to the end date of the event
        var occurrences = calendar.GetOccurrences(new CalDateTime(2024, 12, 2).ToZonedDateTime("US/Eastern"))
            .TakeWhileBefore(new CalDateTime(2024, 12, 3));

        Assert.That(occurrences, Is.Empty);
    }

    [Test]
    public void TestGetOccurrenceIndefinite()
    {
        var ical = """
                   BEGIN:VCALENDAR
                   VERSION:2.0
                   BEGIN:VEVENT
                   DTSTART:20241130
                   RRULE:FREQ=DAILY;BYDAY=MO,TU,WE,TH,FR,SA
                   EXRULE:FREQ=DAILY;INTERVAL=3
                   RDATE:20241201
                   EXDATE:20241202
                   END:VEVENT
                   END:VCALENDAR
                   """;

        var calendar = _serializerSwitch.Deserialize<Calendar>(ical)!;

        // Although the occurrences are unbounded, we can still call GetOccurrences without
        // specifying bounds, because the instances are only generated on enumeration.
        var occurrences = calendar.GetOccurrences(CalendarTimeZoneProviders.TzdbWithAliases[_tzid]);

        var instances = occurrences.Take(100).ToList();

        Assert.That(instances.Count(), Is.EqualTo(100));
    }

    [Test, Category("Recurrence")]
    [TestCase("UTC")]
    [TestCase("Europe/Vienna")]
    [TestCase("America/New_York")]
    public void TestDtStartTimezone(string tzId)
    {
        var icalText = """
                       BEGIN:VCALENDAR
                       BEGIN:VEVENT
                       UID:ignore
                       DTSTAMP:20180613T154237Z
                       DTSTART;TZID=Europe/Vienna:20180612T180000
                       DTEND;TZID=Europe/Vienna:20180612T181000
                       RRULE:FREQ=HOURLY
                       END:VEVENT
                       END:VCALENDAR
                       """;

        var cal = _serializerSwitch.Deserialize<Calendar>(icalText)!;
        var evt = cal.Events.First();
        var ev = new EventEvaluator(evt);

        var end = evt.DtStart!
            .ToZonedDateTime()
            .PlusMinutes(61)
            .ToInstant();

        var occurrences = ev.Evaluate(evt.DtStart!, evt.DtStart!.ToZonedDateTime(tzId), null)
            .TakeWhileBefore(end);

        var occurrencesStartTimes = occurrences.Select(x => x.Start).Take(2).ToList();

        var expectedStartTimes = new[]
        {
            new CalDateTime(2018, 06, 12, 18, 0, 0, "Europe/Vienna").ToZonedDateTime(tzId),
            new CalDateTime(2018, 06, 12, 19, 0, 0, "Europe/Vienna").ToZonedDateTime(tzId),
        };

        Assert.That(expectedStartTimes.SequenceEqual(occurrencesStartTimes), Is.True);
    }

    // Between 00:59 and 00:00 there's a gap of 1380 minutes, which is 690 increments.
    private const string TestMaxIncrementCountWithGaps = """
                                                         BEGIN:VCALENDAR
                                                         BEGIN:VEVENT
                                                         DTSTART:20250305T000000
                                                         RRULE:FREQ=MINUTELY;INTERVAL=2;BYHOUR=0;COUNT=100
                                                         END:VEVENT
                                                         END:VCALENDAR
                                                         """;

    private const string TestMaxIncrementCountWithoutGaps = """
                                                            BEGIN:VCALENDAR
                                                            BEGIN:VEVENT
                                                            DTSTART:20250305T000000
                                                            RRULE:FREQ=DAILY;INTERVAL=10;COUNT=100
                                                            END:VEVENT
                                                            END:VCALENDAR
                                                            """;

    [Test]
    [TestCase(null, TestMaxIncrementCountWithGaps, false)]
    [TestCase(0, TestMaxIncrementCountWithGaps, true)]
    [TestCase(1, TestMaxIncrementCountWithGaps, true)]
    [TestCase(689, TestMaxIncrementCountWithGaps, true)]
    [TestCase(690, TestMaxIncrementCountWithGaps, false)]
    [TestCase(0, TestMaxIncrementCountWithoutGaps, false)]
    [TestCase(1, TestMaxIncrementCountWithoutGaps, false)]
    public void TestMaxIncrementCount(int? limit, string ical, bool expectException)
    {
        var cal = _serializerSwitch.Deserialize<Calendar>(ical)!;

        var options = new EvaluationOptions
        {
            MaxUnmatchedIncrementsLimit = limit,
        };

        IResolveConstraint constraint =
            expectException
                ? Throws.Exception.TypeOf<EvaluationLimitExceededException>()
                : Throws.Nothing;

        Assert.That(() => cal.GetOccurrences(CalendarTimeZoneProviders.TzdbWithAliases[_tzid], options: options).ToList(), constraint);
    }

    [TestCase("FREQ=DAILY;INTERVAL=2;UNTIL=20250430T000000Z")]
    [TestCase("UNTIL=20250430T000000Z;FREQ=DAILY;INTERVAL=2")]
    [TestCase("INTERVAL=2;FREQ=DAILY;UNTIL=20250430T000000Z")]
    [TestCase("INTERVAL=2;UNTIL=20250430T000000Z;FREQ=DAILY")]
    public void Recurrence_RRULE_Properties_ShouldBeDeserialized_In_Any_Order(string rRule)
    {
        var recurrencePattern = RecurrenceRule.Parse(rRule);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(recurrencePattern, Is.Not.Null);
            Assert.That(recurrencePattern?.Until, Is.Not.Null);
            Assert.That(recurrencePattern?.Until,
                Is.EqualTo(new CalDateTime(2025, 4, 30, 0, 0, 0, CalDateTime.UtcTzId)));
            Assert.That(recurrencePattern?.Frequency, Is.EqualTo(FrequencyType.Daily));
            Assert.That(recurrencePattern?.Interval, Is.EqualTo(2));
        }
    }

    [Test]
    public void Recurrence_RRULE_Without_Freq_Should_Throw()
    {
        Assert.That(() => RecurrenceRule.Parse("INTERVAL=2;UNTIL=20250430T000000Z"),
            Throws.TypeOf<FormatException>());
    }

    [Test]
    public void Recurrence_RRULE_With_Freq_Undefined_Should_Throw()
    {
        Assert.That(() => RecurrenceRule.Parse("FREQ=UNDEFINED;INTERVAL=2;UNTIL=20250430T000000Z"),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Recurrence_RRULE_With_Unsupported_Part_Should_Throw()
    {
        Assert.That(() => RecurrenceRule.Parse("FREQ=DAILY;INTERVAL=2;FAILING=0"),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Preceding_Appended_and_duplicate_Semicolons_Should_Be_Ignored()
    {
        var recurrencePattern = RecurrenceRule.Parse(";FREQ=DAILY;INTERVAL=2;UNTIL=20250430T000000Z");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(recurrencePattern, Is.Not.Null);
            Assert.That(recurrencePattern?.Until,
                Is.EqualTo(new CalDateTime(2025, 4, 30, 0, 0, 0, CalDateTime.UtcTzId)));
            Assert.That(recurrencePattern?.Frequency, Is.EqualTo(FrequencyType.Daily));
            Assert.That(recurrencePattern?.Interval, Is.EqualTo(2));
        }
    }

    [Test]
    public void Disallowed_Recurrence_RangeChecks_Should_Throw()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => RecurrenceRule.Parse("FREQ=DAILY;COUNT=1;UNTIL=20250430T000000Z"),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => RecurrenceRule.Parse("FREQ=DAILY;INTERVAL=0"), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => RecurrenceRule.Parse("FREQ=DAILY;COUNT=0"), Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }

    [Test]
    public void AmbiguousLocalTime_WithShortDurationOfRecurrence()
    {
        // Short recurrence falls into an ambiguous local time
        // for the end time of the second occurrence because
        // of DST transition on 2025-10-25 03:00
        // See also: https://github.com/ical-org/ical.net/issues/737
        var ics = """
                  BEGIN:VCALENDAR
                  BEGIN:VEVENT
                  DTSTART;TZID=Europe/Vienna:20201024T023000
                  DURATION:PT45M
                  RRULE:FREQ=DAILY;UNTIL=20201025T013000Z
                  END:VEVENT
                  END:VCALENDAR
                  """;
        var cal = _serializerSwitch.Deserialize<Calendar>(ics)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["Europe/Vienna"];

        var occ = cal.GetOccurrences(tz).ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occ.Count, Is.EqualTo(2));

            Assert.That(occ[0].Start, Is.EqualTo(tz.MapLocal(new(2020, 10, 24, 2, 30)).First()));
            Assert.That(occ[0].End, Is.EqualTo(tz.MapLocal(new(2020, 10, 24, 3, 15, 0)).First()));
            Assert.That(occ[0].End - occ[0].Start, Is.EqualTo(NodaTime.Duration.FromMinutes(45)));

            Assert.That(occ[1].Start, Is.EqualTo(tz.MapLocal(new(2020, 10, 25, 2, 30, 0)).First()));
            Assert.That(occ[1].End, Is.EqualTo(tz.MapLocal(new(2020, 10, 25, 2, 15, 0)).Last()));
            Assert.That(occ[1].End - occ[1].Start, Is.EqualTo(NodaTime.Duration.FromMinutes(45)));
        }
    }

    [Test]
    [TestCase("20250101T120000", "20250101T100000", "20250103T100000")]
    [TestCase("20250102T120000", "20250103T100000", "20250104T100000")]
    // see https://github.com/ical-org/ical.net/issues/829
    public void GetOccurrences_ShouldNotIgnoreExDatesForToday(string periodStart, string expected1, string expected2)
    {
        var cal = new CalendarEvent
        {
            Start = new CalDateTime("20250101T100000"),
            End = new CalDateTime("20250101T200000"),
            RecurrenceRule = new("FREQ=DAILY"),
        };

        cal.ExceptionDates.Add(new CalDateTime("20250102"));

        var occurrences = cal.GetOccurrences(new CalDateTime(periodStart).ToZonedDateTime(_tzid))
            .Take(2)
            .Select(o => o.Start)
            .ToList();

        var expectedDates = new[]
        {
            new CalDateTime(expected1),
            new CalDateTime(expected2)
        }.Select(x => x.ToZonedDateTime(_tzid)).ToList();

        Assert.That(occurrences, Is.EqualTo(expectedDates));
    }

    [Test]
    public void GetOccurrences_WithMixedKindExDates_ShouldProperlyConsiderAll()
    {
        var cal = new CalendarEvent
        {
            Start = new CalDateTime("20250702T100000"),
            End = new CalDateTime("20250702T200000"),
            RecurrenceRule = new("FREQ=DAILY"),
        };

        // Should be considered only at the exact time
        cal.ExceptionDates.Add(new CalDateTime("20250703T000000"));

        // Should be considered all-day
        cal.ExceptionDates.Add(new CalDateTime("20250703"));

        // Should be considered only at the exact time
        cal.ExceptionDates.Add(new CalDateTime("20250703T150000"));

        var occurrences = cal.GetOccurrences(CalendarTimeZoneProviders.TzdbWithAliases[_tzid])
            .Take(2)
            .Select(o => o.Start)
            .ToList();

        var expectedDates = new[]
        {
            new CalDateTime("20250702T100000"),
            new CalDateTime("20250704T100000")
        }.Select(x => x.ToZonedDateTime(_tzid)).ToList();

        Assert.That(occurrences, Is.EqualTo(expectedDates));
    }

    [Test]
    public void GetOccurrences_WithMixedKindExDatesAndTz_ShouldProperlyConsiderAll()
    {
        var cal = _serializerSwitch.Deserialize<Calendar>("""
                                BEGIN:VCALENDAR
                                BEGIN:VEVENT
                                DTSTART:20250701T000000Z
                                DURATION:PT1H
                                RDATE;TZID=Etc/GMT+12:20250702T234500
                                RDATE;TZID=Etc/GMT-13:20250704T001500
                                RDATE:20250703T113000Z
                                EXDATE;VALUE=DATE:20250703
                                END:VEVENT
                                END:VCALENDAR
                                """)!;

        var occurrences = cal.GetOccurrences(CalendarTimeZoneProviders.TzdbWithAliases[_tzid])
            .Select(o => o.Start)
            .ToList();

        var expectedDates = new[]
        {
            new CalDateTime("20250701T000000", "UTC"),

            // All-day EXDATEs are matched against the date in the RDATE's time zone,
            // so 20250704 isn't excluded even though on Jul 3 in DTSTART's TZ.
            new CalDateTime("20250704T001500", "Etc/GMT-13"),

            // 20250703T113000 is on 20250703, so it should be removed according
            // to our implementation that considers DATE-only EXDATEs as all-day.
            // See https://github.com/ical-org/ical.net/pull/830 for more information.
            // excluded: new CalDateTime("20250703T113000", "UTC"),

            // same as above. All-day EXDATEs are matched against the date in the RDATE's time zone,
            // so 20250702 isn't excluded even though on Jul 3 in DTSTART's TZ.
            new CalDateTime("20250702T234500", "Etc/GMT+12"),
        }.Select(x => x.ToZonedDateTime(_tzid)).ToList();

        Assert.That(occurrences, Is.EqualTo(expectedDates));
    }

    [Test]
    public void GetOccurrences_WithPeriodStart_ShouldConsiderDurationCorrectly()
    {
        var cal = _serializerSwitch.Deserialize<Calendar>("""
                                BEGIN:VCALENDAR
                                BEGIN:VEVENT
                                DTSTART:20250701T000000
                                DURATION:P3D
                                RRULE:FREQ=WEEKLY
                                RDATE;VALUE=PERIOD:20250707T000000/P4D,20250709T000000/P1D
                                RDATE;VALUE=DATE:20250706T000000,20250710T000000
                                END:VEVENT
                                END:VCALENDAR
                                """)!;

        var occurrences = cal.GetOccurrences(new CalDateTime("20250710T120000").ToZonedDateTime(_tzid))
            .Select(o => o.Start)
            .Take(5)
            .ToList();

        var expectedDates = new[]
        {
            // RDATE
            "20250707T000000",
            // RRULE
            "20250708T000000",
            // RDATE
            "20250710T000000",
            // RRULE
            "20250715T000000",
            // RRULE
            "20250722T000000",
        }.Select(x => new CalDateTime(x))
        .Select(x => x.ToZonedDateTime(_tzid))
        .ToList();

        Assert.That(occurrences, Is.EqualTo(expectedDates));
    }

    [Test]
    [TestCase("20250715T120000", "UTC", "20260715T120000", "UTC")]
    [TestCase("20250715T120000", "UTC", "20260715T140000", "Etc/GMT-2")]
    [TestCase("20250715T120000", "UTC", "20260715T100000", "Etc/GMT+2")]
    [TestCase("20250715T120000", "UTC", "20260715T080000", null)]
    [TestCase("20250715T120000", null, "20260715T120000", "Etc/GMT-2")]
    [TestCase("20250715T120000", null, "20260715T120000", "Etc/GMT+2")]
    [TestCase("20250715T120000", null, "20260715T120000", "UTC")]
    [TestCase("20250715T120000", null, "20260715T120000", null)]

    [TestCase("20250715T120000", "Etc/GMT-2", "20260715", null)]
    [TestCase("20250715T120000", "Etc/GMT+2", "20260715", null)]
    [TestCase("20250715T120000", null, "20260715", null)]

    [TestCase("20250715", null, "20260715T235959", "UTC")]
    [TestCase("20250715", null, "20260715T235959", "Etc/GMT-2")]
    [TestCase("20250715", null, "20260715T235959", "Etc/GMT+2")]
    [TestCase("20250715", null, "20260715T235959", null)]

    [TestCase("20250715", null, "20260715", null)]

    public void GetOccurrences_WithPeriodStart_ShouldConsiderTzCorrectly(string dtStartStr, string? dtStartTzId,
        string periodStartStr, string? periodStartTzId)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new(FrequencyType.Yearly, 1) { Count = 3 };
        evt.Start = new CalDateTime(dtStartStr, dtStartTzId);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[periodStartTzId ?? _tzid];

        var firstFewOccurrences = cal.GetOccurrences(tz).Take(3).ToList();

        var periodStart = new CalDateTime(periodStartStr, periodStartTzId);
        var zonedStart = periodStart.ToZonedOrDefault(tz);
        Assert.That(cal.GetOccurrences(zonedStart).First(), Is.EqualTo(firstFewOccurrences[1]));

        var nextPeriodStart = periodStart.HasTime ? zonedStart.PlusSeconds(1) : zonedStart.PlusHours(24);
        Assert.That(cal.GetOccurrences(nextPeriodStart).First(), Is.EqualTo(firstFewOccurrences[2]));
    }

    [Test, Category("RECURRENCE-ID")]
    [TestCase("20251103")] // Override with same DTSTART as original event
    [TestCase("20251111")] // Override with different DTSTART than original event
    [TestCase("20280806")] // Gets sorted correctly in the middle of occurrences
    public void EventWithRecurrenceId_Should_ReplaceOriginalEvent_Occurrence(string overrideDtStart)
    {
        var dtStart = DateTime.ParseExact(overrideDtStart, "yyyyMMdd", CultureInfo.InvariantCulture);

        // Test case from https://github.com/ical-org/ical.net/issues/863 (shortened)
        var cal = _serializerSwitch.Deserialize<Calendar>(FormattableString.Invariant($"""
                                 BEGIN:VCALENDAR
                                 VERSION:2.0
                                 PRODID:-//Test//EN
                                 BEGIN:VEVENT
                                 DTSTART;VALUE=DATE:20251103
                                 DTEND;VALUE=DATE:20251124
                                 RRULE:FREQ=WEEKLY;WKST=MO;INTERVAL=48;BYDAY=MO;COUNT=4
                                 UID:test-uid@example.com
                                 SUMMARY:Master Event
                                 END:VEVENT
                                 BEGIN:VEVENT
                                 DTSTART;VALUE=DATE:{dtStart:yyyyMMdd}
                                 DTEND;VALUE=DATE:{dtStart.AddDays(23):yyyyMMdd}
                                 RECURRENCE-ID;VALUE=DATE:20251103
                                 UID:test-uid@example.com
                                 SUMMARY:Override Event
                                 END:VEVENT
                                 END:VCALENDAR
                                 """))!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];

        var occurrences = cal
            .GetOccurrences<CalendarEvent>(tz).ToList();

        var overrideOcc = occurrences.FirstOrDefault(o => o.Source.RecurrenceIdentifier?.StartTime == new CalDateTime(2025, 11, 3));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences, Has.Count.EqualTo(4));
            Assert.That(overrideOcc, Is.Not.Null);
            Assert.That(overrideOcc!.Start,
                Is.EqualTo(new CalDateTime(dtStart.Year, dtStart.Month, dtStart.Day).ToZonedOrDefault(tz)));
            Assert.That(((CalendarEvent) overrideOcc.Source).Summary, Is.EqualTo("Override Event"));
            if (overrideOcc.Start.Year == 2028) Assert.That(occurrences.IndexOf(overrideOcc), Is.EqualTo(2));
        }
    }

    [Test, Category("RECURRENCE-ID")]
    public void EventWithRecurrenceId_LatestInOrderOverride_ShouldBeTaken()
    {
        // The last override in sequence for the same RECURRENCE-ID
        // within the calendar should be used as the effective occurrence.
        // (No SEQUENCE property is set)
        var cal = _serializerSwitch.Deserialize<Calendar>("""
                                BEGIN:VCALENDAR
                                VERSION:2.0
                                PRODID:-//Test//EN
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251103
                                DTEND;VALUE=DATE:20251124
                                RRULE:FREQ=WEEKLY;WKST=MO;INTERVAL=48;BYDAY=MO;COUNT=4
                                UID:test-uid@example.com
                                SUMMARY:Master Event
                                END:VEVENT
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251104
                                DTEND;VALUE=DATE:20251125
                                RECURRENCE-ID;VALUE=DATE:20251103
                                UID:test-uid@example.com
                                SUMMARY:Override Event 1
                                END:VEVENT
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251105
                                DTEND;VALUE=DATE:20251126
                                RECURRENCE-ID;VALUE=DATE:20251103
                                UID:test-uid@example.com
                                SUMMARY:Override Event 2
                                END:VEVENT
                                END:VCALENDAR
                                """)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];

        var occurrences = cal
            .GetOccurrences<CalendarEvent>(tz).ToList();

        var overrideOcc = occurrences.FirstOrDefault(o => o.Source.RecurrenceIdentifier?.StartTime == new CalDateTime(2025, 11, 3));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences, Has.Count.EqualTo(4));
            Assert.That(overrideOcc, Is.Not.Null);
            Assert.That(overrideOcc!.Start,
                Is.EqualTo(new CalDateTime(2025, 11, 5).ToZonedOrDefault(tz)));
            // The last override in the calendar is taken
            Assert.That(((CalendarEvent) overrideOcc.Source).Summary, Is.EqualTo("Override Event 2"));
        }
    }

    [Test, Category("RECURRENCE-ID")]
    public void EventWithRecurrenceId_LatestSequence_ShouldBeTaken()
    {
        // The override with the highest SEQUENCE for the same RECURRENCE-ID
        // within the calendar should be used as the effective occurrence.
        // (SEQUENCE property is set)
        var cal = _serializerSwitch.Deserialize<Calendar>("""
                                BEGIN:VCALENDAR
                                VERSION:2.0
                                PRODID:-//Test//EN
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251103
                                DTEND;VALUE=DATE:20251124
                                RRULE:FREQ=WEEKLY;WKST=MO;INTERVAL=48;BYDAY=MO;COUNT=4
                                UID:test-uid@example.com
                                SUMMARY:Master Event
                                END:VEVENT
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251104
                                DTEND;VALUE=DATE:20251125
                                RECURRENCE-ID;VALUE=DATE:20251103
                                UID:test-uid@example.com
                                SUMMARY:Override Event 2
                                SEQUENCE:2
                                END:VEVENT
                                BEGIN:VEVENT
                                DTSTART;VALUE=DATE:20251105
                                DTEND;VALUE=DATE:20251126
                                RECURRENCE-ID;VALUE=DATE:20251103
                                UID:test-uid@example.com
                                SUMMARY:Override Event 1
                                SEQUENCE:1
                                END:VEVENT
                                END:VCALENDAR
                                """)!;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];

        var occurrences = cal
            .GetOccurrences<CalendarEvent>(tz).ToList();

        var overrideOcc = occurrences.FirstOrDefault(o => o.Source.RecurrenceIdentifier?.StartTime == new CalDateTime(2025, 11, 3));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences, Has.Count.EqualTo(4));
            Assert.That(overrideOcc, Is.Not.Null);
            Assert.That(overrideOcc!.Start,
                Is.EqualTo(new CalDateTime(2025, 11, 4).ToZonedOrDefault(tz)));
            // The override with the highest SEQUENCE is taken, even if it comes earlier in the calendar
            Assert.That(((CalendarEvent) overrideOcc.Source).Summary, Is.EqualTo("Override Event 2"));
        }
    }

    [Test]
    public void SkippedOccurrenceOnWeeklyRule() // Test moved from former GetOccurrencesTests
    {
        const int evaluationsCount = 1000;
        var eventStart = CalDateTime.FromDateTime(new DateTime(2016, 1, 1, 10, 0, 0, DateTimeKind.Utc));
        var eventEnd = CalDateTime.FromDateTime(new DateTime(2016, 1, 1, 11, 0, 0, DateTimeKind.Utc));
        var vEvent = new CalendarEvent
        {
            DtStart = eventStart,
            DtEnd = eventEnd,
            RecurrenceRule = new(FrequencyType.Weekly)
            {
                ByDay = [new WeekDay(DayOfWeek.Friday)]
            }
        };

        var calendar = new Calendar();
        calendar.Events.Add(vEvent);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["UTC"];

        var intervalStart = eventStart.ToZonedOrDefault(tz);
        var intervalEnd = intervalStart.LocalDateTime
            .PlusDays(7 * evaluationsCount)
            .InZoneLeniently(tz)
            .ToInstant();

        var occurrences = RecurrenceUtil.GetOccurrences(
                recurrable: vEvent,
                periodStart: intervalStart)
            .TakeWhileBefore(intervalEnd);
        var occurrenceSet = occurrences.Select(o => o.Start).ToHashSet();

        Assert.That(occurrenceSet, Has.Count.EqualTo(evaluationsCount));

        for (var currentOccurrence = intervalStart;
             currentOccurrence.ToInstant() < intervalEnd;
             currentOccurrence = currentOccurrence.LocalDateTime.PlusDays(7).InZoneLeniently(tz))
        {
            var contains = occurrenceSet.Contains(currentOccurrence);
            Assert.That(contains, Is.True,
                $"Collection does not contain {currentOccurrence}, but it is a {currentOccurrence.DayOfWeek}");
        }
    }

    [Test]
    public void GetOccurrences_ShouldReturnCorrectStartAndEndTimes()
    {
        var firstStart = CalDateTime.FromDateTime(DateTime.Parse("2016-01-01", CultureInfo.InvariantCulture));
        var firstEnd = CalDateTime.FromDateTime(DateTime.Parse("2016-01-05", CultureInfo.InvariantCulture));
        var vEvent = new CalendarEvent { DtStart = firstStart, DtEnd = firstEnd, };

        var secondStart = CalDateTime.FromDateTime(DateTime.Parse("2016-03-01", CultureInfo.InvariantCulture));
        var secondEnd = CalDateTime.FromDateTime(DateTime.Parse("2016-03-05", CultureInfo.InvariantCulture));
        var vEvent2 = new CalendarEvent { DtStart = secondStart, DtEnd = secondEnd, };

        var calendar = new Calendar();
        calendar.Events.Add(vEvent);
        calendar.Events.Add(vEvent2);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];

        var searchStart = new CalDateTime(2015, 12, 29).ToZonedOrDefault(tz);
        var searchEnd = new CalDateTime(2017, 02, 10).ToZonedOrDefault(tz).ToInstant();
        var occurrences = calendar.GetOccurrences(searchStart).TakeWhileBefore(searchEnd).ToList();

        var firstOccurrence = occurrences.First();
        var firstStartCopy = firstStart.ToZonedOrDefault(tz);
        var firstEndCopy = firstEnd.ToZonedOrDefault(tz);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstOccurrence.Start, Is.EqualTo(firstStartCopy));
            Assert.That(firstOccurrence.End, Is.EqualTo(firstEndCopy));
        }

        var secondOccurrence = occurrences.Last();
        var secondStartCopy = secondStart.ToZonedOrDefault(tz);
        var secondEndCopy = secondEnd.ToZonedOrDefault(tz);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondOccurrence.Start, Is.EqualTo(secondStartCopy));
            Assert.That(secondOccurrence.End, Is.EqualTo(secondEndCopy));
        }
    }

    [Test]
    public void GetOccurrencesWithRecurrenceIdShouldEnumerate()
    {
        const string ical = """
                            BEGIN:VCALENDAR
                            PRODID:-//github.com/rianjs/ical.net//NONSGML ical.net 2.2//EN
                            VERSION:2.0
                            BEGIN:VTIMEZONE
                            TZID:W. Europe Standard Time
                            BEGIN:STANDARD
                            DTSTART:16010101T030000
                            RRULE:FREQ=YEARLY;BYDAY=SU;BYMONTH=10;BYSETPOS=-1
                            TZNAME:Mitteleuropäische Zeit
                            TZOFFSETFROM:+0200
                            TZOFFSETTO:+0100
                            END:STANDARD
                            BEGIN:DAYLIGHT
                            DTSTART:00010101T020000
                            RRULE:FREQ=YEARLY;BYDAY=SU;BYMONTH=3;BYSETPOS=-1
                            TZNAME:Mitteleuropäische Sommerzeit
                            TZOFFSETFROM:+0100
                            TZOFFSETTO:+0200
                            END:DAYLIGHT
                            END:VTIMEZONE
                            BEGIN:VEVENT
                            BACKGROUND:BUSY
                            DESCRIPTION:Backup Daten
                            DTSTART;TZID=W. Europe Standard Time:20150305T000100
                            DTEND;TZID=W. Europe Standard Time:20150305T043000
                            DTSTAMP:20161122T120652Z
                            RESOURCES:server
                            RRULE:FREQ=WEEKLY;BYDAY=MO;BYHOUR=0,12
                            SUMMARY:Server
                            UID:a30ed847-8000-4c53-9e58-99c8f9cf7c4b
                            X-LIGHTSOUT-ACTION:START=WakeUp\;END=Reboot\,Force
                            X-LIGHTSOUT-MODE:TimeSpan
                            X-MICROSOFT-CDO-BUSYSTATUS:BUSY
                            END:VEVENT
                            BEGIN:VEVENT
                            BACKGROUND:BUSY
                            DESCRIPTION:Backup Daten
                            DTSTART;TZID=W. Europe Standard Time:20161128T043000
                            DTEND;TZID=W. Europe Standard Time:20161128T150100
                            DTSTAMP:20161122T120652Z
                            RECURRENCE-ID:20161128T000100
                            RESOURCES:server
                            SEQUENCE:0
                            SUMMARY:Server
                            UID:a30ed847-8000-4c53-9e58-99c8f9cf7c4b
                            X-LIGHTSOUT-ACTION:START=WakeUp\;END=Reboot\,Force
                            X-LIGHTSOUT-MODE:TimeSpan
                            X-MICROSOFT-CDO-BUSYSTATUS:BUSY
                            END:VEVENT
                            END:VCALENDAR
                            """;


        var collection = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var tz = collection.TimeZoneProvider["W. Europe Standard Time"];
        var startCheck = new LocalDate(2016, 11, 11).AtStartOfDayInZone(tz);
        var occurrences = collection.GetOccurrences<CalendarEvent>(startCheck)
            .TakeWhileBefore(startCheck.LocalDateTime.PlusMonths(1).InZoneLeniently(tz).ToInstant()).ToList();

        var expectedStartDates = new List<CalDateTime>
        {
            new("20161114T000100", "W. Europe Standard Time"),
            new("20161114T120100", "W. Europe Standard Time"),
            new("20161121T000100", "W. Europe Standard Time"),
            new("20161121T120100", "W. Europe Standard Time"),
            new("20161128T043000", "W. Europe Standard Time"), // The replaced entry
            new("20161128T120100", "W. Europe Standard Time"),
            new("20161205T000100", "W. Europe Standard Time"),
            new("20161205T120100", "W. Europe Standard Time")
        }.Select(x => x.ToZonedDateTime(collection.TimeZoneProvider)).ToList();

        // Specify end time that is between the original occurrence at 20161128T0001 and the overridden one at 20161128T0030.
        // The overridden one shouldn't be returned, because it was replaced and the other one is in the future.
        var occurrences2 = collection.GetOccurrences<CalendarEvent>(startCheck)
            .TakeWhileBefore(tz.AtStrictly(new(2016, 11, 28, 0, 20)).ToInstant())
            .ToList();

        using (Assert.EnterMultipleScope())
        {
            // endTime = 20161211T000000
            Assert.That(occurrences.Select(x => x.Start), Is.EqualTo(expectedStartDates));

            // endTime = 20161128T002000
            Assert.That(occurrences2.Select(x => x.Start), Is.EqualTo(expectedStartDates.Take(4)));
        }
    }

    [Test]
    public void GetOccurrencesWithRecurrenceId_DateOnly_ShouldEnumerate()
    {
        const string ical = """
                            BEGIN:VCALENDAR
                            PRODID:-//github.com/ical-org/ical.net//NONSGML ical.net 5.0//EN
                            VERSION:2.0
                            BEGIN:VEVENT
                            UID:789012
                            DTSTART;VALUE=DATE:20231001
                            DTEND;VALUE=DATE:20231002
                            RRULE:FREQ=MONTHLY;BYMONTHDAY=1
                            SUMMARY:Monthly Report Due
                            END:VEVENT
                            BEGIN:VEVENT
                            UID:789012
                            RECURRENCE-ID;VALUE=DATE:20231101
                            DTSTART;VALUE=DATE:20231115
                            DTEND;VALUE=DATE:20231116
                            SUMMARY:Monthly Report Due (Rescheduled)
                            END:VEVENT
                            END:VCALENDAR
                            """;

        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];

        var collection = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var startCheck = new CalDateTime(2023, 10, 1).ToZonedOrDefault(tz);
        var occurrences = collection.GetOccurrences<CalendarEvent>(startCheck)
            .TakeWhileBefore(startCheck.LocalDateTime.PlusMonths(1).InZoneLeniently(tz).ToInstant())
            .ToList();

        var occurrences2 = collection.GetOccurrences<CalendarEvent>(startCheck)
            .TakeWhileBefore(new CalDateTime(2023, 12, 31).ToZonedOrDefault(tz).ToInstant())
            .ToList();

        var expectedStartDates = new List<CalDateTime>
        {
            new(2023, 10, 1),
            new(2023, 11, 15), // the replaced occurrence
            new(2023, 12, 1)
        }.Select(x => x.ToZonedOrDefault(tz)).ToList();

        using (Assert.EnterMultipleScope())
        {
            // For endTime=20231002
            Assert.That(occurrences.Select(x => x.Start), Is.EqualTo(expectedStartDates.Take(1)));

            // For endTime=20231231
            Assert.That(occurrences2.Select(x => x.Start), Is.EqualTo(expectedStartDates.Take(3)));
        }
    }

    [Test]
    public void CalendarCollection_GetOccurrences_ShouldEnumerateAndMerge()
    {
        var tz = CalendarTimeZoneProviders.TzdbWithAliases[_tzid];
        var cal1 = new Calendar();
        cal1.Events.Add(
            new CalendarEvent { DtStart = new CalDateTime(2025, 1, 1), DtEnd = new CalDateTime(2025, 1, 2) });

        var cal2 = new Calendar();
        cal2.Events.Add(
            new CalendarEvent { DtStart = new CalDateTime(2025, 2, 1), DtEnd = new CalDateTime(2025, 2, 2) });

        var collection = new CalendarCollection { cal1, cal2 };

        // Runs OrderedMergeMany
        var occurrences = collection.GetOccurrences(tz).ToList();
        Assert.That(occurrences.Count, Is.EqualTo(2));

        // Generic overload
        var occurrencesTyped = collection.GetOccurrences<CalendarEvent>(tz).ToList();
        Assert.That(occurrencesTyped.Count, Is.EqualTo(2));
    }

    [Test]
    public void GetOccurrences_ShouldPreserveDuplicatesAcrossComponents()
    {
        // Two distinct events (different UIDs) with identical start times.
        // Duplicates are preserved across components because Occurrence equality
        // includes the Source (component), not just the Period/StartTime.
        var ical = """
                   BEGIN:VCALENDAR
                   VERSION:2.0
                   BEGIN:VEVENT
                   UID:a
                   DTSTART:20250101T100000Z
                   DURATION:PT1H
                   RRULE:FREQ=DAILY;COUNT=3
                   END:VEVENT
                   BEGIN:VEVENT
                   UID:b
                   DTSTART:20250101T100000Z
                   DURATION:PT1H
                   RRULE:FREQ=DAILY;COUNT=3
                   END:VEVENT
                   END:VCALENDAR
                   """;

        var cal = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var from = new CalDateTime(2025, 01, 01, 0, 0, 0, CalDateTime.UtcTzId).ToZonedDateTime();
        var to = new CalDateTime(2025, 01, 04, 0, 0, 0, CalDateTime.UtcTzId).ToZonedDateTime().ToInstant();

        var occurrences = cal.GetOccurrences(from).TakeWhileBefore(to).ToList();

        // Merged order for equal StartTime is stable: A(day1), B(day1), A(day2), B(day2), A(day3), B(day3)
        var expected = new[]
        {
            new CalDateTime(2025, 01, 01, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 01, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 02, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 02, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 03, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 03, 10, 0, 0, CalDateTime.UtcTzId),
        }.Select(x => x.ToZonedDateTime()).ToList();

        Assert.That(occurrences.Select(o => o.Start).ToArray(), Is.EqualTo(expected));
    }

    [Test, Category("RECURRENCE-ID")]
    public void GetOccurrences_WithMultipleOverridesForSameRecurrenceId_ShouldUseLatest_And_FilterOthers()
    {
        var ical = """
                   BEGIN:VCALENDAR
                   VERSION:2.0
                   BEGIN:VEVENT
                   UID:uid-1
                   DTSTART:20250101T100000Z
                   DURATION:PT1H
                   RRULE:FREQ=DAILY;COUNT=3
                   SUMMARY:Master
                   END:VEVENT
                   BEGIN:VEVENT
                   UID:uid-1
                   RECURRENCE-ID:20250102T100000Z
                   DTSTART:20250102T110000Z
                   DURATION:PT1H
                   SUMMARY:Override older
                   END:VEVENT
                   BEGIN:VEVENT
                   UID:uid-1
                   RECURRENCE-ID:20250102T100000Z
                   DTSTART:20250102T120000Z
                   DURATION:PT1H
                   SUMMARY:Override newer
                   END:VEVENT
                   END:VCALENDAR
                   """;

        var cal = _serializerSwitch.Deserialize<Calendar>(ical)!;
        var from = new CalDateTime(2025, 01, 01, 0, 0, 0, CalDateTime.UtcTzId).ToZonedDateTime();
        var to = new CalDateTime(2025, 01, 04, 0, 0, 0, CalDateTime.UtcTzId).ToZonedDateTime().ToInstant();

        var occurrences = cal.GetOccurrences(from).TakeWhileBefore(to).ToList();

        // Expected: day 1 (base), day 2 (latest override at 12:00), day 3 (base)
        var expected = new[]
        {
            new CalDateTime(2025, 01, 01, 10, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 02, 12, 0, 0, CalDateTime.UtcTzId),
            new CalDateTime(2025, 01, 03, 10, 0, 0, CalDateTime.UtcTzId),
        }.Select(x => x.ToZonedDateTime()).ToList();

        Assert.That(occurrences.Select(o => o.Start).ToArray(), Is.EqualTo(expected));
    }

    [Test, Category("RECURRENCE-ID")]
    public void GetOccurrences_FloatingRecurrenceId_UsesEvaluationTimeZone()
    {
        var ical = """
                   BEGIN:VCALENDAR
                   VERSION:2.0
                   BEGIN:VEVENT
                   UID:uid-1
                   DTSTART;TZID=America/New_York:20250101T080000
                   DURATION:PT1H
                   RRULE:FREQ=HOURLY;COUNT=3
                   SUMMARY:Master
                   END:VEVENT
                   BEGIN:VEVENT
                   UID:uid-1
                   RECURRENCE-ID:20250101T090000
                   DTSTART:20250101T093000
                   DURATION:PT30M
                   SUMMARY:Override
                   END:VEVENT
                   END:VCALENDAR
                   """;

        var cal = _serializerSwitch.Deserialize<Calendar>(ical)!;

        var tz = cal.TimeZoneProvider["America/New_York"];

        var from = new LocalDateTime(2025, 01, 01, 0, 0).InZoneStrictly(tz);
        var to = new LocalDateTime(2025, 01, 02, 0, 0).InZoneStrictly(tz).ToInstant();

        var a = cal.GetOccurrences(from).TakeWhileBefore(to).Select(x => x.Start).ToArray();

        // 9AM is pushed to 9:30AM
        var expected = new[]
        {
            new LocalTime(8, 0, 0),
            new LocalTime(9, 30, 0),
            new LocalTime(10, 0, 0),
        }.Select(x => new LocalDate(2025, 1, 1).At(x).InZoneStrictly(tz)).ToArray();

        Assert.That(a, Is.EqualTo(expected));

        // Evaluate again for another time zone that is 1 hour behind
        tz = cal.TimeZoneProvider["America/Chicago"];

        from = new LocalDateTime(2025, 01, 01, 0, 0).InZoneStrictly(tz);
        to = new LocalDateTime(2025, 01, 02, 0, 0).InZoneStrictly(tz).ToInstant();

        var b = cal.GetOccurrences(from).TakeWhileBefore(to).Select(x => x.Start).ToArray();

        // 9AM is pushed to 9:30AM
        expected = new[]
        {
            new LocalTime(7, 0, 0),
            new LocalTime(8, 0, 0),
            new LocalTime(9, 30, 0),
        }.Select(x => new LocalDate(2025, 1, 1).At(x).InZoneStrictly(tz)).ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(b, Is.EqualTo(expected));

            // Points to the same instant
            Assert.That(a[0].ToInstant(), Is.EqualTo(b[0].ToInstant()));

            // Not equal because a[1] was replaced
            Assert.That(a[1].ToInstant(), Is.Not.EqualTo(b[1].ToInstant()));

            // Not equal because b[2] was replaced
            Assert.That(a[2].ToInstant(), Is.Not.EqualTo(b[2].ToInstant()));

            // Both replacements are not equal because they replaced different occurrences
            Assert.That(a[1].ToInstant(), Is.Not.EqualTo(b[2].ToInstant()));
        }
    }

    [TestCase("20251102T040000", "UTC", "FREQ=HOURLY")]
    [TestCase("20251102", "America/New_York", "FREQ=HOURLY")]
    [TestCase("20251102", null, "FREQ=HOURLY")]
    public void GetOccurrences_BackwardsDaylightSaving_25Hours(string start, string? tzId, string rrule)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new(rrule);
        evt.Start = new(start, tzId);
        evt.Duration = Duration.FromHours(1);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz.AtStartOfDay(new LocalDate(2025, 11, 2)))
            .TakeWhileBefore(tz.AtStartOfDay(new LocalDate(2025, 11, 3)).ToInstant())
            .Select(x => x.Start)
            .ToList();

        var expectedStart = tz.AtStartOfDay(new LocalDate(2025, 11, 2));
        var expected = new List<ZonedDateTime>();
        do { expected.Add(expectedStart); }
        while ((expectedStart = expectedStart.PlusHours(1)).Day == 2);

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("20251102T041500", "UTC")]
    [TestCase("20251102T001500", "America/New_York")]
    [TestCase("20251102T001500", null)]
    public void GetOccurrences_BackwardsDaylightSaving_25Hours_Shifted(string start, string? tzId)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MINUTELY;INTERVAL=10");
        evt.Start = new(start, tzId);
        evt.Duration = Duration.FromMinutes(10);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15)))
            .TakeWhileBefore(tz.AtStartOfDay(new LocalDate(2025, 11, 3)).ToInstant())
            .Select(x => x.Period)
            .ToList();

        var expectedStart = tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15));
        var expected = new List<(ZonedDateTime, ZonedDateTime)>();
        do { expected.Add((expectedStart, expectedStart.PlusMinutes(10))); }
        while ((expectedStart = expectedStart.PlusMinutes(10)).Day == 2);

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("20251102T041500", "UTC")]
    [TestCase("20251102T001500", "America/New_York")]
    [TestCase("20251102T001500", null)]
    public void GetOccurrences_BackwardsDaylightSaving_25Hours_NoDuration(string start, string? tzId)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MINUTELY;INTERVAL=10");
        evt.Start = new(start, tzId);
        evt.End = evt.Start;

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15)))
            .TakeWhileBefore(tz.AtStartOfDay(new LocalDate(2025, 11, 3)).ToInstant())
            .Select(x => x.Period)
            .ToList();

        var expectedStart = tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15));
        var expected = new List<(ZonedDateTime, ZonedDateTime)>();
        do { expected.Add((expectedStart, expectedStart)); }
        while ((expectedStart = expectedStart.PlusMinutes(10)).Day == 2);

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("20251102T041500", "UTC")]
    [TestCase("20251102T001500", "America/New_York")]
    [TestCase("20251102T001500", null)]
    public void GetOccurrences_BackwardsDaylightSaving_SpanFirstHour(string start, string? tzId)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MINUTELY;INTERVAL=10");
        evt.Start = new(start, tzId);
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15)))
            .TakeWhileBefore(tz.AtStartOfDay(new LocalDate(2025, 11, 3)).ToInstant())
            .Select(x => x.Period)
            .ToList();

        var expectedStart = tz.AtStrictly(new LocalDateTime(2025, 11, 2, 0, 15));
        var expected = new List<(ZonedDateTime, ZonedDateTime)>();
        do { expected.Add((expectedStart, expectedStart.PlusMinutes(90))); }
        while ((expectedStart = expectedStart.PlusMinutes(10)).Day == 2);

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void YearlyByMonthByDay_AroundForwardDaylightSaving_ShiftsHourOnlyOnTransitionDay()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=YEARLY;BYMONTH=3;BYDAY=2SA,2SU;COUNT=4");
        evt.Start = new("20250308T020000", "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = cal.TimeZoneProvider["America/New_York"];
        var result = cal.GetOccurrences(evt.Start.ToZonedDateTime(cal.TimeZoneProvider))
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 3, 8, 2, 0),
            // Hour is 3AM because 2AM does not exist
            new(2025, 3, 9, 3, 0),
            new(2026, 3, 8, 3, 0),
            // Hour is still 2AM after transition
            new(2026, 3, 14, 2, 0),
        }.Select(x => x.InZoneStrictly(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Monthly_OnForwardDaylightSaving_ShiftsHourOnlyOnTransitionDay()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MONTHLY;BYDAY=2SU;COUNT=4");
        evt.Start = new("20250112T020000", "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = cal.TimeZoneProvider["America/New_York"];
        var result = cal.GetOccurrences(evt.Start.ToZonedDateTime(cal.TimeZoneProvider))
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 1, 12, 2, 0),
            new(2025, 2, 9, 2, 0),
            // Hour is 3AM because 2AM does not exist
            new(2025, 3, 9, 3, 0),
            // Hour is still 2AM after transition
            new(2025, 4, 13, 2, 0),
        }.Select(x => x.InZoneStrictly(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    [TestCase("FREQ=DAILY;COUNT=3", "20250308T020000", "20250309T030000", "20250310T020000")]
    [TestCase("FREQ=WEEKLY;COUNT=3", "20250302T020000", "20250309T030000", "20250316T020000")]
    [TestCase("FREQ=MONTHLY;COUNT=3", "20250209T020000", "20250309T030000", "20250409T020000")]
    [TestCase("FREQ=YEARLY;COUNT=3", "20240309T020000", "20250309T030000", "20260309T020000")]
    [TestCase("FREQ=MONTHLY;BYMONTHDAY=9,10;COUNT=4",
        "20250209T020000", "20250210T020000", "20250309T030000", "20250310T020000")]
    [TestCase("FREQ=YEARLY;BYMONTH=3,4;COUNT=4",
        "20240309T020000", "20240409T020000", "20250309T030000", "20250409T020000")]
    [TestCase("FREQ=YEARLY;BYYEARDAY=69,70,71;COUNT=5",
        "20240309T020000", "20240310T030000", "20240311T020000", "20250310T020000", "20250311T020000")]
    [TestCase("FREQ=YEARLY;BYWEEKNO=10,11;COUNT=4",
        "20240309T020000", "20240316T020000", "20250308T020000", "20250315T020000")]
    [TestCase("FREQ=YEARLY;BYWEEKNO=10,11;BYYEARDAY=66,75;COUNT=2", "20250316T020000", "20260307T020000")]
    [TestCase("FREQ=YEARLY;BYWEEKNO=10,11;BYMONTHDAY=7,16;COUNT=2", "20250316T020000", "20260307T020000")]
    public void AroundForwardDaylightSaving_ShiftsHourOnlyOnTransitionDay(string rrule, params string[] expectedStarts)
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new(rrule);
        evt.Start = new(expectedStarts[0], "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = cal.TimeZoneProvider["America/New_York"];
        var result = cal.GetOccurrences(evt.Start.ToZonedDateTime(cal.TimeZoneProvider))
            .Select(x => x.Start)
            .ToList();

        // Hour is 3AM on the transition days (10 March 2024, 9 March 2025)
        // because 2AM does not exist, and still 2AM on all other days, even
        // when the transition day starts the interval (8 March 2026)
        var expected = expectedStarts
            .Select(x => new CalDateTime(x).ToLocalDateTime().InZoneStrictly(tz))
            .ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    [TestCase("FREQ=DAILY;COUNT=3", "20250309T033000", "20250310T023000", "20250311T023000")]
    [TestCase("FREQ=WEEKLY;COUNT=3", "20250309T033000", "20250316T023000", "20250323T023000")]
    [TestCase("FREQ=MONTHLY;COUNT=3", "20250309T033000", "20250409T023000", "20250509T023000")]
    [TestCase("FREQ=YEARLY;COUNT=3", "20250309T033000", "20260309T023000", "20270309T023000")]
    [TestCase("FREQ=WEEKLY;BYDAY=SU,MO;COUNT=3", "20250309T033000", "20250310T023000", "20250316T023000")]
    public void DtStartInForwardDaylightSavingGap_KeepsTimeOfDayAfterTransitionDay(string rrule, params string[] expectedStarts)
    {
        var evt = new CalendarEvent
        {
            RecurrenceRule = new(rrule),
            Start = new CalDateTime(2025, 3, 9, 2, 30, 0, "America/New_York"),
            Duration = Duration.FromMinutes(90),
        };

        var tz = DateTimeZoneProviders.Tzdb["America/New_York"];
        var result = evt.GetOccurrences(tz)
            .Select(x => x.Start)
            .ToList();

        var expected = expectedStarts
            .Select(x => new CalDateTime(x).ToLocalDateTime().InZoneStrictly(tz))
            .ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    [TestCase("FREQ=DAILY", "20250320T023000")]
    [TestCase("FREQ=WEEKLY", "20250323T023000")]
    [TestCase("FREQ=MONTHLY", "20250409T023000")]
    [TestCase("FREQ=YEARLY", "20260309T023000")]
    public void DtStartInForwardDaylightSavingGap_KeepsTimeOfDayWhenStartingLater(string rrule, string expectedStart)
    {
        var evt = new CalendarEvent
        {
            RecurrenceRule = new(rrule),
            Start = new CalDateTime(2025, 3, 9, 2, 30, 0, "America/New_York"),
            Duration = Duration.FromMinutes(90),
        };

        var tz = DateTimeZoneProviders.Tzdb["America/New_York"];
        var result = evt.GetOccurrences(tz, Instant.FromUtc(2025, 3, 20, 0, 0)).First().Start;

        Assert.That(result, Is.EqualTo(new CalDateTime(expectedStart).ToLocalDateTime().InZoneStrictly(tz)));
    }

    [Test]
    public void MonthlyUtcEvent_OnForwardDaylightSaving_HourShiftsAfterTransition()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MONTHLY;BYDAY=2SU;COUNT=4");
        evt.Start = new("20250112T070000", "UTC");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz, evt.Start.ToZonedDateTime().ToInstant())
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 1, 12, 2, 0),
            new(2025, 2, 9, 2, 0),
            // Hour shifts to 3AM because the event was evaluated in UTC
            // so the hour is held to 7AM UTC always.
            new(2025, 3, 9, 3, 0),
            new(2025, 4, 13, 3, 0),
        }.Select(x => x.InZoneStrictly(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void MonthlyByDayByHour_AroundForwardDaylightSaving_CountIsCorrect()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MONTHLY;BYDAY=2SU;BYHOUR=1,2,3;COUNT=5");
        evt.Start = new("20250309T010000", "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz, evt.Start.ToZonedDateTime().ToInstant())
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 3, 9, 1, 0),
            // 2AM is skipped
            new(2025, 3, 9, 3, 0),
            new(2025, 4, 13, 1, 0),
            new(2025, 4, 13, 2, 0),
            new(2025, 4, 13, 3, 0),
        }.Select(x => x.InZoneStrictly(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void MonthlyByDayByHourByMinute_AroundForwardDaylightSaving_CountIsCorrect()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MONTHLY;BYDAY=2SU;BYHOUR=1,2,3;BYMINUTE=0,3;COUNT=10");
        evt.Start = new("20250309T010000", "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz, evt.Start.ToZonedDateTime().ToInstant())
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 3, 9, 1, 0),
            new(2025, 3, 9, 1, 3),
            // 2AM is skipped
            new(2025, 3, 9, 3, 0),
            new(2025, 3, 9, 3, 3),
            new(2025, 4, 13, 1, 0),
            new(2025, 4, 13, 1, 3),
            new(2025, 4, 13, 2, 0),
            new(2025, 4, 13, 2, 3),
            new(2025, 4, 13, 3, 0),
            new(2025, 4, 13, 3, 3),
        }.Select(x => x.InZoneStrictly(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void MonthlyByDayByHour_AroundBackwardDaylightSaving_CountIsCorrect()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=MONTHLY;BYDAY=1SU;BYHOUR=1,2,3;COUNT=6");
        evt.Start = new("20251102T010000", "America/New_York");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var result = cal.GetOccurrences(tz, evt.Start.ToZonedDateTime().ToInstant())
            .Select(x => x.Start)
            .ToList();

        var expected = new List<LocalDateTime>
        {
            new(2025, 11, 2, 1, 0),
            new(2025, 11, 2, 2, 0),
            new(2025, 11, 2, 3, 0),
            new(2025, 12, 7, 1, 0),
            new(2025, 12, 7, 2, 0),
            new(2025, 12, 7, 3, 0),
        }.Select(x => x.InZoneLeniently(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Hourly_BackwardDaylightSaving_CountIsCorrect()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=HOURLY;COUNT=6");
        evt.Start = new("20251102T000000", "America/New_York");
        evt.Duration = Duration.FromMinutes(1);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var start = new LocalDate(2025, 11, 2)
            .AtStartOfDayInZone(tz);

        var result = cal.GetOccurrences(start)
            .Select(x => x.Start)
            .ToList();

        var expected = new List<OffsetDateTime>
        {
            new(new(2025, 11, 2, 0, 0), tz.MaxOffset),
            new(new(2025, 11, 2, 1, 0), tz.MaxOffset),
            new(new(2025, 11, 2, 1, 0), tz.MinOffset),
            new(new(2025, 11, 2, 2, 0), tz.MinOffset),
            new(new(2025, 11, 2, 3, 0), tz.MinOffset),
            new(new(2025, 11, 2, 4, 0), tz.MinOffset),
        }.Select(x => x.InZone(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Hourly_BackwardDaylightSaving_StartAtTransition_CountIsCorrect()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=HOURLY;COUNT=6");
        evt.Start = new("20251102T000000", "America/New_York");
        evt.Duration = Duration.FromMinutes(1);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var start = new OffsetDateTime(new(2025, 11, 2, 1, 0), tz.MinOffset)
            .InZone(tz);

        var result = cal.GetOccurrences(start)
            .Select(x => x.Start)
            .ToList();

        var expected = new List<OffsetDateTime>
        {
            //new(new(2025, 11, 2, 0, 0), tz.MaxOffset),
            //new(new(2025, 11, 2, 1, 0), tz.MaxOffset),
            new(new(2025, 11, 2, 1, 0), tz.MinOffset),
            new(new(2025, 11, 2, 2, 0), tz.MinOffset),
            new(new(2025, 11, 2, 3, 0), tz.MinOffset),
            new(new(2025, 11, 2, 4, 0), tz.MinOffset),
        }.Select(x => x.InZone(tz)).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void StartingAfterCount_ProducesNoValues()
    {
        var evt = new CalendarEvent();
        evt.RecurrenceRule = new("FREQ=DAILY;COUNT=3");
        evt.Start = new("20250101");
        evt.Duration = Duration.FromMinutes(90);

        var cal = new Calendar();
        cal.Events.Add(evt);

        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var start = new LocalDate(2025, 1, 4).AtStartOfDayInZone(tz);
        var result = cal.GetOccurrences(start)
            .Select(x => x.Start)
            .ToList();

        Assert.That(result, Is.Empty);
    }

    [Test]
    [TestCase("FREQ=DAILY;COUNT=2;BYHOUR=9,9,10;BYSETPOS=2", "FREQ=DAILY;COUNT=2;BYHOUR=9,10;BYSETPOS=2")]
    [TestCase("FREQ=HOURLY;COUNT=2;BYMINUTE=15,15,45;BYSETPOS=2", "FREQ=HOURLY;COUNT=2;BYMINUTE=15,45;BYSETPOS=2")]
    [TestCase("FREQ=MINUTELY;COUNT=2;BYSECOND=10,10,20;BYSETPOS=2", "FREQ=MINUTELY;COUNT=2;BYSECOND=10,20;BYSETPOS=2")]
    [TestCase("FREQ=YEARLY;COUNT=2;BYMONTH=3,3,6;BYSETPOS=2", "FREQ=YEARLY;COUNT=2;BYMONTH=3,6;BYSETPOS=2")]
    public void DuplicateByValuesDoNotChangeSetPositions(string rule, string ruleWithoutDuplicates)
    {
        var result = GetOccurrenceStarts(rule);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Has.Count.EqualTo(2));
            Assert.That(result, Is.EqualTo(GetOccurrenceStarts(ruleWithoutDuplicates)));
        }

        static List<ZonedDateTime> GetOccurrenceStarts(string rule)
        {
            var evt = new CalendarEvent
            {
                Start = new CalDateTime(2025, 1, 1, 8, 0, 0, CalDateTime.UtcTzId),
                Duration = Duration.FromMinutes(30),
                RecurrenceRule = new RecurrenceRule(rule),
            };

            return evt.GetOccurrences(DateTimeZone.Utc).Select(x => x.Start).ToList();
        }
    }

    [Test]
    public void OccurrencesStillRunningAtPeriodStartAreIncluded()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = Duration.FromDays(3),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Daily),
        };

        var result = evt.GetOccurrences(DateTimeZone.Utc, Instant.FromUtc(2025, 1, 10, 12, 0))
            .Take(3)
            .Select(x => x.Start.ToInstant())
            .ToList();

        Assert.That(result, Is.EqualTo(new[]
        {
            Instant.FromUtc(2025, 1, 8, 9, 0),
            Instant.FromUtc(2025, 1, 9, 9, 0),
            Instant.FromUtc(2025, 1, 10, 9, 0),
        }));
    }

    [Test]
    public void OccurrencesStillRunningAtPeriodStartAreIncludedWithDtEnd()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 6, 9, 0, 0, "Europe/Vienna"),
            End = new CalDateTime(2025, 1, 15, 17, 0, 0, "Europe/Vienna"),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Weekly),
        };

        var tz = DateTimeZoneProviders.Tzdb["Europe/Vienna"];
        var result = evt.GetOccurrences(tz, Instant.FromUtc(2025, 1, 21, 0, 0))
            .Take(2)
            .Select(x => x.Start.LocalDateTime)
            .ToList();

        Assert.That(result, Is.EqualTo(new[]
        {
            new LocalDateTime(2025, 1, 13, 9, 0),
            new LocalDateTime(2025, 1, 20, 9, 0),
        }));
    }

    [Test]
    public void OccurrencesStillRunningAtPeriodStartAreIncludedAcrossTwoHourDstChange()
    {
        // Antarctica/Troll switches between +00 and +02, so a nominal day spanning
        // the October fall-back lasts 26 hours instead of 24.
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2025, 10, 1, 0, 0, 0, "Antarctica/Troll"),
            Duration = Duration.FromDays(1),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Minutely, 30),
        };
    
        var tz = DateTimeZoneProviders.Tzdb["Antarctica/Troll"];
        var result = evt.GetOccurrences(tz, Instant.FromUtc(2025, 10, 26, 10, 0))
            .Take(2)
            .Select(x => x.Start.ToInstant())
            .ToList();
    
        Assert.That(result, Is.EqualTo(new[]
        {
            // Starts 10:30 local (+02), ends Oct 26 10:30 local (+00) = 10:30 UTC
            Instant.FromUtc(2025, 10, 25, 8, 30),
            Instant.FromUtc(2025, 10, 25, 9, 0),
        }));
    }

    [Test]
    public void OccurrencesStillRunningAtPeriodStartAreIncludedWithExactDuration()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = Duration.FromHours(2),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Minutely, 30),
        };

        var result = evt.GetOccurrences(DateTimeZone.Utc, Instant.FromUtc(2025, 1, 2, 10, 15))
            .Take(2)
            .Select(x => x.Start.ToInstant())
            .ToList();

        Assert.That(result, Is.EqualTo(new[]
        {
            Instant.FromUtc(2025, 1, 2, 8, 30),
            Instant.FromUtc(2025, 1, 2, 9, 0),
        }));
    }

    [Test]
    public void TodoOccurrencesStillRunningAtPeriodStartAreIncluded()
    {
        var todo = new Todo
        {
            Start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = Duration.FromDays(3),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Daily),
        };

        var result = todo.GetOccurrences(DateTimeZone.Utc, Instant.FromUtc(2025, 1, 10, 12, 0))
            .Take(3)
            .Select(x => x.Start.ToInstant())
            .ToList();

        Assert.That(result, Is.EqualTo(new[]
        {
            Instant.FromUtc(2025, 1, 8, 9, 0),
            Instant.FromUtc(2025, 1, 9, 9, 0),
            Instant.FromUtc(2025, 1, 10, 9, 0),
        }));
    }

    [Test]
    public void RDateDurationUsesEventDuration()
    {
        // This event is invalid because the end should be floating to
        // match the start. This case is handled anyway.
        var evt = new CalendarEvent
        {
            DtStart = new CalDateTime(2025, 1, 1, 9, 0, 0),
            DtEnd = new CalDateTime(2025, 1, 1, 12, 0, 0, "America/New_York"),
        };
        evt.RecurrenceDates.Add(new CalDateTime(2025, 1, 5, 9, 0, 0, "Europe/Berlin"));

        // Verify that the duration applied to the RDATE is the duration
        // between DtStart and DtEnd as calculated in UTC time not Europe/Berlin.
        var rdateOcc = evt.GetOccurrences(DateTimeZone.Utc).ToList()[1];
        Assert.That(rdateOcc.End.ToInstant(), Is.EqualTo(Instant.FromUtc(2025, 1, 5, 16, 0)));
    }

    [Test]
    public void OccurrenceDurationIsEvaluatedUsingOnlyWeeksAndDays()
    {
        // DTEND is one month after DTSTART. A nominal DURATION can only be defined
        // by weeks or days (not years or months), so all occurrences should have
        // a duration of 28 days, not 1 month.
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2026, 2, 1),
            End = new CalDateTime(2026, 3, 1),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Monthly),
        };

        var result = evt.GetOccurrences(DateTimeZone.Utc)
            .Take(3)
            .Select(x => x.End.Date)
            .ToList();

        Assert.That(result, Is.EqualTo(new[]
        {
            new LocalDate(2026, 3, 1),
            new LocalDate(2026, 3, 29),
            new LocalDate(2026, 4, 29),
        }));
    }
}
