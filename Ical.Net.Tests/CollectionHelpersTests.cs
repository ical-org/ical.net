//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using Ical.Net.DataTypes;
using Ical.Net.Utility;
using NUnit.Framework;

namespace Ical.Net.Tests;

internal class CollectionHelpersTests
{
    private static readonly DateTime _now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

    private static List<PeriodList> GetExceptionDates()
        => new List<PeriodList> { new PeriodList { new Period(CalDateTime.FromDateTime(_now.AddDays(1).Date)) } };

    [Test]
    public void ExDateTests()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(GetExceptionDates(), Is.Not.Null);
            Assert.That(GetExceptionDates(), Is.Not.EqualTo(null));
        }

        var changedPeriod = GetExceptionDates();
        changedPeriod[0][0] = new Period(CalDateTime.FromDateTime(_now.AddHours(-1)), changedPeriod[0][0].EndTime);

        Assert.That(changedPeriod, Is.Not.EqualTo(GetExceptionDates()));
    }

    [TestCase(new[] { 1, 3, 5, 7 }, new[] { 2, 4, 6 }, new[] { 1, 2, 3, 4, 5, 6, 7 })]
    [TestCase(new int[] { }, new int[] { }, new int[] { })]
    [TestCase(new int[] { }, new[] { 2, 4, 6 }, new[] { 2, 4, 6 })]
    [TestCase(new[] { 2, 4, 6 }, new int[] { }, new[] { 2, 4, 6 })]
    [TestCase(new[] { 3, 4 }, new[] { 1, 2 }, new[] { 1, 2, 3, 4 })]
    [TestCase(new[] { 1, 2, 3 }, new[] { 2, 3, 4 }, new[] { 1, 2, 2, 3, 3, 4 })]
    public void TestMerge(IList<int> seq1, IList<int> seq2, IList<int> expected)
    {
        var result = seq1.OrderedMerge(seq2).ToList();

        Assert.That(result, Is.EqualTo(expected));
    }

    private static IEnumerable<int> GetNaturalNumbers()
    {
        var i = 1;
        while (true)
            yield return i++;
    }

    [Test]
    public void TestMergeIndefinite()
    {
        var result = GetNaturalNumbers().Select(x => x * 3).OrderedMerge(GetNaturalNumbers().Select(x => x * 2))
            .Take(7);
        Assert.That(result, Is.EqualTo(new[] { 2, 3, 4, 6, 6, 8, 9 }));
    }

    [Test]
    public void TestMergeMulti()
    {
        var result = CollectionHelpers.OrderedMergeMany([[4], [2], [3], [1]], Comparer<int>.Default);
        Assert.That(result, Is.EqualTo(new[] { 1, 2, 3, 4 }));
    }

    [Test]
    public void TestOrderedDistinct()
    {
        var result = new[] { 1, 2, 2, 3 }.OrderedDistinct();
        Assert.That(result, Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public void TestOrderedDistinctWithinWindow()
    {
        var items = new[] { (1, "a"), (1, "b"), (1, "a"), (2, "a"), (2, "a") };
        var window = Comparer<(int, string)>.Create((x, y) => x.Item1.CompareTo(y.Item1));

        var result = items.OrderedDistinct(window, EqualityComparer<(int, string)>.Default);

        Assert.That(result, Is.EqualTo(new[] { (1, "a"), (1, "b"), (2, "a") }));
    }

    [Test]
    public void EqualsAndHashCodeHandleEdgeCases()
    {
        var list = new List<int> { 1, 2 };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CollectionHelpers.GetHashCode<int>(null), Is.Zero);
            Assert.That(CollectionHelpers.Equals(list, list), Is.True);
            Assert.That(CollectionHelpers.Equals(list, null), Is.False);
            Assert.That(CollectionHelpers.Equals(list, [2, 1]), Is.True);
            Assert.That(CollectionHelpers.Equals(list, [2, 1], orderSignificant: true), Is.False);
            Assert.That(CollectionHelpers.Equals(list, [1, 2], orderSignificant: true), Is.True);
        }
    }

    [Test]
    public void OrderedMergeManyWithoutSequencesIsEmpty()
        => Assert.That(CollectionHelpers.OrderedMergeMany(new List<IEnumerable<int>>()), Is.Empty);

    [Test]
    public void CatchHandlesExceptionsAndCompletes()
    {
        static IEnumerable<int> Throwing()
        {
            yield return 1;
            throw new InvalidOperationException();
        }

        var handled = false;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(new[] { 1, 2 }.Catch<int, InvalidOperationException>(_ => handled = true), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(handled, Is.False);
            Assert.That(Throwing().Catch<int, InvalidOperationException>(_ => handled = true), Is.EqualTo(new[] { 1 }));
            Assert.That(handled, Is.True);
        }
    }
}
