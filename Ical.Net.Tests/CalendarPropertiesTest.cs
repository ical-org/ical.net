//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture(SerializerVersion.Current)]
[TestFixture(SerializerVersion.Obsolete)]
public class CalendarPropertiesTest(SerializerVersion serializerVersion)
{
    private readonly SerializerSwitch _serializerSwitch = new(serializerVersion);

    [Test]
    public void AddPropertyShouldNotIncludePropertyNameInValue()
    {
        const string propName = "X-WR-CALNAME";
        const string propValue = "Testname";

        var iCal = new Calendar();
        iCal.AddProperty(propName, propValue);

        var result = _serializerSwitch.Serialize(iCal);

        var lines = result.Split(new[] { SerializationConstants.LineBreak }, StringSplitOptions.None);
        var propLine = lines.FirstOrDefault(x => x.StartsWith("X-WR-CALNAME:"));
        Assert.That(propLine, Is.EqualTo($"{propName}:{propValue}"));
    }

    [Test]
    public void PropertySerialization()
    {
        const string propValue =
            """<html><body>BodyText</body></html>""";
        var start = DateTime.UtcNow;
        var end = start.AddHours(1);
        var @event = new CalendarEvent
        {
            Start = CalDateTime.FromDateTime(start),
            End = CalDateTime.FromDateTime(end),
            Description = "This is a description",
        };
        var property = new CalendarProperty("X-ALT-DESC", propValue);
        // Parameters most not be part of the value
        property.Parameters.Add("FMTTYPE", "text/html");
        var property2 = new CalendarProperty("ATTENDEE", "mailto:janedoe@example.com");
        property2.Parameters.Add("MEMBER", "mailto:projectA@example.com,mailto:projectB@example.com");
        @event.Properties.Add(property2);
        @event.AddProperty(property);
        var calendar = new Calendar();
        calendar.Events.Add(@event);

        var serialized = _serializerSwitch.Serialize(calendar);
        Assert.That(serialized, Does.Contain($"X-ALT-DESC;FMTTYPE=text/html:{propValue}"),
            "Parameter and value should get serialized standard compliant");
    }

    [Test]
    public void PropertyDeserialization()
    {
        var ics = """
                  BEGIN:VCALENDAR
                  PRODID:-//github.com/ical-org/ical.net//NONSGML ical.net 5.0.0.0//EN
                  VERSION:2.0
                  BEGIN:VEVENT
                  DESCRIPTION:This is a description
                  DTEND:20250518T145922Z
                  DTSTAMP:20250518T135922Z
                  DTSTART:20250518T135922Z
                  SEQUENCE:0
                  UID:8f7aa9fc-e9d7-4276-8bf6-915dfe168f0d
                  X-ALT-DESC;FMTTYPE=text/html:<html><body>BodyText</body></html>
                  X-PROJECTS;PROP=name;PRIO=high:ProjectA\,ProjectB
                  END:VEVENT
                  END:VCALENDAR
                  """;
        var calendar = _serializerSwitch.Deserialize<Calendar>(ics)!;
        var calEvent = calendar.Events.First();
        var propDescription = calEvent.Properties.FirstOrDefault(x => x.Name == "X-ALT-DESC")!;
        var propProjects = calEvent.Properties.FirstOrDefault(x => x.Name == "X-PROJECTS")!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(propDescription.Parameters, Has.Count.EqualTo(1));
            Assert.That(propDescription.Value, Is.EqualTo("<html><body>BodyText</body></html>"));
            Assert.That(propDescription.Parameters.FirstOrDefault(p => p.Name == "FMTTYPE")!.Value, Is.EqualTo("text/html"));

            Assert.That(propProjects.Parameters, Has.Count.EqualTo(2), "Parameter list should have 2 elements");
            Assert.That(propProjects.Value, Is.EqualTo("ProjectA,ProjectB"));
            Assert.That(propProjects.Parameters.FirstOrDefault(p => p.Name == "PROP")!.Value!.ToString(), Is.EqualTo("name"));
            Assert.That(propProjects.Parameters.FirstOrDefault(p => p.Name == "PRIO")!.Value!.ToString(), Is.EqualTo("high"));
        }
    }

    [Test]
    public void PropertySetValueMustAllowNull()
    {
        var property = new CalendarProperty();
        Assert.DoesNotThrow(() => property.SetValue(null));
    }

    [Test]
    public void CopiedPropertyWithoutParametersHasWorkingCollections()
    {
        var copy = new CalendarProperty("X-TEST", "value").Copy<CalendarProperty>()!;

        copy.AddParameter("X-PARAM", "a");
        var child = new CalendarObject("X-CHILD");
        copy.Children.Add(child);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(copy.Parameters.Get("X-PARAM"), Is.EqualTo("a"));
            Assert.That(copy.Children, Has.Count.EqualTo(1));
            Assert.That(child.Parent, Is.SameAs(copy));
        }
    }

    [Test]
    public void CopiedPropertyDoesNotShareParameters()
    {
        var original = new CalendarProperty("X-TEST", "value");
        original.AddParameter("X-PARAM", "a");

        var copy = original.Copy<CalendarProperty>()!;
        copy.Parameters.Set("X-PARAM", "b");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(original.Parameters.Get("X-PARAM"), Is.EqualTo("a"));
            Assert.That(copy.Parameters.Get("X-PARAM"), Is.EqualTo("b"));
        }
    }

    [Test]
    public void ParametersAreTheSameInstanceOnEachAccess()
    {
        var property = new CalendarProperty("X-TEST");
        Assert.That(property.Parameters, Is.SameAs(property.Parameters));
        Assert.That(property.Children, Is.SameAs(property.Children));
    }
}
