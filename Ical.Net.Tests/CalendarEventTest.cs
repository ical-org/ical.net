//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class CalendarEventTest
{
    private static readonly DateTime _now = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
    private static readonly DateTime _later = _now.AddHours(1);
    private static readonly string _uid = Guid.NewGuid().ToString();

    /// <summary>
    /// Ensures that events can be properly added to a calendar.
    /// </summary>
    [Test, Category("CalendarEvent")]
    public void Add1()
    {
        var cal = new Calendar();

        var evt = new CalendarEvent
        {
            Summary = "Testing",
            Start = new CalDateTime(2010, 3, 25),
            End = new CalDateTime(2010, 3, 26)
        };

        cal.Events.Add(evt);
        Assert.That(cal.Children, Has.Count.EqualTo(1));
        Assert.That(cal.Children[0], Is.SameAs(evt));
    }

    /// <summary>
    /// Ensures that events can be properly removed from a calendar.
    /// </summary>
    [Test, Category("CalendarEvent")]
    public void Remove1()
    {
        var cal = new Calendar();

        var evt = new CalendarEvent
        {
            Summary = "Testing",
            Start = new CalDateTime(2010, 3, 25),
            End = new CalDateTime(2010, 3, 26)
        };

        cal.Events.Add(evt);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Children, Has.Count.EqualTo(1));
            Assert.That(cal.Children[0], Is.SameAs(evt));
        }
        cal.RemoveChild(evt);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Children.Count, Is.EqualTo(0));
            Assert.That(cal.Events.Count, Is.EqualTo(0));
        }
    }

    /// <summary>
    /// Ensures that events can be properly removed from a calendar.
    /// </summary>
    [Test, Category("CalendarEvent")]
    public void Remove2()
    {
        var cal = new Calendar();

        var evt = new CalendarEvent
        {
            Summary = "Testing",
            Start = new CalDateTime(2010, 3, 25),
            End = new CalDateTime(2010, 3, 26)
        };

        cal.Events.Add(evt);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Children, Has.Count.EqualTo(1));
            Assert.That(cal.Children[0], Is.SameAs(evt));
        }

        cal.Events.Remove(evt);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Children.Count, Is.EqualTo(0));
            Assert.That(cal.Events.Count, Is.EqualTo(0));
        }
    }

    /// <summary>
    /// Ensures that event DTSTAMP is set.
    /// </summary>
    [Test, Category("CalendarEvent")]
    public void EnsureDTSTAMPisNotNull()
    {
        var cal = new Calendar();

        // Do not set DTSTAMP manually
        var evt = new CalendarEvent
        {
            Summary = "Testing",
            Start = new CalDateTime(2010, 3, 25),
            End = new CalDateTime(2010, 3, 26)
        };

        cal.Events.Add(evt);
        Assert.That(evt.DtStamp, Is.Not.Null);
    }

    /// <summary>
    /// Ensures that automatically set DTSTAMP property is of kind UTC.
    /// </summary>
    [Test, Category("CalendarEvent")]
    public void EnsureDTSTAMPisOfTypeUTC()
    {
        var cal = new Calendar();

        var evt = new CalendarEvent
        {
            Summary = "Testing",
            Start = new CalDateTime(2010, 3, 25),
            End = new CalDateTime(2010, 3, 26)
        };

        cal.Events.Add(evt);
        Assert.That(evt.DtStamp?.IsUtc, Is.True, "DTSTAMP should always be of type UTC.");
    }

    /// <summary>
    /// Ensures that automatically set DTSTAMP property is being serialized with kind UTC.
    /// </summary>
    [Test, Category("Deserialization"), TestCaseSource(nameof(EnsureAutomaticallySetDtStampIsSerializedAsUtcKind_TestCases))]
    public bool EnsureAutomaticallySetDTSTAMPisSerializedAsKindUTC(string serialized)
    {
        var lines = serialized.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).ToList();
        var result = lines.First(s => s.StartsWith("DTSTAMP"));

        return !result.Contains("TZID=") && result.EndsWith("Z");
    }

    public static IEnumerable EnsureAutomaticallySetDtStampIsSerializedAsUtcKind_TestCases()
    {
        var emptyCalendar = new Calendar();
        var evt = new CalendarEvent();
        emptyCalendar.Events.Add(evt);

        var serializer = new CalendarSerializer();
        yield return new TestCaseData(serializer.SerializeToString(emptyCalendar))
            .SetName("Empty calendar with empty event returns true (Obsolete)")
            .Returns(true);

        yield return new TestCaseData(CalendarSerializer.Serialize(emptyCalendar))
            .SetName("Empty calendar with empty event returns true")
            .Returns(true);

        var explicitDtStampCalendar = new Calendar();
        var explicitDtStampEvent = new CalendarEvent
        {
            DtStamp = CalDateTime.FromDateTime(new DateTime(2016, 8, 17, 2, 30, 0, DateTimeKind.Utc))
        };
        explicitDtStampCalendar.Events.Add(explicitDtStampEvent);
        yield return new TestCaseData(serializer.SerializeToString(explicitDtStampCalendar))
            .SetName("CalendarEvent with explicitly-set DTSTAMP property returns true (Obsolete)")
            .Returns(true);

        yield return new TestCaseData(CalendarSerializer.Serialize(explicitDtStampCalendar))
            .SetName("CalendarEvent with explicitly-set DTSTAMP property returns true")
            .Returns(true);
    }

    private static CalendarEvent GetSimpleEvent() => new CalendarEvent
    {
        DtStart = CalDateTime.FromDateTime(_now),
        DtEnd = CalDateTime.FromDateTime(_later),
        Uid = _uid,
    };

    [Test]
    public void EventResourcesCanBeZeroedOut()
    {
        var e = GetSimpleEvent();
        var resources = new[] { "Foo", "Bar", "Baz" };

        e.Resources = new List<string>(resources);
        Assert.That(resources, Is.EquivalentTo(e.Resources));

        var newResources = new[] { "Hello", "Goodbye" };
        e.Resources = new List<string>(newResources);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(newResources, Is.EquivalentTo(e.Resources));
            Assert.That(e.Resources.Any(r => resources.Contains(r)), Is.False);
        }

        //See https://github.com/rianjs/ical.net/issues/208
        e.Resources = Array.Empty<string>();
        Assert.That(e.Resources?.Count, Is.EqualTo(0));
    }

    [Test]
    [TestCase(SerializerVersion.Current)]
    [TestCase(SerializerVersion.Obsolete)]
    public void HourMinuteSecondOffsetParsingTest(SerializerVersion serializerVersion)
    {
        const string ical =
            """
            BEGIN:VCALENDAR
            PRODID:-//1&1 Mail & Media GmbH/GMX Kalender Server 3.10.0//NONSGML//DE
            VERSION:2.0
            CALSCALE:GREGORIAN
            METHOD:REQUEST
            BEGIN:VTIMEZONE
            TZID:Europe/Brussels
            TZURL:http://tzurl.org/zoneinfo/Europe/Brussels
            X-LIC-LOCATION:Europe/Brussels
            BEGIN:DAYLIGHT
            TZOFFSETFROM:-001730
            TZOFFSETTO:-001730
            TZNAME:CEST
            DTSTART:19810329T020000
            RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=-1SU
            END:DAYLIGHT
            BEGIN:STANDARD
            TZOFFSETFROM:+001730
            TZOFFSETTO:+001730
            TZNAME:BMT
            DTSTART:18800101T000000
            RDATE:18800101T000000
            END:STANDARD
            END:VTIMEZONE
            END:VCALENDAR
            """;
        var timezones = new SerializerSwitch(serializerVersion).Deserialize<Calendar>(ical)
            .TimeZones.First()
            .Children.Cast<CalendarComponent>()
            .ToArray();

        var positiveOffset = timezones
            .Skip(1).Take(1).First()
            .Properties.First().Value as UtcOffset;
        var expectedPositive = TimeSpan.FromMinutes(17.5);
        Assert.That(positiveOffset?.Offset, Is.EqualTo(expectedPositive));

        var negativeOffset = timezones
            .First()
            .Properties.First().Value as UtcOffset;

        var expectedNegative = TimeSpan.FromMinutes(-17.5);
        Assert.That(negativeOffset?.Offset, Is.EqualTo(expectedNegative));
    }

    [Test]
    public void EitherEndTime_OrDuraction_CanBeSet()
    {
        var evt = new CalendarEvent()
        {
            DtStart = new CalDateTime(2025, 10, 11, 12, 13, 14, CalDateTime.UtcTzId)
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => evt.DtEnd = new CalDateTime(2025, 12, 11), Throws.Nothing);
            Assert.That(() => evt.Duration = Duration.FromDays(1), Throws.InvalidOperationException);
            Assert.That(() => evt.DtEnd = null, Throws.Nothing);
            Assert.That(() => evt.Duration = Duration.FromDays(1), Throws.Nothing);
            Assert.That(() => evt.DtEnd = new CalDateTime(2025, 12, 11), Throws.InvalidOperationException);
        }
    }

    [Test]
    public void GetOccurrencesRemovesDuplicatesThatAreNotAdjacent()
    {
        var start = new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId);
        var cal = new Calendar();
        cal.Events.Add(new CalendarEvent { Uid = "same", Start = start, Duration = Duration.FromHours(1) });
        cal.Events.Add(new CalendarEvent { Uid = "other", Start = start, Duration = Duration.FromHours(1) });
        cal.Events.Add(new CalendarEvent { Uid = "same", Start = start, Duration = Duration.FromHours(1) });

        var result = cal.GetOccurrences(NodaTime.DateTimeZone.Utc).ToList();

        Assert.That(result.Select(x => ((CalendarEvent) x.Source).Uid), Is.EquivalentTo(new[] { "same", "other" }));
    }

    [Test, Category("CalendarEvent")]
    public void CategoriesListOperationsIgnoreOtherProperties()
    {
        var evt = new CalendarEvent { Uid = "uid", Summary = "summary" };
        var first = new CalendarProperty("CATEGORIES");
        first.SetValue(new object[] { "a", "b" });
        var second = new CalendarProperty("CATEGORIES");
        second.SetValue(new object[] { "c", "d" });
        evt.Properties.Add(first);
        evt.Properties.Add(second);
        var categories = evt.Categories;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(categories.IndexOf("a"), Is.Zero);
            Assert.That(categories.IndexOf("d"), Is.EqualTo(3));
            Assert.That(categories.IndexOf("missing"), Is.EqualTo(-1));
        }

        categories.Insert(1, "x");
        categories.Insert(4, "y");
        categories.Insert(categories.Count, "z");
        Assert.That(categories, Is.EqualTo(new[] { "a", "x", "b", "c", "y", "d", "z" }));

        categories.RemoveAt(0);
        categories.RemoveAt(3);
        categories[2] = "w";

        using (Assert.EnterMultipleScope())
        {
            Assert.That(categories, Is.EqualTo(new[] { "x", "b", "w", "d", "z" }));
            Assert.That(evt.Uid, Is.EqualTo("uid"));
            Assert.That(evt.Summary, Is.EqualTo("summary"));
        }

        var empty = new CalendarEvent().Categories;
        empty.Insert(0, "a");
        Assert.That(empty, Is.EqualTo(new[] { "a" }));
    }
}
