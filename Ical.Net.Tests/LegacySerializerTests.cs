//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.IO;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using Ical.Net.Serialization.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class LegacySerializerTests
{
    private static SerializationContext ContextFor(ICalendarObject obj)
    {
        var context = new SerializationContext();
        context.Push(obj);
        return context;
    }

    [TestCase("SU", DayOfWeek.Sunday)]
    [TestCase("mo", DayOfWeek.Monday)]
    [TestCase("TU", DayOfWeek.Tuesday)]
    [TestCase("WE", DayOfWeek.Wednesday)]
    [TestCase("TH", DayOfWeek.Thursday)]
    [TestCase("FR", DayOfWeek.Friday)]
    [TestCase("SA", DayOfWeek.Saturday)]
    public void RecurrenceRuleGetDayOfWeek(string value, DayOfWeek expected)
        => Assert.That(RecurrenceRuleSerializer.GetDayOfWeek(value), Is.EqualTo(expected));

    [Test]
    public void RecurrenceRuleRoundTrip()
    {
        var serializer = new RecurrenceRuleSerializer();
        const string rule = "FREQ=MINUTELY;INTERVAL=2;WKST=SU;COUNT=3;BYSECOND=1,2";
        var recur = (RecurrenceRule) serializer.Deserialize(new StringReader(rule))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(recur.FirstDayOfWeek, Is.EqualTo(DayOfWeek.Sunday));
            Assert.That(recur.BySecond, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(serializer.SerializeToString(recur), Is.EqualTo(rule));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
        }
    }

    [TestCase("FREQ=DAILY;COUNT")]
    [TestCase("COUNT=2")]
    [TestCase("XX")]
    public void RecurrenceRuleInvalidFormatThrows(string value)
        => Assert.That(() => new RecurrenceRuleSerializer().Deserialize(new StringReader(value)), Throws.TypeOf<FormatException>());

    [TestCase("FREQ=DAILY;UNKNOWN=1")]
    [TestCase("FREQ=DAILY;COUNT=2;UNTIL=20250101T000000Z")]
    [TestCase("FREQ=DAILY;BYHOUR=25")]
    [TestCase("FREQ=DAILY;BYMONTHDAY=0")]
    public void RecurrenceRuleInvalidValueThrows(string value)
        => Assert.That(() => new RecurrenceRuleSerializer().Deserialize(new StringReader(value)), Throws.TypeOf<ArgumentOutOfRangeException>());

    [Test]
    public void RecurrenceRuleCheckRange()
    {
        var serializer = new RecurrenceRuleSerializer();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => serializer.CheckRange("X", (int?) null, 1, 10), Throws.Nothing);
            Assert.That(() => serializer.CheckRange("X", (int?) 11, 1, 10), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => serializer.CheckRange("X", 0, -1, 1, false), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => RecurrenceRuleSerializer.GetDayOfWeek("XX"), Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }

    [Test]
    public void FreeBusyEntrySerializerFallsBackToPeriod()
    {
        var period = new Period(new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId), Duration.FromHours(1));

        Assert.That(new FreeBusyEntrySerializer().SerializeToString(period), Is.EqualTo("20250101T090000Z/PT1H"));
    }

    [Test]
    public void DataMapSerializerUsesPropertyMapping()
    {
        var mapped = new DataMapSerializer(ContextFor(new CalendarProperty("DTSTART")));
        var unmapped = new DataMapSerializer(ContextFor(new CalendarProperty("X-CUSTOM")));
        var invalid = new DataMapSerializer(ContextFor(new CalendarProperty("DTSTART")));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapped.TargetType, Is.EqualTo(typeof(CalDateTime)));
            Assert.That(mapped.Deserialize(new StringReader("20250101T090000Z")), Is.EqualTo(new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId)));
            Assert.That(mapped.SerializeToString(new CalDateTime(2025, 1, 1, 9, 0, 0, CalDateTime.UtcTzId)), Is.EqualTo("20250101T090000Z"));
            Assert.That(unmapped.Deserialize(new StringReader("text")), Is.EqualTo("text"));
            Assert.That(invalid.Deserialize(new StringReader("not a date")), Is.EqualTo("not a date"));
        }
    }

    [Test]
    public void GenericListSerializerDeserializesIntoList()
    {
        var serializer = new GenericListSerializer(typeof(List<string>))
        {
            SerializationContext = ContextFor(new CalendarProperty("CATEGORIES"))
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serializer.TargetType, Is.EqualTo(typeof(List<object>)));
            Assert.That(serializer.Deserialize(new StringReader("a")), Is.EqualTo(new[] { "a" }));
            Assert.That(new GenericListSerializer(typeof(List<string>)).Deserialize(new StringReader("a")), Is.Null);
            Assert.That(() => serializer.SerializeToString(new List<string>()), Throws.TypeOf<NotImplementedException>());
        }
    }

    [Test]
    public void DataTypeMapperMappings()
    {
        var mapper = new DataTypeMapper();
        var status = new CalendarProperty("STATUS");
        new Todo().Properties.Add(status);

        mapper.AddPropertyMapping(null, typeof(string), false);
        mapper.AddPropertyMapping("X-A", (TypeResolverDelegate?) null, false);
        mapper.AddPropertyMapping("X-A", typeof(int), true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapper.GetPropertyMapping(status), Is.EqualTo(typeof(TodoStatus)));
            Assert.That(mapper.GetPropertyMapping(new CalendarProperty("X-A")), Is.EqualTo(typeof(int)));
            Assert.That(mapper.GetPropertyAllowsMultipleValues(new CalendarProperty("X-A")), Is.True);
            Assert.That(mapper.GetPropertyMapping(new CalendarEvent()), Is.Null);
        }

        mapper.RemovePropertyMapping("X-A");
        Assert.That(mapper.GetPropertyMapping(new CalendarProperty("X-A")), Is.Null);
    }
}
