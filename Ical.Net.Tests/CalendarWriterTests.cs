//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Runtime.Serialization;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class CalendarWriterTests
{
    private static Calendar CreateCalendar(CalendarEvent calendarEvent)
    {
        var calendar = new Calendar();
        calendar.Events.Add(calendarEvent);
        return calendar;
    }

    private static CalendarEvent CreateEventWithOrganizer(string commonName)
        => new() { Organizer = new() { Value = new("mailto:organizer@example.com"), CommonName = commonName } };

    private static CalendarEvent RoundTrip(CalendarEvent calendarEvent, out string serialized)
    {
        serialized = CalendarSerializer.Serialize(CreateCalendar(calendarEvent));
        return CalendarSerializer.Deserialize<Calendar>(serialized).Events[0]!;
    }

    [TestCase("Bob \"B\" Smith", "CN=Bob ^'B^' Smith:")]
    [TestCase("\"Bob\" Smith", "CN=^'Bob^' Smith:")]
    [TestCase("\"Smith, Bob\"", "CN=\"^'Smith, Bob^'\":")]
    [TestCase("a^b", "CN=a^^b:")]
    [TestCase("a^nb^'c", "CN=a^^nb^^'c:")]
    [TestCase("a\nb", "CN=a^nb:")]
    public void ParameterValue_SpecialCharacters_RoundTrip(string value, string expected)
    {
        var result = RoundTrip(CreateEventWithOrganizer(value), out var serialized);

        Assert.Multiple(() =>
        {
            Assert.That(serialized, Does.Contain(expected));
            Assert.That(result.Organizer!.CommonName, Is.EqualTo(value));
        });
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void ParameterValue_LineBreak_StaysInValue(string lineBreak)
    {
        var value = $"Bob\":mailto:a@b.c{lineBreak}ATTENDEE:mailto:x@y.z{lineBreak}X-A;P=\"z";

        var result = RoundTrip(CreateEventWithOrganizer(value), out _);

        Assert.Multiple(() =>
        {
            Assert.That(result.Attendees, Is.Empty);
            Assert.That(result.Properties.ContainsKey("X-A"), Is.False);
            // All line breaks are read as \n, same as TEXT values
            Assert.That(result.Organizer!.CommonName, Is.EqualTo(value.Replace(lineBreak, "\n")));
        });
    }

    [TestCase("Bob Smith", "CN=Bob Smith:")]
    [TestCase("Smith, Bob", "CN=\"Smith, Bob\":")]
    [TestCase("Zażółć 日本 😀", "CN=Zażółć 日本 😀:")]
    public void ParameterValue_OrdinaryValue_IsUnchanged(string value, string expected)
    {
        var result = RoundTrip(CreateEventWithOrganizer(value), out var serialized);

        Assert.Multiple(() =>
        {
            Assert.That(serialized, Does.Contain(expected));
            Assert.That(result.Organizer!.CommonName, Is.EqualTo(value));
        });
    }

    [TestCase("a^^b", "a^b")]
    [TestCase("a^nb", "a\nb")]
    [TestCase("^'a^'", "\"a\"")]
    [TestCase("a^^nb", "a^nb")]
    [TestCase("a^xb", "a^xb")]
    [TestCase("a^Nb", "a^Nb")]
    [TestCase("a^", "a^")]
    [TestCase("\"a^';b\"", "a\";b")]
    public void ParameterValue_CaretSequences_AreDecoded(string encoded, string expected)
    {
        var calendar = CalendarSerializer.Deserialize<Calendar>(
            $"BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nORGANIZER;CN={encoded}:mailto:a@example.com\r\n"
            + "END:VEVENT\r\nEND:VCALENDAR\r\n");

        Assert.That(calendar.Events[0]!.Organizer!.CommonName, Is.EqualTo(expected));
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void UriValue_LineBreak_Throws(string lineBreak)
    {
        var uri = new Uri($"https://example.com/{lineBreak}ATTENDEE:mailto:x@y.z", UriKind.RelativeOrAbsolute);

        var withUrl = CreateCalendar(new() { Url = uri });

        var withAttachment = new CalendarEvent();
        withAttachment.Attachments.Add(new Attachment { Uri = uri });

        var withOrganizer = new CalendarEvent { Organizer = new Organizer { Value = uri } };

        var withAttendee = new CalendarEvent();
        withAttendee.Attendees.Add(new Attendee(uri));

        Assert.Multiple(() =>
        {
            Assert.That(() => CalendarSerializer.Serialize(withUrl), Throws.TypeOf<SerializationException>());
            Assert.That(() => CalendarSerializer.Serialize(withAttachment), Throws.TypeOf<SerializationException>());
            Assert.That(() => CalendarSerializer.Serialize(withOrganizer), Throws.TypeOf<SerializationException>());
            Assert.That(() => CalendarSerializer.Serialize(withAttendee), Throws.TypeOf<SerializationException>());
        });
    }

    [Test]
    public void UriValue_OrdinaryValue_IsUnchanged()
    {
        var uri = new Uri("https://example.com/ż?q=\"a\"^b,c;d");

        var result = RoundTrip(new() { Url = uri }, out var serialized);

        Assert.Multiple(() =>
        {
            Assert.That(serialized, Does.Contain($"URL:{uri.OriginalString}\r\n"));
            Assert.That(result.Url, Is.EqualTo(uri));
        });
    }

    [Test]
    public void AttendeeUri_WithTextDelimiters_RoundTrips()
    {
        var uri = new Uri("mailto:a,b;c@example.com");
        var calendarEvent = new CalendarEvent();
        calendarEvent.Attendees.Add(new Attendee(uri));

        var result = RoundTrip(calendarEvent, out _);

        Assert.That(result.Attendees[0].Value, Is.EqualTo(uri));
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void StringAttendeeValue_LineBreak_Throws(string lineBreak)
    {
        var calendarEvent = new CalendarEvent();
        calendarEvent.AddProperty("ATTENDEE", $"mailto:a@b.c{lineBreak}X-A:b");

        Assert.That(() => CalendarSerializer.Serialize(calendarEvent), Throws.TypeOf<SerializationException>());
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void ComponentName_LineBreak_Throws(string lineBreak)
    {
        var component = new CalendarComponent($"X-COMPONENT{lineBreak}X-A:b");

        Assert.That(() => CalendarSerializer.Serialize(component), Throws.TypeOf<SerializationException>());
    }
}
