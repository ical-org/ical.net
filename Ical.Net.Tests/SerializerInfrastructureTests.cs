//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.IO;
using System.Text;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using Ical.Net.Serialization.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class SerializerInfrastructureTests
{
    [Test]
    public void IntegerRoundTrip()
    {
        var serializer = new IntegerSerializer();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serializer.TargetType, Is.EqualTo(typeof(int)));
            Assert.That(serializer.SerializeToString(42), Is.EqualTo("42"));
            Assert.That(serializer.SerializeToString("x"), Is.Null);
            Assert.That(serializer.Deserialize(new StringReader("42")), Is.EqualTo(42));
            Assert.That(serializer.Deserialize(new StringReader("x")), Is.Null);
        }
    }

    [Test]
    public void OrganizerRoundTrip()
    {
        var serializer = new OrganizerSerializer();
        var organizer = (Organizer) serializer.Deserialize(new StringReader("a@example.com"))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(organizer.Value, Is.EqualTo(new Uri("mailto:a@example.com")));
            Assert.That(serializer.SerializeToString(organizer), Is.EqualTo("mailto:a@example.com"));
            Assert.That(serializer.SerializeToString(new Organizer()), Is.Null);
            Assert.That(serializer.Deserialize((TextReader?) null), Is.Null);
        }
    }

    [Test]
    public void AttachmentRoundTrip()
    {
        var serializer = new AttachmentSerializer();
        var binary = new Attachment(Encoding.UTF8.GetBytes("hello"));
        var encoded = serializer.SerializeToString(binary)!;

        var property = new CalendarProperty("ATTACH");
        property.Parameters.Set("VALUE", "BINARY");
        property.Parameters.Set("ENCODING", "BASE64");
        var context = new SerializationContext();
        context.Push(property);
        var decoded = new AttachmentSerializer(context).Deserialize(encoded)!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encoded, Is.EqualTo("aGVsbG8="));
            Assert.That(decoded.ToString(), Is.EqualTo("hello"));
            Assert.That(serializer.SerializeToString(new Attachment(new Uri("http://example.com/a"))), Is.EqualTo("http://example.com/a"));
            Assert.That(serializer.SerializeToString(new Attachment()), Is.Null);
            Assert.That(serializer.SerializeToString("x"), Is.Null);
#pragma warning disable CS0618
            Assert.That(new Attachment("http://example.com/a").Uri, Is.EqualTo(new Uri("http://example.com/a")));
            Assert.That(new Attachment("").Uri, Is.Null);
#pragma warning restore CS0618
        }
    }

    [Test]
    public void SerializerBaseServicesAndStreams()
    {
        var serializer = new IntegerSerializer(new SerializationContext());
        serializer.SetService("name", "value");
        serializer.SetService(new StringBuilder());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serializer.GetService("name"), Is.EqualTo("value"));
            Assert.That(serializer.GetService(typeof(StringBuilder)), Is.TypeOf<StringBuilder>());
            Assert.That(serializer.Deserialize(new MemoryStream(Encoding.UTF8.GetBytes("7")), Encoding.UTF8), Is.EqualTo(7));
        }

        serializer.RemoveService("name");
        serializer.RemoveService(typeof(StringBuilder));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => serializer.GetService("name"), Throws.ArgumentException);
            Assert.That(() => serializer.GetService(typeof(StringBuilder)), Throws.ArgumentException);
        }
    }

    [Test]
    public void ObsoleteCalendarAndComponentSerializers()
    {
        var calendar = new Calendar();
        calendar.Events.Add(new CalendarEvent { Uid = "1" });
        var componentSerializer = new ComponentSerializer();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(new CalendarSerializer(calendar).SerializeToString(), Does.StartWith("BEGIN:VCALENDAR").And.Contain("BEGIN:VEVENT"));
            Assert.That(new CalendarSerializer().Deserialize(new StringReader("")), Is.Null);
            Assert.That(componentSerializer.TargetType, Is.EqualTo(typeof(CalendarComponent)));
            Assert.That(componentSerializer.SerializeToString("x"), Is.Null);
            Assert.That(componentSerializer.Deserialize(new StringReader("")), Is.Null);
        }
    }
}
