//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using Ical.Net.CalendarComponents;
using Ical.Net.Proxies;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class CollectionProxyTests
{
    [Test]
    public void GroupedValueListProxy_ListOperations()
    {
        var evt = new CalendarEvent();
        var property = new CalendarProperty("CATEGORIES");
        property.SetValue(new object[] { "a", "b", "c" });
        evt.Properties.Add(property);
        var categories = evt.Categories;
        categories.Add("y");
        categories.Remove("b");

        var array = new string[4];
        categories.CopyTo(array, 1);

        Assert.Multiple(() =>
        {
            Assert.That(categories[1], Is.EqualTo("c"));
            Assert.That(categories.IndexOf("missing"), Is.EqualTo(-1));
            Assert.That(categories.Contains("y"), Is.True);
            Assert.That(categories.IsReadOnly, Is.False);
            Assert.That(array, Is.EqualTo(new[] { null, "a", "c", "y" }));
            Assert.That(() => categories[5], Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(categories.Remove("y"), Is.True);
            Assert.That(categories.Remove("missing"), Is.False);
        });

        categories.Clear();
        Assert.That(categories, Is.Empty);
    }

    [Test]
    public void GroupedList_ListOperations()
    {
        var properties = new CalendarPropertyList();
        var a = new CalendarProperty("X-A", "1");
        var b = new CalendarProperty("X-B", "2");
        var c = new CalendarProperty("X-C", "3");
        properties.Add(a);
        properties.Add(b);
        properties.Add(null);

        Assert.Multiple(() =>
        {
            Assert.That(properties.IndexOf(a), Is.Zero);
            Assert.That(properties.IndexOf(c), Is.EqualTo(-1));
            Assert.That(properties.IndexOf(null), Is.EqualTo(-1));
            Assert.That(properties.Contains(b), Is.True);
            Assert.That(properties.Contains(c), Is.False);
            Assert.That(properties.Contains(null), Is.False);
            Assert.That(properties.CountOf("X-A"), Is.EqualTo(1));
            Assert.That(properties.CountOf("X-C"), Is.Zero);
            Assert.That(properties.Values().Count(), Is.EqualTo(2));
            Assert.That(properties.IsReadOnly, Is.False);
            Assert.That(properties[10], Is.Null);
            Assert.That(() => ((IList<ICalendarProperty>) properties)[10], Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(properties.Remove(c), Is.False);
            Assert.That(properties.Remove((ICalendarProperty?) null), Is.False);
        });

        properties.Insert(0, new CalendarProperty("X-A", "0"));
        properties.Insert(10, c);
        Assert.That(properties.AllOf("X-A").Select(p => p.Value), Is.EqualTo(new[] { "0", "1" }));

        properties[0] = new CalendarProperty("X-A", "5");
        ((IList<ICalendarProperty>) properties)[10] = c;
        Assert.That(properties[0]!.Value, Is.EqualTo("5"));

        properties.RemoveAt(0);
        properties.RemoveAt(10);
        Assert.That(properties.AllOf("X-A").Select(p => p.Value), Is.EqualTo(new[] { "1" }));

        properties.Clear("X-A");
        Assert.Multiple(() =>
        {
            Assert.That(properties.CountOf("X-A"), Is.Zero);
            Assert.That(properties, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void UniqueComponentListProxy_IndexerAndAddRange()
    {
        var calendar = new Calendar();
        var first = new CalendarEvent { Uid = "1" };
        var second = new CalendarEvent { Uid = "2" };
        calendar.Events.AddRange([first, second]);
        var events = (UniqueComponentListProxy<CalendarEvent>) calendar.Events;

        Assert.Multiple(() =>
        {
            Assert.That(events["1"], Is.SameAs(first));
            Assert.That(events["1"], Is.SameAs(first));
            Assert.That(events["3"], Is.Null);
        });

        var replacement = new CalendarEvent { Uid = "1", Summary = "new" };
        events["1"] = replacement;
        events["2"] = null;
        calendar.Events["4"] = new CalendarEvent { Uid = "4" };

        Assert.Multiple(() =>
        {
            Assert.That(calendar.Events, Has.Count.EqualTo(2));
            Assert.That(calendar.Events, Does.Contain(replacement));
            Assert.That(calendar.Events["4"].Uid, Is.EqualTo("4"));
            Assert.That(() => calendar.Events["5"], Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void GroupedCollectionProxy_Operations()
    {
        var calendar = new Calendar();
        var evt = new CalendarEvent { Uid = "1" };
        var todo = new Todo { Uid = "2" };
        calendar.Events.Add(evt);
        calendar.Todos.Add(todo);

        var array = new CalendarEvent[2];
        calendar.Events.CopyTo(array, 1);

        Assert.Multiple(() =>
        {
            Assert.That(array[1], Is.SameAs(evt));
            Assert.That(calendar.Events.Contains(evt), Is.True);
            Assert.That(calendar.Events.IsReadOnly, Is.False);
            Assert.That(calendar.Events.ContainsKey("VEVENT"), Is.True);
            Assert.That(calendar.Events.AllOf("VEVENT"), Is.EqualTo(new[] { evt }));
        });

        calendar.Events.Clear();
        Assert.Multiple(() =>
        {
            Assert.That(calendar.Events, Is.Empty);
            Assert.That(calendar.Todos, Has.Count.EqualTo(1));
        });

        calendar.Todos.Clear("VTODO");
        Assert.That(calendar.Todos, Is.Empty);
    }
}
