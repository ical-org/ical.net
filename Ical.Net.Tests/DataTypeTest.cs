//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using Ical.Net.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class DataTypeTest
{
    [Test, Category("DataType")]
    public void OrganizerConstructorMustAcceptNull()
        => Assert.DoesNotThrow(() => { _ = new Organizer(null); });

    [Test, Category("DataType")]
    public void AttachmentConstructorMustAcceptNull()
    {
        Assert.DoesNotThrow(() => { _ = new Attachment((byte[]?) null); });
        Assert.DoesNotThrow(() => { _ = new Attachment((Uri?) null); });
    }

    public static IEnumerable<TestCaseData> TestWeekDayEqualsTestCases => [
        new(new WeekDay("MO"), new WeekDay("1MO")),
        new(new WeekDay("1TU"), new WeekDay("-1TU")),
        new(new WeekDay("2WE"), new WeekDay("-2WE")),
        new(new WeekDay("TH"), new WeekDay("FR")),
        new(new WeekDay("-5FR"), new WeekDay("FR")),
        new(new WeekDay("SA"), null),
    ];

    [Test, TestCaseSource(nameof(TestWeekDayEqualsTestCases)), Category("DataType")]
    public void TestWeekDayEquals(WeekDay w1, WeekDay w2)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(w1.Equals(w1), Is.True);
            Assert.That(w1.Equals(w2), Is.False);
        }
    }

    [Test, TestCaseSource(nameof(TestWeekDayEqualsTestCases)), Category("DataType")]
    public void TestWeekDayCompareTo(WeekDay w1, WeekDay w2)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(w1.CompareTo(w1), Is.EqualTo(0));

            if (w2 != null)
                Assert.That(w1.CompareTo(w2), Is.Not.EqualTo(0));
        }
    }

    [Test, Category("DataType")]
    public void StatusCodeEqualityAndCopy()
    {
        var code = new StatusCode([2, 0, 1]);
        var copy = new StatusCode();
        copy.CopyFrom(code);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(new StatusCode().Primary, Is.Zero);
            Assert.That(new StatusCode().Secondary, Is.Zero);
            Assert.That(new StatusCode().Tertiary, Is.Zero);
            Assert.That(copy, Is.EqualTo(code));
            Assert.That(copy.GetHashCode(), Is.EqualTo(code.GetHashCode()));
            Assert.That(code.Equals(code), Is.True);
            Assert.That(code.Equals(null), Is.False);
            Assert.That(code.Equals("2.0.1"), Is.False);
            Assert.That(code, Is.Not.EqualTo(new StatusCode([2, 0])));
            Assert.That(StatusCode.TryParse("abc", out _), Is.False);
            Assert.That(StatusCode.TryParse("2.99999999999", out _), Is.False);
#pragma warning disable CS0618
            Assert.That(new StatusCode("3.1").Parts, Is.EqualTo(new[] { 3, 1 }));
#pragma warning restore CS0618
        }
    }

    [Test, Category("DataType")]
    public void UtcOffsetConversionsAndEquality()
    {
        UtcOffset offset = TimeSpan.FromHours(2);
        var dt = new DateTime(2025, 1, 1, 12, 0, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That((TimeSpan) offset, Is.EqualTo(TimeSpan.FromHours(2)));
            Assert.That(offset.ToUtc(dt), Is.EqualTo(new DateTime(2025, 1, 1, 10, 0, 0, DateTimeKind.Utc)));
            Assert.That(offset.ToLocal(dt), Is.EqualTo(new DateTime(2025, 1, 1, 14, 0, 0, DateTimeKind.Local)));
            Assert.That(offset.Equals(offset), Is.True);
            Assert.That(offset.Equals(null), Is.False);
            Assert.That(offset.Equals(TimeSpan.FromHours(2)), Is.False);
            Assert.That(offset.GetHashCode(), Is.EqualTo(new UtcOffset("+0200").GetHashCode()));
            Assert.That(UtcOffset.TryParse("", out _), Is.False);
            Assert.That(UtcOffset.TryParse("+ab", out _), Is.False);
            Assert.That(() => new UtcOffset("xyz"), Throws.TypeOf<FormatException>());
        }
    }

    [Test, Category("DataType")]
    public void WeekDayParsingAndComparison()
    {
        var weekDay = new WeekDay(DayOfWeek.Friday, FrequencyOccurrence.Last);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(weekDay.ToString(), Is.EqualTo("-1FR"));
            Assert.That(weekDay.GetHashCode(), Is.EqualTo(new WeekDay("-1FR").GetHashCode()));
            Assert.That(weekDay.CompareTo("-1FR"), Is.Zero);
            Assert.That(() => weekDay.CompareTo(1), Throws.ArgumentException);
            Assert.That(() => new WeekDay("XX"), Throws.ArgumentException);
            Assert.That(WeekDay.TryParse("", out _), Is.False);
            Assert.That(WeekDay.TryParse("1MON", out _), Is.False);
            Assert.That(WeekDay.TryParse("99999999999MO", out _), Is.False);
        }
    }

    [Test, Category("DataType")]
    public void OrganizerParameters()
    {
        Assert.That(Organizer.TryParse("a@example.com", out var organizer), Is.True);

        organizer!.SentBy = new Uri("mailto:b@example.com");
        organizer.DirectoryEntry = new Uri("ldap://example.com");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(organizer.Value, Is.EqualTo(new Uri("mailto:a@example.com")));
            Assert.That(organizer.Parameters.Get("SENT-BY"), Is.EqualTo("mailto:b@example.com"));
            Assert.That(organizer.DirectoryEntry, Is.EqualTo(new Uri("ldap://example.com")));
        }

        organizer.SentBy = null;
        organizer.DirectoryEntry = null;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(organizer.SentBy, Is.Null);
            Assert.That(organizer.DirectoryEntry, Is.Null);
        }
    }

    [TestCase("1.5;2.5", true)]
    [TestCase("1.5", false)]
    [TestCase("a;2.5", false)]
    [TestCase("1.5;b", false)]
    [Category("DataType")]
    public void GeographicLocationTryParse(string value, bool expected)
    {
        Assert.That(GeographicLocation.TryParse(value, out _), Is.EqualTo(expected));
    }

    [Test, Category("DataType")]
    public void GeographicLocationCopy()
    {
#pragma warning disable CS0618
        var location = new GeographicLocation("1.5;2.5");
#pragma warning restore CS0618
        var copy = new GeographicLocation();
        copy.CopyFrom(location);
        copy.CopyFrom(new Trigger());

        Assert.That(copy.ToString(), Is.EqualTo("1.500000;2.500000"));
    }

    [Test, Category("DataType")]
    public void ServiceProviderServices()
    {
        var provider = new ServiceProvider();
        provider.SetService("name", "value");
        provider.SetService(new List<int>());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(provider.GetService<string>("name"), Is.EqualTo("value"));
            Assert.That(provider.GetService<IList<int>>(), Is.Empty);
        }

        provider.SetService("", "ignored");
        provider.RemoveService("name");
        provider.RemoveService("missing");
        provider.RemoveService(typeof(List<int>));
        provider.RemoveService(typeof(string));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => provider.GetService("name"), Throws.ArgumentException);
            Assert.That(() => provider.GetService(typeof(IList<int>)), Throws.ArgumentException);
        }
    }
}
