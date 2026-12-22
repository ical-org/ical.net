//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Globalization;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NodaTime;
using NUnit.Framework;

namespace Ical.Net.Tests;

/// <summary>
/// The class contains the tests for submitted issues from the GitHub repository,
/// slightly modified to fit the testing environment and the current version of the library.
/// </summary>
[TestFixture]
public class RecurrenceTests_From_Issues
{
    [Test]
    public void GetOccurrence_DtEnd_ShouldBeExcluded()
    {
        // VEVENT duration not handled correctly in case of a DST change between DTSTART and DTEND #660 

        // DST transition occurs on 2024-10-27, 02:00:00,
        // when the clocks go back one hour from BST to GMT.
        var startDate = new CalDateTime("20241001T000000", "Europe/London");
        var endDate = new CalDateTime("20241027T020000", "Europe/London");

        var ical =
            $"""
             BEGIN:VCALENDAR
             VERSION:2.0
             PRODID:Video Wall
             BEGIN:VEVENT
             UID:VW6
             DTSTAMP:20240630T000000Z
             DTSTART;TZID=Europe/London:{startDate.ToBasicIso()}
             DTEND;TZID=Europe/London:{endDate.ToBasicIso()}
             SUMMARY:New home speech.mp4
             COMMENT:New location announcement; may need update before Thanksgiving
             END:VEVENT
             END:VCALENDAR
             """;

        var calendar = CalendarSerializer.Deserialize<Calendar>(ical);
        // Event ends on 2024-10-27, at 02:00:00 GMT (when DST ends). The end time is excluded by RFC 5545 definition.
        var occurrences = calendar.GetOccurrences(endDate.ToZonedDateTime("US/Eastern"))
            .TakeWhileBefore(new CalDateTime("20250101T000000", "Europe/London")).ToList();

        Assert.That(occurrences, Is.Empty);
    }

    [Test]
    public void ClockGoingForwardTest()
    {
        // Daylight saving transition bugs #623

        // Arrange
        var tzId = "Europe/London";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2025, 3, 30, 0, 0, 0, tzId),
            End = new CalDateTime(2025, 3, 30, 2, 0, 0, tzId)
            // Either the Duration OR the Ende time can be used to calculate the period.
        };
        
        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2025, 3, 30, 0, 0, 0, tzId);
        CalDateTime end = new CalDateTime(2025, 3, 31, 0, 0, 0, tzId);

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(tzId)).TakeWhileBefore(end.ToZonedDateTime(tzId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Count(), Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(tzId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(tzId)));
        }
    }

    [Test]
    public void ClockGoingBackTest()
    {
        // Daylight saving transition bugs #623 

        // Arrange
        var tzId = "Europe/London";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2024, 10, 27, 1, 0, 0, tzId),
            End = new CalDateTime(2024, 10, 27, 2, 0, 0, tzId)
        };

        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2024, 10, 27, 0, 0, 0, tzId);
        CalDateTime end = new CalDateTime(2024, 10, 28, 0, 0, 0, tzId);

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(tzId)).TakeWhileBefore(end.ToZonedDateTime(tzId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Count(), Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(tzId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(tzId)));
        }
    }

    [Test]
    public void ClockGoingForwardAllDayTest()
    {
        // Daylight saving transition bugs #623 

        // Arrange
        var timeZoneId = "Europe/London";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2025, 3, 30),
            End = new CalDateTime(2025, 3, 31)
        };

        Assert.That(myEvent.IsAllDay, Is.True);

        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2025, 3, 30, 0, 0, 0, timeZoneId);
        CalDateTime end = new CalDateTime(2025, 3, 31, 0, 0, 0, timeZoneId);

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(timeZoneId)).TakeWhileBefore(end.ToZonedDateTime(timeZoneId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Count, Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(timeZoneId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(timeZoneId)));
        }
    }

    [Test]
    public void ClockGoingBackAllDayTest()
    {
        // Daylight saving transition bugs #623 

        // Arrange
        var timeZoneId = "GMT";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2024, 10, 27),
            End = new CalDateTime(2024, 10, 28)
        };

        Assert.That(myEvent.IsAllDay, Is.True);

        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2024, 10, 27, 0, 0, 0, timeZoneId);
        CalDateTime end = new CalDateTime(2024, 10, 28, 0, 0, 0, timeZoneId);
        // Duration can't be used at the same time as End.

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(timeZoneId)).TakeWhileBefore(end.ToZonedDateTime(timeZoneId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Count, Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(timeZoneId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(timeZoneId)));
        }
    }

    [Test]
    public void ClockGoingBackAllDayNonLocalTest()
    {
        // Daylight saving transition bugs #623 

        // Arrange
        var timeZoneId = "Pacific Standard Time";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2024, 10, 27),
            End = new CalDateTime(2024, 10, 28)
            // Duration can't be used at the same time as End.
        };

        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2024, 10, 27, 0, 0, 0, timeZoneId);
        CalDateTime end = new CalDateTime(2024, 10, 28, 0, 0, 0, timeZoneId);

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(timeZoneId)).TakeWhileBefore(end.ToZonedDateTime(timeZoneId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(myEvent.IsAllDay, Is.True);
            Assert.That(occurrences.Count, Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(timeZoneId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(timeZoneId)));
        }
    }

    [Test]
    public void ClockGoingForwardAllDayNonLocalTest()
    {
        // Daylight saving transition bugs #623 

        // Arrange
        var timeZoneId = "Pacific Standard Time";

        var myEvent = new CalendarEvent
        {
            Start = new CalDateTime(2025, 3, 30),
            End = new CalDateTime(2025, 3, 31)
            // Duration can't be used at the same time as End.
        };

        var calendar = new Calendar();
        calendar.Events.Add(myEvent);

        // Act
        CalDateTime start = new CalDateTime(2025, 3, 30, 0, 0, 0, timeZoneId);
        CalDateTime end = new CalDateTime(2025, 3, 31, 0, 0, 0, timeZoneId);

        var occurrences = calendar.GetOccurrences<CalendarEvent>(start.ToZonedDateTime(timeZoneId)).TakeWhileBefore(end.ToZonedDateTime(timeZoneId).ToInstant()).ToList();
        var occurrence = occurrences.Single();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences.Count, Is.EqualTo(1));
            Assert.That(occurrence.Source, Is.SameAs(myEvent));
            Assert.That(myEvent.IsAllDay, Is.True);
            Assert.That(occurrence.Start, Is.EqualTo(myEvent.Start.ToZonedDateTime(timeZoneId)));
            Assert.That(occurrence.End, Is.EqualTo(myEvent.End.ToZonedDateTime(timeZoneId)));
        }
    }

    [Test]
    public void CheckCalendarZone()
    {
        // GetOccurrences does not work properly when used with TimeZones #671 

        var zone = "America/Los_Angeles";
        var calendar = new Calendar();
        var blockDate = new DateTime(2024, 12, 2, 8, 0, 0, DateTimeKind.Utc);
        calendar.Events.Add(new CalendarEvent
        {
            Summary = "Unavailable Before Work",
            DtStart = CalDateTime.FromDateTime(blockDate, zone),
            DtEnd = CalDateTime.FromDateTime(blockDate.Add(new TimeSpan(8, 0, 0)), zone),
            RecurrenceRule = new(FrequencyType.Weekly, 1)
            {
                ByDay = [new WeekDay(DayOfWeek.Monday)]
            }
        });

        var start = new CalDateTime(2024, 12, 9, 8, 5, 0, CalDateTime.UtcTzId);
        var end = new CalDateTime(2024, 12, 10, 7, 59, 59, CalDateTime.UtcTzId);
        var occurrence = calendar.GetOccurrences(start.ToZonedDateTime("US/Eastern"))
            .TakeWhileBefore(end);

        Assert.That(occurrence.Count, Is.EqualTo(1));
    }

    [Test]
    public void Daylight_Savings_Changes_567()
    {
        //  GetOccurrences Creates event with invalid time due to Daylight Savings changes #567 

        var calStart = CalDateTime.FromDateTime(DateTimeOffset.Parse("2023-01-14T19:21:03.700Z", CultureInfo.InvariantCulture).UtcDateTime, "UTC");
        var calFinish = CalDateTime.FromDateTime(DateTimeOffset.Parse("2023-03-14T18:21:03.700Z", CultureInfo.InvariantCulture).UtcDateTime, "UTC");
        var tz = "Pacific Standard Time";

        //Adjust the date to today so that the times remain constant
        var localTzStartAdjust = (DateTime.Now.Add(TimeSpan.FromHours(2).Add(TimeSpan.FromMinutes(35))));
        var localTzFinishAdjust = DateTime.Now.Add(TimeSpan.FromHours(17));

        var ev = new CalendarEvent
        {
            Class = "PUBLIC",
            Start = CalDateTime.FromDateTime(localTzStartAdjust, tz),
            End = CalDateTime.FromDateTime(localTzFinishAdjust, tz),
            Sequence = 0,
            RecurrenceRule = new("FREQ=WEEKLY;BYDAY=SU,MO,TU,WE")
        };

        var col = ev.GetOccurrences(calStart).TakeWhileBefore(calFinish);

        Assert.That(col, Is.Empty);
    }

    #region Bug - Invalid recurring event occurrences after New Year #342 

    private static void CheckDates(DateTime startDate, DateTime endDate, CalDateTime[] expectedDates)
    {
        var calendarEvent = new CalendarEvent
        {
            DtStart = CalDateTime.FromDateTime(startDate),
            DtEnd = CalDateTime.FromDateTime(endDate),
            RecurrenceRule = new(FrequencyType.Weekly, 2)
            {
                ByDay =
                [
                    new WeekDay(DayOfWeek.Monday),
                    new WeekDay(DayOfWeek.Tuesday),
                    new WeekDay(DayOfWeek.Wednesday),
                    new WeekDay(DayOfWeek.Thursday),
                    new WeekDay(DayOfWeek.Friday),
                    new WeekDay(DayOfWeek.Saturday),
                    new WeekDay(DayOfWeek.Sunday),
                ]
            }
        };

        var occurrences = calendarEvent.GetOccurrences(CalDateTime.FromDateTime(startDate)).TakeWhileBefore(CalDateTime.FromDateTime(endDate));
        var occurrencesDates = occurrences.Select(o => o.Start.Date).ToList();

        var sortedExpectedDates = expectedDates.Select(x => x.Date).ToList();

        Assert.That(occurrencesDates, Is.EquivalentTo(sortedExpectedDates));
    }

    [Test]
    public void NewYear_EachOtherWeek()
    {
        var startDate = new DateTime(2017, 12, 30);
        var endDate = new DateTime(2018, 1, 29);
        var expectedDates = new[]
        {
                new CalDateTime(2017, 12, 30),
                new CalDateTime(2017, 12, 31),

                // 1-7 no events
                
                new CalDateTime(2018, 1, 8),
                new CalDateTime(2018, 1, 9),
                new CalDateTime(2018, 1, 10),
                new CalDateTime(2018, 1, 11),
                new CalDateTime(2018, 1, 12),
                new CalDateTime(2018, 1, 13),
                new CalDateTime(2018, 1, 14),

                // 15 - 21 no events

                new CalDateTime(2018, 1, 22),
                new CalDateTime(2018, 1, 23),
                new CalDateTime(2018, 1, 24),
                new CalDateTime(2018, 1, 25),
                new CalDateTime(2018, 1, 26),
                new CalDateTime(2018, 1, 27),
                new CalDateTime(2018, 1, 28),
            };

        //PASS
        CheckDates(startDate, endDate, expectedDates);
    }

    [Test]
    public void December_EachOtherWeek()
    {
        var startDate = new DateTime(2017, 12, 1);
        var endDate = new DateTime(2017, 12, 31);
        var expectedDates = new[]
        {
                new CalDateTime(2017, 12, 1),
                new CalDateTime(2017, 12, 2),
                new CalDateTime(2017, 12, 3),
                // 4-10 no events
                
                new CalDateTime(2017, 12, 11),
                new CalDateTime(2017, 12, 12),
                new CalDateTime(2017, 12, 13),
                new CalDateTime(2017, 12, 14),
                new CalDateTime(2017, 12, 15),
                new CalDateTime(2017, 12, 16),
                new CalDateTime(2017, 12, 17),

                // 18 - 24 no events

                new CalDateTime(2017, 12, 25),
                new CalDateTime(2017, 12, 26),
                new CalDateTime(2017, 12, 27),
                new CalDateTime(2017, 12, 28),
                new CalDateTime(2017, 12, 29),
                new CalDateTime(2017, 12, 30),
               // new CalDateTime(2017, 12, 31), 
            };

        //PASS
        CheckDates(startDate, endDate, expectedDates);
    }

    [Test]
    public void NovemberEnd_December_EachOtherWeek()
    {
        var startDate = new DateTime(2017, 11, 30);
        var endDate = new DateTime(2017, 12, 31);
        var expectedDates = new[]
        {
                new CalDateTime(2017, 11, 30),
                new CalDateTime(2017, 12, 1),
                new CalDateTime(2017, 12, 2),
                new CalDateTime(2017, 12, 3),
                // 4-10 no events
                
                new CalDateTime(2017, 12, 11),
                new CalDateTime(2017, 12, 12),
                new CalDateTime(2017, 12, 13),
                new CalDateTime(2017, 12, 14),
                new CalDateTime(2017, 12, 15),
                new CalDateTime(2017, 12, 16),
                new CalDateTime(2017, 12, 17),

                // 18 - 24 no events

                new CalDateTime(2017, 12, 25),
                new CalDateTime(2017, 12, 26),
                new CalDateTime(2017, 12, 27),
                new CalDateTime(2017, 12, 28),
                new CalDateTime(2017, 12, 29),
                new CalDateTime(2017, 12, 30),
            };

        // PASS
        CheckDates(startDate, endDate, expectedDates);
    }
    #endregion

    [Test]
    public void Weekly_ByDay_ByMonth()
    {
        // Bug #879

        var rp = new RecurrenceRule("FREQ=WEEKLY;BYDAY=SU,MO,TU,WE,TH,FR;BYMONTH=5,6,7,8,9");

        var referenceDate = new CalDateTime(2025, 11, 07, 0, 0, 0, "Central Standard Time");
        var start = referenceDate.ToZonedDateTime();
        var recurringPeriods = rp.Evaluate(referenceDate, start);

        var result = recurringPeriods.FirstOrDefault();

        var expected = new LocalDate(2026, 05, 01).AtStartOfDayInZone(start.Zone);
        Assert.That(result, Is.EqualTo(expected));
    }

    // #1053: reject negative durations when evaluating, before the first MoveNext.
    [TestCase("-PT1H")]
    [TestCase("-P1D")]
    [TestCase("-P1W")]
    [TestCase("-P1DT1H")]
    public void NegativeEventDurationIsRejectedBeforeEnumeratingOccurrences(string value)
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2026, 12, 31, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = DataTypes.Duration.Parse(value),
        };

        Assert.That(() => evt.GetOccurrences(DateTimeZone.Utc),
            Throws.InvalidOperationException.With.Message.EqualTo("Duration must be non-negative."));
    }

    [Test]
    public void NegativeTodoDurationIsRejectedBeforeCalculatingTheRecurrenceWindow()
    {
        var todo = new Todo
        {
            Start = new CalDateTime(2026, 12, 31, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = DataTypes.Duration.FromMinutes(-30),
            RecurrenceRule = new RecurrenceRule(FrequencyType.Daily),
        };

        // Subtracting a negative duration from MaxValue would overflow.
        Assert.That(() => todo.GetOccurrences(DateTimeZone.Utc, Instant.MaxValue),
            Throws.InvalidOperationException.With.Message.EqualTo("Duration must be non-negative."));
    }

    [Test]
    public void ZeroDurationKeepsOccurrencesAtTheirStart()
    {
        var evt = new CalendarEvent
        {
            Start = new CalDateTime(2026, 12, 31, 9, 0, 0, CalDateTime.UtcTzId),
            Duration = DataTypes.Duration.Zero,
            RecurrenceRule = new RecurrenceRule(FrequencyType.Daily) { Count = 2 },
        };

        var occurrences = evt.GetOccurrences(DateTimeZone.Utc).ToList();

        Assert.That(occurrences, Has.Count.EqualTo(2));
        Assert.That(occurrences.Select(o => o.End), Is.EqualTo(occurrences.Select(o => o.Start)));
    }
}
