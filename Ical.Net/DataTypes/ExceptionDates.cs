//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System.Collections.Generic;
using System.Linq;

namespace Ical.Net.DataTypes;

/// <summary>
/// This class is used to manage ICalendar <c>EXDATE</c> properties, which can be date-time and date-only.
/// <remarks>
/// The class is a wrapper around a list of <c>PeriodList</c> objects.
/// Specifically, it is used to group periods by their <c>TzId</c>, <c>PeriodKind</c> and <c>date-time/date-only</c>
/// in way that serialization conforms to the RFC 5545 standard.
/// </remarks>
/// </summary>
public class ExceptionDates : PeriodListWrapperBase
{
    internal ExceptionDates(IList<PeriodList> listOfPeriodList) : base(listOfPeriodList)
    { }

    /// <summary>
    /// Adds a date to the list, if it doesn't already exist.
    /// </summary>
    public ExceptionDates Add(CalDateTime dt)
    {
        var periodList = GetOrCreatePeriodList(dt);

        var dtPeriod = new Period(dt);
        periodList.Add(dtPeriod);

        return this;
    }

    /// <summary>
    /// Adds a date as its own EXDATE content line, if it doesn't already exist.
    /// Readers that only look at the first value of a content line then still see every exception.
    /// </summary>
    public ExceptionDates AddAsOwnLine(CalDateTime dt)
    {
        if (Contains(dt))
        {
            return this;
        }

        var periodList = new PeriodList();
        periodList.Add(new Period(dt));
        ListOfPeriodList.Add(periodList);

        return this;
    }

    /// <summary>
    /// Adds each date as its own EXDATE content line, skipping dates that already exist. Runs in linear time,
    /// unlike calling <see cref="AddAsOwnLine"/> per date.
    /// </summary>
    public ExceptionDates AddRangeAsOwnLines(IEnumerable<CalDateTime> dates)
    {
        var existing = new HashSet<Period>(ListOfPeriodList.SelectMany(periodList => periodList));
        foreach (var dt in dates)
        {
            var period = new Period(dt);
            if (!existing.Add(period))
            {
                continue;
            }

            var periodList = new PeriodList();
            periodList.Add(period);
            ListOfPeriodList.Add(periodList);
        }

        return this;
    }

    /// <summary>
    /// Adds a range of dates to the list, if they don't already exist.
    /// </summary>
    public ExceptionDates AddRange(IEnumerable<CalDateTime> dates)
    {
        foreach (var dt in dates)
        {
            Add(dt);
        }

        return this;
    }
}
