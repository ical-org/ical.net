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

    private static IEnumerable<TestCaseData> DeserializeDurationTestCases()
    {
        yield return new TestCaseData("P1D").Returns(new Duration(days: 1));
        yield return new TestCaseData("p1dt2h").Returns(new Duration(days: 1, hours: 2));
        yield return new TestCaseData("+PT1H").Returns(new Duration(hours: 1));
        yield return new TestCaseData("-P1W").Returns(new Duration(weeks: -1));
        yield return new TestCaseData("P").Returns(new Duration());
        yield return new TestCaseData("PT").Returns(new Duration());
        yield return new TestCaseData("P1DT").Returns(new Duration(days: 1));
        yield return new TestCaseData("").Returns(null);
        yield return new TestCaseData("P1W1D").Returns(null);
        yield return new TestCaseData("P1H").Returns(null);
        yield return new TestCaseData(" P1D").Returns(null);
        yield return new TestCaseData("PT1S1M").Returns(null);
    }

    [Test, TestCaseSource(nameof(DeserializeDurationTestCases))]
    public Duration? DeserializeDuration(string value)
    {
        var result = (Duration?) new DurationSerializer().Deserialize(new StringReader(value));
        Assert.That(Duration.Parse(value), Is.EqualTo(result));
        return result;
    }

    [TestCase("PT2147483648S")]
    [TestCase("P99999999999D")]
    public void DeserializeDuration_Overflow_Throws(string value)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => new DurationSerializer().Deserialize(new StringReader(value)), Throws.InstanceOf<FormatException>());
            Assert.That(() => Duration.Parse(value), Throws.InstanceOf<FormatException>());
        });
    }

    [TestCase("FREQ=DAILY;;COUNT=3", ExpectedResult = "FREQ=DAILY;COUNT=3")]
    [TestCase("freq=weekly;byday=mo,-1fr;wkst=su", ExpectedResult = "FREQ=WEEKLY;WKST=SU;BYDAY=MO,-1FR")]
    [TestCase("FREQ=MONTHLY;INTERVAL=2;BYMONTHDAY=-31,31;BYSETPOS=-366", ExpectedResult = "FREQ=MONTHLY;INTERVAL=2;BYMONTHDAY=-31,31;BYSETPOS=-366")]
    [TestCase("FREQ=DAILY;UNTIL=20250101T000000Z", ExpectedResult = "FREQ=DAILY;UNTIL=20250101T000000Z")]
    [TestCase("FREQ=DAILY;UNTIL=20250101", ExpectedResult = "FREQ=DAILY;UNTIL=20250101")]
    [TestCase("FREQ=DAILY;UNTIL=invalid", ExpectedResult = "FREQ=DAILY")]
    public string? DeserializeRecurrenceRule(string value)
        => new RecurrenceRuleSerializer().Deserialize(new StringReader(value))?.ToString();

    [TestCase("COUNT=3")]
    [TestCase("FREQ=FOO")]
    [TestCase("FREQ=DAILY;X=1")]
    [TestCase("FREQ=DAILY;COUNT")]
    [TestCase("FREQ=DAILY;COUNT=1=2")]
    [TestCase("FREQ=DAILY;COUNT=x")]
    [TestCase("FREQ=DAILY;COUNT=0")]
    [TestCase("FREQ=DAILY;COUNT=1;UNTIL=20250101")]
    [TestCase("FREQ=DAILY;BYHOUR=24")]
    [TestCase("FREQ=DAILY;BYMONTH=0")]
    [TestCase("FREQ=DAILY;BYDAY=XX")]
    [TestCase("FREQ=DAILY;WKST=XX")]
    public void DeserializeRecurrenceRule_Invalid_Throws(string value)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => new RecurrenceRuleSerializer().Deserialize(new StringReader(value)), Throws.Exception);
            Assert.That(() => RecurrenceRule.Parse(value), Throws.Exception);
        });
    }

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
}
