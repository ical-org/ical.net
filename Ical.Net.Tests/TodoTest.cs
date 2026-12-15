//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System.Collections.Generic;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture(SerializerVersion.Current)]
[TestFixture(SerializerVersion.Obsolete)]
public class TodoTest(SerializerVersion serializerVersion)
{
    private readonly SerializerSwitch _serializerSwitch = new(serializerVersion);

    private const string _tzid = "America/New_York";

    [Test, TestCaseSource(nameof(ActiveTodo_TestCases)), Category("Todo")]
    public void ActiveTodo_Tests(string calendarString, bool isActive)
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(calendarString);
        ProgramTest.TestCal(iCal);
        var todo = iCal.Todos;

        Assert.That(todo[0]!.IsActive, Is.EqualTo(isActive));
    }

    private static IEnumerable<TestCaseData> ActiveTodo_TestCases()
    {
        yield return new TestCaseData(IcsFiles.Todo1, true).SetName("Todo1");
        yield return new TestCaseData(IcsFiles.Todo2, true).SetName("Todo2");
        yield return new TestCaseData(IcsFiles.Todo3, false).SetName("Todo3");
        yield return new TestCaseData(IcsFiles.Todo5, false).SetName("Todo5");
        yield return new TestCaseData(IcsFiles.Todo6, false).SetName("Todo6");
        yield return new TestCaseData(IcsFiles.Todo7, false).SetName("Todo7");
        yield return new TestCaseData(IcsFiles.Todo8, false).SetName("Todo8");
        yield return new TestCaseData(IcsFiles.Todo9, false).SetName("Todo9");
    }

    [Test, TestCaseSource(nameof(CompletedTodo_TestCases)), Category("Todo")]
    public void CompletedTodo_Tests(string calendarString, bool isCompleted)
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(calendarString);
        ProgramTest.TestCal(iCal);
        var todo = iCal.Todos;

        Assert.That(todo[0]!.IsCompleted, Is.EqualTo(isCompleted));
    }

    private static IEnumerable<TestCaseData> CompletedTodo_TestCases()
    {
        yield return new TestCaseData(IcsFiles.Todo4, true).SetName("Todo4");
    }

    [Test, Category("Todo")]
    public void Todo7_1()
    {
        var iCal = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Todo7);
        var todo = iCal.Todos;

        var items = new List<CalDateTime>
        {
            new CalDateTime(2006, 7, 28, 9, 0, 0, _tzid),
            new CalDateTime(2006, 8, 4, 9, 0, 0, _tzid),
            new CalDateTime(2006, 9, 1, 9, 0, 0, _tzid),
            new CalDateTime(2006, 10, 6, 9, 0, 0, _tzid),
            new CalDateTime(2006, 11, 3, 9, 0, 0, _tzid),
            new CalDateTime(2006, 12, 1, 9, 0, 0, _tzid),
            new CalDateTime(2007, 1, 5, 9, 0, 0, _tzid),
            new CalDateTime(2007, 2, 2, 9, 0, 0, _tzid),
            new CalDateTime(2007, 3, 2, 9, 0, 0, _tzid),
            new CalDateTime(2007, 4, 6, 9, 0, 0, _tzid)
        }.Select(x => x.ToZonedDateTime(_tzid)).ToList();

        var occurrences = todo[0]!.GetOccurrences(
            new CalDateTime(2006, 7, 1, 9, 0, 0).ToZonedDateTime(_tzid))
            .TakeWhileBefore(new CalDateTime(2007, 7, 1, 9, 0, 0).ToZonedDateTime(_tzid).ToInstant()).ToList();

        Assert.That(
            occurrences,
            Has.Count.EqualTo(items.Count));
    }

    [Test, Category("Todo")]
    public void Todo_WithFutureStart_AndNoDuration_ShouldSucceed()
    {
        var today = CalDateTime.Today;

        var todo = new Todo
        {
            Start = today,
            RecurrenceRule = new("FREQ=DAILY")
        };

        // periodStart is in the future, so filtering the first occurrence will also require
        // looking at the todo's duration, which is unset/null. It must therefore be ignored.
        var tz = CalendarTimeZoneProviders.TzdbWithAliases["America/New_York"];
        var start = today.Date.PlusDays(2).AtStartOfDayInZone(tz);
        var firstOccurrence = todo.GetOccurrences(start).FirstOrDefault();

        Assert.That(firstOccurrence, Is.Not.Null);
        Assert.That(firstOccurrence.Start, Is.EqualTo(firstOccurrence.End));
    }

    [Test, Category("Todo")]
    public void Todo_RecurrenceWithNoEnd_IsCompleted()
    {
        var start = new CalDateTime(2026, 1, 15, 0, 0, 0, "UTC");

        var todo = new Todo
        {
            Start = start,
            RecurrenceRule = new("FREQ=DAILY;BYDAY=TH"),
            Status = TodoStatus.Completed
        };

        Assert.That(todo.IsCompleted, Is.True);
    }

    [Test, Category("Todo")]
    public void Todo_CanBeCompletedBeforeStart()
    {
        var todo = new Todo
        {
            Start = new(2026, 1, 15, 0, 0, 0, "UTC"),
            Completed = new CalDateTime(2026, 1, 14, 0, 0, 0, "UTC"),
        };

        Assert.That(todo.IsCompleted, Is.True);
    }


    [Test, Category("Todo")]
    public void TodoCancelled()
    {
        var todo = new Todo
        {
            Start = new(2026, 1, 15, 0, 0, 0, "UTC"),
            Status = TodoStatus.Cancelled
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(todo.IsCancelled, Is.True);
            Assert.That(todo.IsActive, Is.False);
            Assert.That(todo.IsCompleted, Is.False);
        }
    }

    [Test, Category("Todo")]
    public void Todo_OccurrencesUseDurationAndRecurrenceDatePeriods()
    {
        var start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId);
        var todo = new Todo { Start = start, Duration = Duration.FromHours(1) };
        todo.RecurrenceDates.Add(new Period(new CalDateTime(2025, 1, 2, 9, 0, 0, CalDateTime.UtcTzId), Duration.FromHours(2)));
        todo.RecurrenceDates.Add(new Period(new CalDateTime(2025, 1, 3, 9, 0, 0, CalDateTime.UtcTzId), new CalDateTime(2025, 1, 3, 12, 0, 0, CalDateTime.UtcTzId)));
        todo.RecurrenceDates.Add(new CalDateTime(2025, 1, 4, 9, 0, 0, CalDateTime.UtcTzId));

        var durations = todo.GetOccurrences(NodaTime.DateTimeZone.Utc).Select(o => (o.End.ToInstant() - o.Start.ToInstant()).TotalHours).ToList();

        Assert.That(durations, Is.EqualTo(new[] { 1.0, 2.0, 3.0, 1.0 }));
    }

    [Test, Category("Todo")]
    public void Todo_OccurrencesUseDue()
    {
        var todo = new Todo
        {
            Start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId),
            Due = new CalDateTime(2025, 1, 1, 11, 30, 0, CalDateTime.UtcTzId),
            RecurrenceRule = new("FREQ=DAILY;COUNT=2")
        };

        var occurrences = todo.GetOccurrences(NodaTime.DateTimeZone.Utc).ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(occurrences, Has.Count.EqualTo(2));
            Assert.That((occurrences[1].End.ToInstant() - occurrences[1].Start.ToInstant()).TotalMinutes, Is.EqualTo(150));
            Assert.That(new Todo().GetOccurrences(NodaTime.DateTimeZone.Utc), Is.Empty);
        }
    }
}
