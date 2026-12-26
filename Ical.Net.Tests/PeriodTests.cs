//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture]
public class PeriodTests
{
    [Test]
    public void CreatePeriodWithArguments()
    {
        var period = new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York"));
        var periodWithEndTime = new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York"), new CalDateTime(2025, 1, 1, 1, 0, 0, "America/New_York"));
        var periodWithDuration = new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York"), Duration.FromHours(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(period.StartTime, Is.EqualTo(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York")));
            Assert.That(period.EndTime, Is.Null);
            Assert.That(period.Duration, Is.Null);
            
            Assert.That(periodWithEndTime.StartTime, Is.EqualTo(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York")));

            Assert.That(periodWithDuration.StartTime, Is.EqualTo(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York")));

            Assert.That(Period.Create(period.StartTime).Duration, Is.Null);
        }
    }

    [Test]
    public void CreatePeriodWithInvalidArgumentsShouldThrow()
    {
        using (Assert.EnterMultipleScope())
        {
            // EndTime is before StartTime
            Assert.Throws<ArgumentException>(() => _ = new Period(
                new CalDateTime(2025, 1, 2, 0, 0, 0, "America/New_York"),
                new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York")));

            // Duration is negative
            Assert.Throws<ArgumentException>(() =>
                _ = new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York"), Duration.FromHours(-1)));

            // Timezones are different
            Assert.Throws<ArgumentException>(() => _ = new Period(
                new CalDateTime(2025, 1, 2, 0, 0, 0, "America/New_York"),
                new CalDateTime(2025, 1, 1, 0, 0, 0, "Europe/Vienna")));

            // StartTime is date-only while EndTime has time
            Assert.Throws<ArgumentException>(() => _ = new Period(new CalDateTime(2025, 1, 2, 0, 0, 0),
                new CalDateTime(2025, 1, 1)));
        }
    }

    [Test]
    public void Timezones_StartTime_EndTime_MustBeEqual()
    {
        var periods = new[]
        {
            (new CalDateTime(2025, 1, 1, 0, 0, 0, "Europe/Vienna"),
                new CalDateTime(2025, 1, 1, 0, 0, 0, CalDateTime.UtcTzId)),
            (new CalDateTime(2025, 1, 1, 0, 0, 0, null),
                new CalDateTime(2025, 1, 1, 0, 0, 0, CalDateTime.UtcTzId)),
            (new CalDateTime(2025, 1, 1, 0, 0, 0, CalDateTime.UtcTzId),
                new CalDateTime(2025, 1, 1, 0, 0, 0, null))
        };

        using (Assert.EnterMultipleScope())
        {
            foreach (var p in periods)
            {
                Assert.Throws<ArgumentException>(() => _ = new Period(p.Item1, p.Item2));
            }
        }
    }

    [Test]
    public void CompareTo_ReturnsExpectedValues()
    {
        var dt = new CalDateTime(2025, 6, 1, 0, 0, 0, "Europe/Vienna")
            .ToZonedDateTime();

        var end = new CalDateTime(2025, 6, 2, 0, 0, 0, "Europe/Vienna")
            .ToZonedDateTime();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(new EvaluationPeriod(dt, end).CompareTo(null),
                Is.EqualTo(1));
            Assert.That(new EvaluationPeriod(dt, end).CompareTo(new EvaluationPeriod(dt, end)),
                Is.EqualTo(0));
            Assert.That(new EvaluationPeriod(dt, end).CompareTo(new EvaluationPeriod(dt.PlusHours(-1), end)),
                Is.EqualTo(1));
            Assert.That(new EvaluationPeriod(dt, end).CompareTo(new EvaluationPeriod(dt.PlusHours(1), end)),
                Is.EqualTo(-1));
        }
    }



    [Test]
    public void HasEndOrDuration_WithoutDuration_ShouldBeFalse()
    {
        var period = new Period(new CalDateTime(2025, 7, 1, 12, 0, 0));
        Assert.That(period.HasEndOrDuration, Is.False, "HasEndOrDuration should be false when no duration is set.");
    }

    [Test]
    public void Equals_Tests()
    {
        var start = new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York");
        var duration1 = Duration.FromHours(1);
        var duration2 = Duration.FromHours(2);

        var period1 = new Period(start, duration1);
        var period2 = new Period(new CalDateTime(2025, 1, 1, 0, 0, 0, "America/New_York"), duration1);
        var period3 = new Period(start, duration2);

        using (Assert.EnterMultipleScope())
        {
            // Test equality for identical periods.
            Assert.That(period1.Equals(period2), Is.True,
                "Periods with identical start and duration should be equal.");
            Assert.That(period2.Equals(period1), Is.True,
                "Symmetric equality failed.");
            Assert.That(period1.GetHashCode(), Is.EqualTo(period2.GetHashCode()),
                "Hash codes should match for equal periods.");

            // Test non-equality with different duration.
            Assert.That(period1.Equals(period3), Is.False,
                "Periods with different durations should not be equal.");
            Assert.That(period3.Equals(period1), Is.False,
                "Symmetric non-equality failed.");

            // Test equality with self.
            Assert.That(period1.Equals(period1), Is.True,
                "A period should equal itself.");

            // Test equality with null.
            Assert.That(period1.Equals(null), Is.False,
                "A period should not equal null.");

            // Test equality with object of different type.
            Assert.That(period1!.Equals("string"), Is.False,
                "A period should not be equal to an object of different type.");
        }
    }

    [Test]
    [TestCase("20250102T030405Z/20250102T040405Z", false)]
    [TestCase("20250102T030405Z/PT1H", true)]
    public void ToBasicIsoWritesStartAndEndOrDuration(string expected, bool useDuration)
    {
        var start = new CalDateTime(2025, 1, 2, 3, 4, 5, CalDateTime.UtcTzId);
        var period = useDuration
            ? new Period(start, Duration.FromHours(1))
            : new Period(start, new CalDateTime(2025, 1, 2, 4, 4, 5, CalDateTime.UtcTzId));

        Assert.That(period.ToBasicIso(), Is.EqualTo(expected));
    }

    [Test]
    public void ToBasicIsoWritesStartOnly()
        => Assert.That(new Period(new CalDateTime(2025, 1, 2)).ToBasicIso(), Is.EqualTo("20250102"));

    [Test]
    public void ToBasicIsoWritesLongestValue()
    {
        var period = new Period(
            new CalDateTime(2025, 1, 2, 3, 4, 5, CalDateTime.UtcTzId),
            new Duration(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue));

        Assert.That(period.ToBasicIso(), Is.EqualTo("20250102T030405Z/P2147483647W2147483647DT2147483647H2147483647M2147483647S"));
    }

    [TestCase(null)]
    [TestCase("20250101T000000Z")]
    [TestCase("invalid/PT1H")]
    [TestCase("20250101T000000Z/invalid")]
    public void TryParseRejectsInvalidValues(string? value)
        => Assert.That(Period.TryParse(value, null, out _), Is.False);

    [Test]
    public void ExactDurationCannotBeAddedToDate()
        => Assert.That(() => new Period(new CalDateTime(2025, 1, 1), Duration.FromHours(1)), Throws.ArgumentException);

    [Test]
    public void CopyFromIgnoresOtherTypes()
    {
        var period = new Period(new CalDateTime(2025, 1, 1), Duration.FromDays(1));
        period.CopyFrom(new Trigger());

        Assert.That(period.Duration, Is.EqualTo(Duration.FromDays(1)));
    }
}
