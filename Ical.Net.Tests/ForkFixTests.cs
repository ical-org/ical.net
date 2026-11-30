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
}
