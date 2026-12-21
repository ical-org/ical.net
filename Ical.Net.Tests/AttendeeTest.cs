//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

[TestFixture]
public class AttendeeTest
{
    internal static CalendarEvent VEventFactory() => new CalendarEvent
    {
        Summary = "Testing",
        Start = new CalDateTime(2010, 3, 25),
        End = new CalDateTime(2010, 3, 26)
    };

    private static readonly IList<Attendee> _attendees = new List<Attendee>
    {
        new Attendee("MAILTO:james@example.com")
        {
            CommonName = "James James",
            Role = ParticipationRole.RequiredParticipant,
            Rsvp = true,
            ParticipationStatus = EventParticipationStatus.Tentative
        },
        new Attendee("MAILTO:mary@example.com")
        {
            CommonName = "Mary Mary",
            Role = ParticipationRole.RequiredParticipant,
            Rsvp = true,
            ParticipationStatus = EventParticipationStatus.Accepted
        }
    }.AsReadOnly();


    /// <summary>
    /// Ensures that attendees can be properly added to an event.
    /// </summary>
    [Test, Category("Attendee")]
    public void Add1Attendee()
    {
        var evt = VEventFactory();
        Assert.That(evt.Attendees.Count, Is.EqualTo(0));

        evt.Attendees.Add(_attendees[0]);
        Assert.That(evt.Attendees, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            //the properties below had been set to null during the Attendees.Add operation in NuGet version 2.1.4
            Assert.That(evt.Attendees[0].Role, Is.EqualTo(ParticipationRole.RequiredParticipant));
            Assert.That(evt.Attendees[0].ParticipationStatus, Is.EqualTo(EventParticipationStatus.Tentative));
        }
    }

    [Test, Category("Attendee")]
    public void Add2Attendees()
    {
        var evt = VEventFactory();
        Assert.That(evt.Attendees.Count, Is.EqualTo(0));

        evt.Attendees.Add(_attendees[0]);
        evt.Attendees.Add(_attendees[1]);
        Assert.That(evt.Attendees, Has.Count.EqualTo(2));
        Assert.That(evt.Attendees[1].Role, Is.EqualTo(ParticipationRole.RequiredParticipant));
    }

    /// <summary>
    /// Ensures that attendees can be properly removed from an event.
    /// </summary>
    [Test, Category("Attendee")]
    public void Remove1Attendee()
    {
        var evt = VEventFactory();
        Assert.That(evt.Attendees.Count, Is.EqualTo(0));

        var attendee = _attendees.First();
        evt.Attendees.Add(attendee);
        Assert.That(evt.Attendees, Has.Count.EqualTo(1));

        evt.Attendees.Remove(attendee);
        Assert.That(evt.Attendees.Count, Is.EqualTo(0));

        evt.Attendees.Remove(_attendees.Last());
        Assert.That(evt.Attendees.Count, Is.EqualTo(0));
    }

    [Test, Category("Attendee")]
    public void PropertiesAreReadFromParameters()
    {
        var attendee = new Attendee("mailto:a@example.com");
        attendee.Parameters.Set("SENT-BY", "mailto:b@example.com");
        attendee.Parameters.Set("CUTYPE", "GROUP");
        attendee.Parameters.Set("ROLE", ParticipationRole.Chair);
        attendee.Parameters.Set(EventParticipationStatus.Key, EventParticipationStatus.Declined);
        attendee.Parameters.Set("RSVP", "TRUE");
        attendee.Parameters.Set("DELEGATED-TO", "mailto:c@example.com");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(attendee.SentBy, Is.EqualTo(new Uri("mailto:b@example.com")));
            Assert.That(attendee.Type, Is.EqualTo("GROUP"));
            Assert.That(attendee.Role, Is.EqualTo(ParticipationRole.Chair));
            Assert.That(attendee.ParticipationStatus, Is.EqualTo(EventParticipationStatus.Declined));
            Assert.That(attendee.Rsvp, Is.True);
            Assert.That(attendee.DelegatedTo, Is.EqualTo(new[] { "mailto:c@example.com" }));
        }

        attendee.Type = "group";
        attendee.Role = "chair";
        attendee.CommonName = "Name";
        attendee.CommonName = "name";
        attendee.SentBy = attendee.SentBy;
        attendee.DirectoryEntry = new Uri("ldap://example.com");
        attendee.DirectoryEntry = attendee.DirectoryEntry;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(attendee.Type, Is.EqualTo("GROUP"));
            Assert.That(attendee.Role, Is.EqualTo(ParticipationRole.Chair));
            Assert.That(attendee.CommonName, Is.EqualTo("Name"));
            Assert.That(attendee.Parameters.Get("DIR"), Is.EqualTo("ldap://example.com"));
            Assert.That(() => new Attendee("not a uri"), Throws.ArgumentException);
        }
    }
}
