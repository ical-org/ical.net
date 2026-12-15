//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.IO;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using Ical.Net.Serialization.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class DataTypeSerializerTests
{
    private static IEnumerable<TestCaseData> DurationTestCases()
    {
        yield return new TestCaseData(new Duration()).Returns("P0D");
        yield return new TestCaseData(new Duration(weeks: 2)).Returns("P2W");
        yield return new TestCaseData(new Duration(days: 1, hours: 2, minutes: 3, seconds: 4)).Returns("P1DT2H3M4S");
        yield return new TestCaseData(new Duration(days: -10, minutes: -30)).Returns("-P10DT30M");
        yield return new TestCaseData(new Duration(seconds: int.MaxValue)).Returns("PT2147483647S");
    }

    [Test, TestCaseSource(nameof(DurationTestCases))]
    public string? SerializeDuration(Duration value)
        => new DurationSerializer().SerializeToString(value);

    [TestCase(5, 30, 0, ExpectedResult = "+0530")]
    [TestCase(-5, -30, 0, ExpectedResult = "-0530")]
    [TestCase(0, 0, 0, ExpectedResult = "+0000")]
    [TestCase(-1, -2, -3, ExpectedResult = "-010203")]
    public string? SerializeUtcOffset(int hours, int minutes, int seconds)
        => new UtcOffsetSerializer().SerializeToString(new UtcOffset(new TimeSpan(hours, minutes, seconds)));

    [Test]
    public void SerializePeriod()
    {
        var start = new CalDateTime(2025, 1, 2, 3, 4, 5, CalDateTime.UtcTzId);
        var serializer = new PeriodSerializer();

        Assert.Multiple(() =>
        {
            Assert.That(serializer.SerializeToString(new Period(start, Duration.FromHours(1))), Is.EqualTo("20250102T030405Z/PT1H"));
            Assert.That(serializer.SerializeToString(new Period(start, new CalDateTime(2025, 1, 2, 4, 4, 5, CalDateTime.UtcTzId))), Is.EqualTo("20250102T030405Z/20250102T040405Z"));
        });
    }

    [TestCase("Europe/Vienna", ExpectedResult = "TZID=Europe/Vienna")]
    [TestCase("a;b", ExpectedResult = "TZID=\"a;b\"")]
    [TestCase("a\"b", ExpectedResult = "TZID=ab")]
    public string? SerializeParameter(string value)
        => new ParameterSerializer().SerializeToString(new CalendarParameter("TZID", value));

    [Test]
    public void StatusCodeRoundTrip()
    {
        var serializer = new StatusCodeSerializer();
        var code = (StatusCode) serializer.Deserialize(new StringReader("2.0.1"))!;

        Assert.Multiple(() =>
        {
            Assert.That(code.Parts, Is.EqualTo(new[] { 2, 0, 1 }));
            Assert.That(code.Tertiary, Is.EqualTo(1));
            Assert.That(serializer.SerializeToString(code), Is.EqualTo("2.0.1"));
            Assert.That(code.ToString(), Is.EqualTo("2.0.1"));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
            Assert.That(serializer.Deserialize(new StringReader("x.y")), Is.Null);
        });
    }

    [Test]
    public void RequestStatusRoundTrip()
    {
        var serializer = new RequestStatusSerializer();
        var status = (RequestStatus) serializer.Deserialize(new StringReader("3.1;Invalid property value;DTSTART:96-Apr-01"))!;

        Assert.Multiple(() =>
        {
            Assert.That(status.StatusCode!.Primary, Is.EqualTo(3));
            Assert.That(status.StatusCode.Secondary, Is.EqualTo(1));
            Assert.That(status.Description, Is.EqualTo("Invalid property value"));
            Assert.That(status.ExtraData, Is.EqualTo("DTSTART:96-Apr-01"));
            Assert.That(serializer.SerializeToString(status), Is.EqualTo("3.1;Invalid property value;DTSTART:96-Apr-01"));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
            Assert.That(serializer.Deserialize(new StringReader("2.0")), Is.Null);
        });

        var copy = new RequestStatus();
        copy.CopyFrom(status);
        Assert.Multiple(() =>
        {
            Assert.That(copy, Is.EqualTo(status));
            Assert.That(copy.GetHashCode(), Is.EqualTo(status.GetHashCode()));
            Assert.That(copy, Is.Not.EqualTo(new RequestStatus { StatusCode = new StatusCode([2, 0]), Description = "Success" }));
            Assert.That(copy.Equals(null), Is.False);
        });
    }

    [Test]
    public void TriggerRoundTrip()
    {
        var serializer = new TriggerSerializer();
        var relative = (Trigger) serializer.Deserialize(new StringReader("-PT15M"))!;
        var absolute = new Trigger { DateTime = new CalDateTime(2025, 1, 2, 3, 4, 5, CalDateTime.UtcTzId) };
        absolute.Parameters.Set("VALUE", "DATE-TIME");

        Assert.Multiple(() =>
        {
            Assert.That(relative.IsRelative, Is.True);
            Assert.That(relative.Duration, Is.EqualTo(Duration.FromMinutes(-15)));
            Assert.That(serializer.SerializeToString(relative), Is.EqualTo("-PT15M"));
            Assert.That(serializer.SerializeToString(absolute), Is.EqualTo("20250102T030405Z"));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
        });
    }

    [TestCase("MO", null, DayOfWeek.Monday)]
    [TestCase("+2TU", 2, DayOfWeek.Tuesday)]
    [TestCase("-1SU", -1, DayOfWeek.Sunday)]
    public void WeekDayRoundTrip(string value, int? offset, DayOfWeek day)
    {
        var serializer = new WeekDaySerializer();
        var weekDay = (WeekDay) serializer.Deserialize(new StringReader(value))!;

        Assert.Multiple(() =>
        {
            Assert.That(weekDay.Offset, Is.EqualTo(offset));
            Assert.That(weekDay.DayOfWeek, Is.EqualTo(day));
            Assert.That(serializer.SerializeToString(weekDay), Is.EqualTo(value.TrimStart('+')));
        });
    }

    [Test]
    public void UriRoundTrip()
    {
        var serializer = new UriSerializer();
        var uri = (Uri) serializer.Deserialize(new StringReader("mailto:a@example.com"))!;

        Assert.Multiple(() =>
        {
            Assert.That(uri.Scheme, Is.EqualTo("mailto"));
            Assert.That(serializer.SerializeToString(uri), Is.EqualTo("mailto:a@example.com"));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
        });
    }

    [Test]
    public void GeographicLocationRoundTrip()
    {
        var serializer = new GeographicLocationSerializer();
        var location = (GeographicLocation) serializer.Deserialize(new StringReader("37.386013;-122.082932"))!;

        Assert.Multiple(() =>
        {
            Assert.That(location.Latitude, Is.EqualTo(37.386013));
            Assert.That(location.Longitude, Is.EqualTo(-122.082932));
            Assert.That(serializer.SerializeToString(location), Is.EqualTo("37.386013;-122.082932"));
            Assert.That(serializer.Deserialize(" "), Is.Null);
            Assert.That(serializer.Deserialize("1;2;3"), Is.Null);
            Assert.That(serializer.SerializeToString("x"), Is.Null);
        });
    }

    [TestCase(FreeBusyStatus.Free, "FREE")]
    [TestCase(FreeBusyStatus.BusyTentative, "BUSY-TENTATIVE")]
    [TestCase(FreeBusyStatus.BusyUnavailable, "BUSY-UNAVAILABLE")]
    [TestCase(FreeBusyStatus.Busy, null)]
    public void FreeBusyEntrySetsFbType(FreeBusyStatus status, string? fbType)
    {
        var period = new Period(new CalDateTime(2025, 1, 2, 3, 0, 0, CalDateTime.UtcTzId), Duration.FromHours(1));
        var entry = new FreeBusyEntry(period, status);

        var serialized = new FreeBusyEntrySerializer().SerializeToString(entry);

        Assert.Multiple(() =>
        {
            Assert.That(serialized, Is.EqualTo("20250102T030000Z/PT1H"));
            Assert.That(entry.Parameters.Get("FBTYPE"), Is.EqualTo(fbType));
        });
    }

    [Test]
    public void EnumRoundTrip()
    {
        var serializer = new EnumSerializer(typeof(FreeBusyStatus));

        Assert.Multiple(() =>
        {
            Assert.That(serializer.TargetType, Is.EqualTo(typeof(FreeBusyStatus)));
            Assert.That(serializer.SerializeToString(FreeBusyStatus.Free), Is.EqualTo("Free"));
            Assert.That(serializer.Deserialize(new StringReader("BUSY-TENTATIVE")), Is.EqualTo(FreeBusyStatus.BusyTentative));
            Assert.That(serializer.Deserialize(new StringReader("unknown")), Is.EqualTo("unknown"));
        });
    }
}
