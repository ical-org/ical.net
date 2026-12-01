//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NodaTime;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
internal class ForkFixTests
{
    private static string WrapInEvent(string body) =>
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:test\r\nBEGIN:VEVENT\r\nUID:fork-fix\r\n"
        + "DTSTAMP:20240101T000000Z\r\n" + body + "END:VEVENT\r\nEND:VCALENDAR\r\n";

    private static string GetLine(string ics, string name) =>
        ics.Split(["\r\n"], StringSplitOptions.None).Single(l => l.StartsWith(name, StringComparison.Ordinal));

    private static Calendar Load(string ics) => CalendarSerializer.Deserialize<Calendar>(ics);

    [TestCase("Library=20Tea", "Library Tea")]
    [TestCase("line1=0D=0A<br class=3D\"clear\" />", "line1\r\n<br class=\"clear\" />")]
    [TestCase("Mic=\r\n rosoft", "Microsoft")]
    [TestCase("caf=C3=A9", "café")]
    [TestCase("abc=", "abc")]
    public void QuotedPrintable_TextIsDecoded(string encoded, string expected)
    {
        var cal = Load(WrapInEvent(
            $"DTSTART:20240104T100000Z\r\nSUMMARY;ENCODING=QUOTED-PRINTABLE:{encoded}\r\n"));

        Assert.That(cal.Events[0].Summary, Is.EqualTo(expected));
    }

    [TestCase("a=2Cb=3Bc=5Cd", "a,b;c\\d")]
    [TestCase("=41=", "A")]
    [TestCase("=4", "4")]
    [TestCase("", "")]
    public void QuotedPrintable_DecodedDelimitersAreLiteral(string encoded, string expected)
    {
        var cal = Load(WrapInEvent(
            $"DTSTART:20240104T100000Z\r\nSUMMARY;ENCODING=quoted-printable:{encoded}\r\n"));

        Assert.That(cal.Events[0].Summary ?? string.Empty, Is.EqualTo(expected));
    }

    [Test]
    public void QuotedPrintable_IsSerializedAsPlainText()
    {
        var cal = Load(WrapInEvent(
            "DTSTART:20240104T100000Z\r\nSUMMARY;ENCODING=QUOTED-PRINTABLE:Library=20Tea=2C=20caf=C3=A9\r\n"));

        var serialized = CalendarSerializer.Serialize(cal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GetLine(serialized, "SUMMARY"), Is.EqualTo(@"SUMMARY:Library Tea\, café"));
            Assert.That(Load(serialized).Events[0].Summary, Is.EqualTo("Library Tea, café"));
        }
    }

    [Test]
    public void Geo_RoundTripsThroughSerializer()
    {
        var cal = new Calendar();
        cal.Events.Add(new CalendarEvent
        {
            Start = new CalDateTime(2024, 1, 4, 10, 0, 0, "UTC"),
            GeographicLocation = new GeographicLocation(37.386013, -122.082932),
        });

        var serialized = CalendarSerializer.Serialize(cal);
        var geo = Load(serialized).Events[0].GeographicLocation;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GetLine(serialized, "GEO"), Is.EqualTo("GEO:37.386013;-122.082932"));
            Assert.That(geo?.Latitude, Is.EqualTo(37.386013));
            Assert.That(geo?.Longitude, Is.EqualTo(-122.082932));
        }
    }

    [TestCase(37.386013123456, -122.082932123456, "GEO:37.386013123456;-122.082932123456")]
    [TestCase(37.1234567890129, -122.9876543210989, "GEO:37.123456789012;-122.987654321098")]
    [TestCase(37.5, -122.25, "GEO:37.500000;-122.250000")]
    public void Geo_KeepsTwelveDecimalsTruncated(double latitude, double longitude, string expected)
    {
        var cal = new Calendar();
        cal.Events.Add(new CalendarEvent
        {
            Start = new CalDateTime(2024, 1, 4, 10, 0, 0, "UTC"),
            GeographicLocation = new GeographicLocation(latitude, longitude),
        });

        Assert.That(GetLine(CalendarSerializer.Serialize(cal), "GEO"), Is.EqualTo(expected));
    }

    [Test]
    public void Geo_ParsedPrecisionSurvivesRoundTrip()
    {
        var cal = Load(WrapInEvent("DTSTART:20240104T100000Z\r\nGEO:37.386013123456;-122.082932123456\r\n"));

        Assert.That(GetLine(CalendarSerializer.Serialize(cal), "GEO"),
            Is.EqualTo("GEO:37.386013123456;-122.082932123456"));
    }

    [TestCase("RECURRENCE-ID;TZID=America/Phoenix:20240104T100000")]
    [TestCase("RECURRENCE-ID;RANGE=THISANDFUTURE:20240104T100000Z")]
    [TestCase("RECURRENCE-ID;TZID=America/Phoenix;RANGE=THISANDFUTURE:20240104T100000")]
    [TestCase("RECURRENCE-ID;VALUE=DATE:20240104")]
    [TestCase("RECURRENCE-ID;X-CUSTOM=1:20240104T100000Z")]
    public void RecurrenceId_ParametersAreNotDuplicated(string line)
    {
        var first = CalendarSerializer.Serialize(Load(WrapInEvent($"DTSTART:20240110T100000Z\r\n{line}\r\n")));
        var second = CalendarSerializer.Serialize(Load(first));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GetLine(first, "RECURRENCE-ID"), Is.EqualTo(line));
            Assert.That(GetLine(second, "RECURRENCE-ID"), Is.EqualTo(line));
        }
    }

    [TestCase("Europe/Dublin")]
    [TestCase("Europe/Berlin")]
    [TestCase("Europe/London")]
    [TestCase("America/New_York")]
    [TestCase("America/Phoenix")]
    [TestCase("Australia/Sydney")]
    [TestCase("Australia/Lord_Howe")]
    [TestCase("Pacific/Auckland")]
    public void VTimeZone_OffsetsMatchTzdb(string tzId)
    {
        var tzdb = DateTimeZoneProviders.Tzdb[tzId];
        var generated = VTimeZone.FromDateTimeZone(tzId, new DateTime(2024, 1, 1), false).ToDateTimeZone();

        var start = Instant.FromUtc(2024, 6, 1, 0, 0);
        var mismatches = Enumerable.Range(0, 365 * 24 * 3)
            .Select(h => start + NodaTime.Duration.FromHours(h))
            .Where(i => generated.GetUtcOffset(i) != tzdb.GetUtcOffset(i))
            .Take(3)
            .ToList();

        Assert.That(mismatches, Is.Empty);
    }

    [Test]
    public void VTimeZone_DublinWinterOffsetIsZero()
    {
        var vtz = VTimeZone.FromDateTimeZone("Europe/Dublin", new DateTime(2024, 1, 1), false);
        var gmt = vtz.TimeZoneInfos.Single(x => x.TimeZoneName == "GMT");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(gmt.OffsetFrom?.Offset, Is.EqualTo(TimeSpan.FromHours(1)));
            Assert.That(gmt.OffsetTo?.Offset, Is.EqualTo(TimeSpan.Zero));
        }
    }

    [TestCase(2024, 2, 29, false)]
    [TestCase(2024, 2, 29, true)]
    [TestCase(1904, 2, 29, true)]
    public void VTimeZone_LeapDayEarliestDateIsSupported(int year, int month, int day, bool includeHistoricalData)
    {
        var vtz = VTimeZone.FromDateTimeZone("America/New_York", new DateTime(year, month, day), includeHistoricalData);

        Assert.That(vtz.TimeZoneInfos, Is.Not.Empty);
    }

    [TestCase("DTSTART;TZID=Australia/Sydney:20240101T090000", "20240104T220000Z", 5)]
    [TestCase("DTSTART;TZID=Australia/Sydney:20240101T090000", "20240104T215959Z", 4)]
    [TestCase("DTSTART;TZID=America/New_York:20240101T090000", "20240105T140000Z", 5)]
    [TestCase("DTSTART;TZID=America/New_York:20240101T090000", "20240105T100000Z", 4)]
    [TestCase("DTSTART:20240101T090000Z", "20240105T090000Z", 5)]
    [TestCase("DTSTART:20240101T090000", "20240105T090000", 5)]
    [TestCase("DTSTART;TZID=Australia/Sydney:20240101T090000", "20240105T090000", 5)]
    [TestCase("DTSTART;TZID=Australia/Sydney:20240101T090000", "20240105", 4)]
    public void Until_BoundsOccurrences(string dtStart, string until, int expectedCount)
    {
        var cal = Load(WrapInEvent($"{dtStart}\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;UNTIL={until}\r\n"));

        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.EqualTo(expectedCount));
    }

    [TestCase("DTSTART;TZID=Australia/Sydney:20240104T153000\r\nDURATION:PT1H", "RRULE:FREQ=WEEKLY;UNTIL=20240125T135959Z")]
    [TestCase("DTSTART;VALUE=DATE:20240104\r\nDTEND;VALUE=DATE:20240105", "RRULE:FREQ=WEEKLY;UNTIL=20240125")]
    public void Until_RoundTripsUnchanged(string start, string rrule)
    {
        var original = Load(WrapInEvent($"{start}\r\n{rrule}\r\n"));
        var serialized = CalendarSerializer.Serialize(original);
        var roundTripped = Load(serialized);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GetLine(serialized, "RRULE"), Is.EqualTo(rrule));
            Assert.That(original.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.EqualTo(4));
            Assert.That(roundTripped.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.EqualTo(4));
        }
    }

    [TestCase("RECURRENCE-ID:00010101T000000")]
    [TestCase("RECURRENCE-ID:00010101T000000Z")]
    [TestCase("RECURRENCE-ID;VALUE=DATE:00010101")]
    public void RecurrenceId_MinValueIsTreatedAsMissing(string line)
    {
        var cal = Load(WrapInEvent($"DTSTART:20240104T100000Z\r\n{line}\r\n"));

        Assert.That(cal.Events[0].RecurrenceIdentifier, Is.Null);
    }

    [Test]
    public void RecurrenceId_RealValueIsKept()
    {
        var cal = Load(WrapInEvent("DTSTART:20240104T100000Z\r\nRECURRENCE-ID:20240104T100000Z\r\n"));

        Assert.That(cal.Events[0].RecurrenceIdentifier?.StartTime, Is.EqualTo(new CalDateTime(2024, 1, 4, 10, 0, 0, "UTC")));
    }

    [Test]
    public void MultipleRRules_LoadAndEvaluateWithoutThrowing()
    {
        var cal = Load(WrapInEvent(
            "DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=3\r\nRRULE:FREQ=WEEKLY;COUNT=2\r\n"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Events[0].RecurrenceRule, Is.Not.Null);
            Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.GreaterThan(0));
        }
    }

    [Test]
    public void ExRule_LoadsAndEvaluatesWithoutThrowing()
    {
        var cal = Load(WrapInEvent(
            "DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=5\r\nEXRULE:FREQ=DAILY;INTERVAL=2;COUNT=2\r\n"));

        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.GreaterThan(0));
    }

    [TestCase("America/New_York")]
    [TestCase("Europe/Berlin")]
    [TestCase("America/Phoenix")]
    public void VTimeZone_WithoutHistoricalDataStaysSmall(string tzId)
    {
        var vtz = VTimeZone.FromDateTimeZone(tzId, new DateTime(2024, 1, 1), false);

        Assert.That(vtz.TimeZoneInfos, Has.Count.LessThanOrEqualTo(2));
    }

    [Test]
    public void Events_RemovingAnOverrideKeepsTheSeriesMaster()
    {
        var cal = Load(
            "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:test\r\n"
            + "BEGIN:VEVENT\r\nUID:series\r\nDTSTAMP:20240101T000000Z\r\nDTSTART:20240101T090000Z\r\nSUMMARY:Master\r\nRRULE:FREQ=DAILY;COUNT=5\r\nEND:VEVENT\r\n"
            + "BEGIN:VEVENT\r\nUID:series\r\nDTSTAMP:20240101T000000Z\r\nDTSTART:20240103T100000Z\r\nSUMMARY:Override\r\nRECURRENCE-ID:20240103T090000Z\r\nEND:VEVENT\r\n"
            + "END:VCALENDAR\r\n");

        var master = cal.Events.Single(e => e.RecurrenceIdentifier == null);
        var overrideEvent = cal.Events.Single(e => e.RecurrenceIdentifier != null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(overrideEvent, Is.Not.EqualTo(master));
            Assert.That(cal.Events.Contains(overrideEvent), Is.True);
        }

        cal.Events.Remove(overrideEvent);

        Assert.That(cal.Events.Single().Summary, Is.EqualTo("Master"));
    }

    [Test]
    public void EmptyListProperty_IsNotWritten()
    {
        var cal = Load(WrapInEvent("DTSTART:20240104T100000Z\r\n"));
        cal.Events[0].Categories = new System.Collections.Generic.List<string>();
        cal.Events[0].Resources = new System.Collections.Generic.List<string>();

        var serialized = CalendarSerializer.Serialize(cal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Not.Contain("CATEGORIES"));
            Assert.That(serialized, Does.Not.Contain("RESOURCES"));
            Assert.That(Load(serialized).Events, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void ExceptionDates_OnSeparateLinesCanBeFoundAndRemoved()
    {
        var cal = Load(WrapInEvent(
            "DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=5\r\nEXDATE:20240102T090000Z\r\nEXDATE:20240104T090000Z\r\n"));
        var exceptions = cal.Events[0].ExceptionDates;
        var second = new CalDateTime(2024, 1, 4, 9, 0, 0, "UTC");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exceptions.Contains(second), Is.True);
            Assert.That(exceptions.Remove(second), Is.True);
            Assert.That(exceptions.GetAllDates().Count(), Is.EqualTo(1));
            Assert.That(CalendarSerializer.Serialize(cal).Split(["\r\n"], StringSplitOptions.None).Count(l => l.StartsWith("EXDATE", StringComparison.Ordinal)), Is.EqualTo(1));
        }
    }

    [Test]
    public void ExceptionDates_AddAsOwnLineWritesOneLinePerDate()
    {
        var cal = Load(WrapInEvent("DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=5\r\n"));
        var exceptions = cal.Events[0].ExceptionDates;

        exceptions.AddAsOwnLine(new CalDateTime(2024, 1, 2, 9, 0, 0, "UTC"));
        exceptions.AddAsOwnLine(new CalDateTime(2024, 1, 4, 9, 0, 0, "UTC"));
        exceptions.AddAsOwnLine(new CalDateTime(2024, 1, 4, 9, 0, 0, "UTC"));

        var lines = CalendarSerializer.Serialize(cal).Split(["\r\n"], StringSplitOptions.None).Where(l => l.StartsWith("EXDATE", StringComparison.Ordinal)).ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(lines, Is.EqualTo(new[] { "EXDATE:20240102T090000Z", "EXDATE:20240104T090000Z" }));
            Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Take(50).Count(), Is.EqualTo(3));
        }
    }

    [Test]
    public void ExceptionDates_AddRangeAsOwnLinesSkipsExistingDates()
    {
        var cal = Load(WrapInEvent("DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=5\r\nEXDATE:20240102T090000Z\r\n"));

        cal.Events[0].ExceptionDates.AddRangeAsOwnLines([
            new CalDateTime(2024, 1, 2, 9, 0, 0, "UTC"),
            new CalDateTime(2024, 1, 4, 9, 0, 0, "UTC"),
            new CalDateTime(2024, 1, 4, 9, 0, 0, "UTC")
        ]);

        var lines = CalendarSerializer.Serialize(cal).Split(["\r\n"], StringSplitOptions.None).Where(l => l.StartsWith("EXDATE", StringComparison.Ordinal)).ToList();
        Assert.That(lines, Is.EqualTo(new[] { "EXDATE:20240102T090000Z", "EXDATE:20240104T090000Z" }));
    }

    [Test, CancelAfter(5000)]
    public void ExceptionDates_AddRangeAsOwnLinesIsLinear()
    {
        var cal = Load(WrapInEvent("DTSTART:20240101T090000Z\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY\r\n"));
        var dates = Enumerable.Range(0, 40_000).Select(i => CalDateTime.FromDateTime(new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc).AddDays(i))).ToList();

        cal.Events[0].ExceptionDates.AddRangeAsOwnLines(dates);

        Assert.That(cal.Events[0].ExceptionDates.GetAllDates().Count(), Is.EqualTo(40_000));
    }

    [TestCase("SUMMARY:Every other month, on Monday and Tuesday", "Every other month, on Monday and Tuesday")]
    [TestCase("SUMMARY:Escaped\\, and plain, commas", "Escaped, and plain, commas")]
    [TestCase("SUMMARY:Trailing,", "Trailing,")]
    public void UnescapedCommaInSingleText_IsKept(string line, string expected)
    {
        var cal = Load(WrapInEvent($"DTSTART:20240104T100000Z\r\n{line}\r\nLOCATION:Room 1, Building 2\r\nX-CUSTOM:a,b\r\nCATEGORIES:One,Two\r\n"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Events[0].Summary, Is.EqualTo(expected));
            Assert.That(cal.Events[0].Location, Is.EqualTo("Room 1, Building 2"));
            Assert.That(cal.Events[0].Properties["X-CUSTOM"]?.Value, Is.EqualTo("a,b"));
            Assert.That(cal.Events[0].Categories, Is.EqualTo(new[] { "One", "Two" }));
        }
    }

    [TestCase("vCalendar", "vEvent")]
    [TestCase("VCALENDAR", "vevent")]
    public void ComponentNames_AreCaseInsensitive(string calendarName, string eventName)
    {
        var cal = Load($"BEGIN:{calendarName}\r\nVERSION:2.0\r\nBEGIN:{eventName}\r\nUID:case\r\nDTSTART:20240104T100000Z\r\nEND:{eventName}\r\nEND:{calendarName}\r\n");

        Assert.That(cal.Events.Single().Uid, Is.EqualTo("case"));
    }

    [TestCase("ORGANIZER;CN=\"Luis Sanchez\":luis.sanchez@example.com", "ORGANIZER")]
    [TestCase("CREATED:00001231T000000Z", "CREATED")]
    [TestCase("LAST-MODIFIED:1234", "LAST-MODIFIED")]
    public void UnreadableValue_DropsOnlyThatProperty(string line, string name)
    {
        var cal = Load(WrapInEvent($"DTSTART:20240104T100000Z\r\n{line}\r\nSUMMARY:Still here\r\n"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Events[0].Properties.ContainsKey(name), Is.False);
            Assert.That(cal.Events[0].Summary, Is.EqualTo("Still here"));
            Assert.That(cal.Events[0].DtStart, Is.EqualTo(new CalDateTime(2024, 1, 4, 10, 0, 0, "UTC")));
        }
    }

    [Test]
    public void UnreadableValue_ThrowsWhenParsingStrictly()
    {
        var ics = WrapInEvent("DTSTART:20240104T100000Z\r\nCREATED:00001231T000000Z\r\n");

        Assert.That(() => CalendarSerializer.Deserialize<Calendar>(ics, new CalendarSerializerOptions { StrictParsing = true }),
            Throws.TypeOf<System.Runtime.Serialization.SerializationException>());
    }
}
