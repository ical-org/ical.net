//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.IO;
using System.Linq;
using System.Text;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NUnit.Framework;

namespace Ical.Net.Tests;

public class ComponentTest
{
    [Test, Category("Components")]
    public void UniqueComponent1()
    {
        var iCal = new Calendar();
        var evt = iCal.Create<CalendarEvent>();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(evt.Uid, Is.Not.Null);
            Assert.That(evt.Created, Is.Null); // We don't want this to be set automatically
            Assert.That(evt.DtStamp, Is.Not.Null);
        }
    }

    private const string _calendarIcs = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:-//test//EN
        X-CUSTOM:value
        BEGIN:VEVENT
        UID:3
        DTSTART:20250101T100000Z
        END:VEVENT
        BEGIN:VTIMEZONE
        TZID:Custom
        END:VTIMEZONE
        END:VCALENDAR
        """;

    [Test, Category("Components")]
#pragma warning disable CS0618
    public void CalendarLoadOverloads()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(Calendar.Load(new MemoryStream(Encoding.UTF8.GetBytes(_calendarIcs)))!.Events, Has.Count.EqualTo(1));
            Assert.That(Calendar.Load(new StringReader(_calendarIcs))!.Events, Has.Count.EqualTo(1));
            Assert.That(Calendar.Load<Calendar>(new MemoryStream(Encoding.UTF8.GetBytes(_calendarIcs)), Encoding.UTF8), Has.Count.EqualTo(1));
            Assert.That(Calendar.Load<Calendar>(_calendarIcs), Has.Count.EqualTo(1));
        }
    }
#pragma warning restore CS0618

    [Test, Category("Components")]
    public void CalendarMergeWith()
    {
        var calendar = new Calendar();
        calendar.Events.Add(new CalendarEvent { Uid = "1" });
        var other = CalendarSerializer.Deserialize<Calendar>(_calendarIcs)!;
        other.Events.Add(new CalendarEvent { Uid = "2" });

        calendar.MergeWith(other);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(calendar.Events.Select(e => e.Uid), Is.EquivalentTo(new[] { "1", "2", "3" }));
            Assert.That(calendar.TimeZones, Has.Count.EqualTo(1));
            Assert.That(calendar.ProductId, Is.EqualTo("-//test//EN"));
            Assert.That(calendar.Properties.Get<string>("X-CUSTOM"), Is.EqualTo("value"));
        }
    }

    [Test, Category("Components")]
    public void CalendarAddTimeZoneOverloads()
    {
        var calendar = new Calendar();
        var tzi = TimeZoneInfo.Utc;

        calendar.AddTimeZone(tzi);
        calendar.AddTimeZone(tzi, new DateTime(2020, 1, 1), false);
        calendar.AddTimeZone("Europe/Berlin");
        calendar.AddLocalTimeZone(new DateTime(2020, 1, 1), false);

        Assert.That(calendar.TimeZones, Has.Count.EqualTo(4));
    }

    [TestCase("BINARY", typeof(byte[]))]
    [TestCase("BOOLEAN", typeof(bool))]
    [TestCase("CAL-ADDRESS", typeof(Uri))]
    [TestCase("DATE", typeof(CalDateTime))]
    [TestCase("DATE-TIME", typeof(CalDateTime))]
    [TestCase("DURATION", typeof(Duration))]
    [TestCase("FLOAT", typeof(double))]
    [TestCase("INTEGER", typeof(int))]
    [TestCase("PERIOD", typeof(Period))]
    [TestCase("RECUR", typeof(RecurrenceRule))]
    [TestCase("TEXT", typeof(string))]
    [TestCase("URI", typeof(Uri))]
    [TestCase("UTC-OFFSET", typeof(UtcOffset))]
    [TestCase("X-OTHER", null)]
    public void CalendarDataTypeValueType(string value, Type? expected)
    {
        var dataType = new Trigger();
        dataType.Parameters.Set("VALUE", value);

        Assert.That(dataType.GetValueType(), Is.EqualTo(expected));
    }

    [Test, Category("Components")]
    public void CalendarDataTypeTimeValueTypeIsNotImplemented()
    {
        var dataType = new Trigger();
        dataType.Parameters.Set("VALUE", "TIME");

        Assert.That(() => dataType.GetValueType(), Throws.TypeOf<NotImplementedException>());
    }

    [Test, Category("Components")]
    public void CalendarDataTypeAssociatedObject()
    {
        var evt = new CalendarEvent();
        var dataType = new Trigger();
        dataType.Parameters.Set("RELATED", "END");

        dataType.AssociatedObject = evt;
        dataType.AssociatedObject = evt;
        dataType.AssociatedObject = null;

        Assert.That(dataType.AssociatedObject, Is.Null);
    }
}
