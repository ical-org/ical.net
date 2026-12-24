//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Text;
using Ical.Net.DataTypes;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class DurationTests
{
    [Test]
    public void DurationWithMixSignsThrows()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => new Duration(-3, 3));
            Assert.Throws<ArgumentException>(() => new Duration(hours: 3, minutes: -3));
            Assert.Throws<ArgumentException>(() => new Duration(3, seconds: -3));
        }
    }

    [Test]
    public void DurationFromTimeSpanOnlyHasTime()
    {
        var t = new TimeSpan(10, 4, 5, 6);
        var d = Duration.FromTimeSpanExact(t);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.HasDate, Is.False);
            Assert.That(d.Hours, Is.EqualTo(244));
        }
    }

    [Test]
    public void DurationFromAndToTimeSpanIsEqual()
    {
        var a = new TimeSpan(10, 4, 5, 6);
        var b = Duration.FromTimeSpanExact(a).ToTimeSpanUnspecified();

        Assert.That(a, Is.EqualTo(b));
    }

    [Test]
    public void DurationToTimeSpanUnspecifiedThrowsWhenDayCountOverflows()
    {
        Assert.That(() => new Duration(weeks: 613_566_757).ToTimeSpanUnspecified(), Throws.TypeOf<OverflowException>());
        Assert.That(() => new Duration(weeks: 306_783_378, days: 2).ToTimeSpanUnspecified(), Throws.TypeOf<OverflowException>());
    }

    [Test]
    public void DurationNegatesValues()
    {
        var a = new Duration(1, 2, 3, 4, 5);

        var b = -a;

        Assert.That(b.ToString(), Is.EqualTo("-P1W2DT3H4M5S"));
    }

    [Test]
    public void DurationNegatesNullValues()
    {
        var a = new Duration(1, 2, seconds: 3);

        var b = -a;

        Assert.That(b.ToString(), Is.EqualTo("-P1W2DT3S"));
    }

    [Test]
    public void DurationPropertiesReturnComponents()
    {
        var duration = new Duration(weeks: 1, days: 2, hours: 3, minutes: 4, seconds: 5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(duration.Weeks, Is.EqualTo(1));
            Assert.That(duration.Days, Is.EqualTo(2));
            Assert.That(duration.Hours, Is.EqualTo(3));
            Assert.That(duration.Minutes, Is.EqualTo(4));
            Assert.That(duration.Seconds, Is.EqualTo(5));
            Assert.That(duration.HasDate, Is.True);
        }
    }

    [Test]
    public void DurationZeroPropertiesAreNullAndHasNoDate()
    {
        var duration = Duration.Zero;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(duration.Weeks, Is.Null);
            Assert.That(duration.Days, Is.Null);
            Assert.That(duration.Hours, Is.Null);
            Assert.That(duration.Minutes, Is.Null);
            Assert.That(duration.Seconds, Is.Null);
            Assert.That(duration.HasDate, Is.False);
            Assert.That(duration.HasTime, Is.False);
        }
    }

    [Test]
    public void DurationZeroAndNullAreEqual()
    {
        Assert.That(Duration.FromSeconds(0), Is.EqualTo(Duration.Zero));
    }

    [Test]
    public void DurationNegatingIntMinValueThrows()
    {
        var duration = Duration.FromSeconds(int.MinValue);

        Assert.That(() => -duration, Throws.TypeOf<OverflowException>());
    }

    [Test]
    public void DurationIntMinValueWritesMagnitude()
    {
        var duration = Duration.FromSeconds(int.MinValue);

        Assert.That(duration.ToString(), Is.EqualTo("-PT2147483648S"));
    }

    [Test]
    [TestCase(0, 0, 0, 0, 0, "P0D")]
    [TestCase(2, null, null, null, null, "P2W")]
    [TestCase(null, 1, 2, 3, 4, "P1DT2H3M4S")]
    [TestCase(null, null, -1, -30, null, "-PT1H30M")]
    [TestCase(-int.MaxValue, -int.MaxValue, -int.MaxValue, -int.MaxValue, -int.MaxValue, "-P2147483647W2147483647DT2147483647H2147483647M2147483647S")]
    public void ToStringWritesBasicIso(int? weeks, int? days, int? hours, int? minutes, int? seconds, string expected)
        => Assert.That(new Duration(weeks, days, hours, minutes, seconds).ToString(), Is.EqualTo(expected));
}
