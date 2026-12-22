//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Globalization;
using Ical.Net.Utility;

namespace Ical.Net.DataTypes;

/// <summary>
/// Represents an iCalendar DURATION.
/// </summary>
public struct Duration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Duration"/> struct.
    /// </summary>
    /// <remarks>All non-null arguments must have the same sign.</remarks>
    /// <exception cref="ArgumentException">Thrown if not all non-null arguments have the same sign.</exception>
    public Duration(int? weeks = null, int? days = null, int? hours = null, int? minutes = null, int? seconds = null)
    {
        _weeks = weeks ?? 0;
        _days = days ?? 0;
        _hours = hours ?? 0;
        _minutes = minutes ?? 0;
        _seconds = seconds ?? 0;

        var sign = GetSign(_weeks) ?? GetSign(_days) ?? GetSign(_hours) ?? GetSign(_minutes) ?? GetSign(_seconds) ?? 1;
        if (
            ((GetSign(_weeks) ?? sign) != sign)
            || ((GetSign(_days) ?? sign) != sign)
            || ((GetSign(_hours) ?? sign) != sign)
            || ((GetSign(_minutes) ?? sign) != sign)
            || ((GetSign(_seconds) ?? sign) != sign))
        {
            throw new ArgumentException("All parts of a duration must have the same sign.");
        }
    }

    public static Duration FromPeriod(NodaTime.Period p)
        => new(p.Weeks, p.Days, (int) p.Hours, (int) p.Minutes, (int) p.Seconds);

    public readonly NodaTime.Period ToPeriod()
    {
        var b = new NodaTime.PeriodBuilder
        {
            Weeks = _weeks,
            Days = _days,
            Hours = _hours,
            Minutes = _minutes,
            Seconds = _seconds
        };

        return b.Build();
    }

    public readonly NodaTime.Period GetNominalPart()
    {
        var b = new NodaTime.PeriodBuilder
        {
            Weeks = _weeks,
            Days = _days,
        };

        return b.Build();
    }

    public readonly NodaTime.Duration GetTimePart()
    {
        var b = new NodaTime.PeriodBuilder
        {
            Hours = _hours,
            Minutes = _minutes,
            Seconds = _seconds,
        };

        return b.Build().ToDuration();
    }

    private readonly int _weeks;
    private readonly int _days;
    private readonly int _hours;
    private readonly int _minutes;
    private readonly int _seconds;

    /// <summary>
    /// Gets the number of weeks.
    /// </summary>
    public int? Weeks => _weeks == 0 ? null : _weeks;

    /// <summary>
    /// Gets the number of days.
    /// </summary>
    public int? Days => _days == 0 ? null : _days;

    /// <summary>
    /// Gets the number of hours.
    /// </summary>
    public int? Hours => _hours == 0 ? null : _hours;

    /// <summary>
    /// Gets the number of minutes.
    /// </summary>
    public int? Minutes => _minutes == 0 ? null : _minutes;

    /// <summary>
    /// Gets the number of seconds.
    /// </summary>
    public int? Seconds => _seconds == 0 ? null : _seconds;

    /// <summary>
    /// Returns +1 if the duration is positive or zero, -1 if the duration is negative.
    /// </summary>
    public int Sign => GetSign(_weeks) ?? GetSign(_days) ?? GetSign(_hours) ?? GetSign(_minutes) ?? GetSign(_seconds) ?? 1;

    /// <summary>
    /// Gets a value indicating whether this instance has a date component.
    /// </summary>
    public bool HasDate => _weeks != 0 || _days != 0;

    /// <summary>
    /// Gets a value indicating whether this instance has a time component.
    /// </summary>
    public bool HasTime => _hours != 0 || _minutes != 0 || _seconds != 0;

    /// <summary>
    /// Gets an instance representing a duration of zero.
    /// </summary>
    public static Duration Zero { get; } = new Duration();

    /// <summary>
    /// Gets an instance representing a duration of the given number of weeks.
    /// </summary>
    public static Duration FromWeeks(int weeks) =>
        new Duration(weeks: weeks);

    /// <summary>
    /// Gets an instance representing a duration of the given number of days.
    /// </summary>
    public static Duration FromDays(int days) =>
        new Duration(days: days);

    /// <summary>
    /// Gets an instance representing a duration of the given number of hours.
    /// </summary>
    public static Duration FromHours(int hours) =>
        new Duration(hours: hours);

    /// <summary>
    /// Gets an instance representing a duration of the given number of minutes.
    /// </summary>
    public static Duration FromMinutes(int minutes) =>
        new Duration(minutes: minutes);

    /// <summary>
    /// Gets an instance representing a duration of the given number of seconds.
    /// </summary>
    public static Duration FromSeconds(int seconds) =>
        new Duration(seconds: seconds);

    /// <summary>
    /// Parses the specified value according to RFC 5545.
    /// </summary>
    /// <exception cref="System.FormatException">Thrown if the value is not a valid duration.</exception>
    public static Duration? Parse(string value)
    {
        return TryParseInternal(value, out var duration) switch
        {
            DurationParseResult.Success => duration,
            DurationParseResult.NoMatch => null,
            _ => throw new FormatException("String value is not in the ISO 8601 basic format for DURATION")
        };
    }

    /// <summary>
    /// Creates an instance that represents the given time span as exact value, that is, time-only.
    /// </summary>
    /// <remarks>
    /// According to RFC5545 the weeks and day fields of a duration are considered nominal durations while the time fields are considered exact values.
    /// </remarks>
    public static Duration FromTimeSpanExact(TimeSpan t)
        // As a TimeSpan always refers to exact time, we specify days as part of the hours field,
        // because time is added as exact values rather than nominal according to RFC 5545.
        => new Duration(hours: t.Days * 24 + t.Hours, minutes: t.Minutes, seconds: t.Seconds);

    /// <summary>
    /// Convert the instance to a <see cref="TimeSpan"/>, ignoring potential
    /// DST changes.
    /// </summary>
    /// <remarks>
    /// A duration's days and weeks are considered nominal durations, while the time fields are
    /// considered exact values.
    /// To convert a duration to a <see cref="TimeSpan"/> while considering the days and weeks as
    /// nominal durations, use <see cref="ToTimeSpan"/>.
    /// </remarks>
    public TimeSpan ToTimeSpanUnspecified()
        => new TimeSpan(_weeks * 7 + _days, _hours, _minutes, _seconds);

    /// <summary>
    /// Gets a value indicating whether the duration is empty, that is, all fields are null.
    /// </summary>
    internal bool IsEmpty
        => _weeks == 0
            && _days == 0
            && _hours == 0
            && _minutes == 0
            && _seconds == 0;

    /// <summary>
    /// Returns a negated copy of the given instance.
    /// </summary>
    public static Duration operator -(Duration d) =>
        checked(new Duration(-d._weeks, -d._days, -d._hours, -d._minutes, -d._seconds));

    /// <inheritdoc/>
    public override string? ToString() => ToBasicIso();

    private static int? GetSign(int v) =>
        v switch
        {
            0 => null,
            > 0 => 1,
            < 0 => -1
        };


    /// <summary>
    /// Parse result for backwards compatibility with <see cref="Parse(string)"/>
    /// </summary>
    internal enum DurationParseResult
    {
        Success,
        NoMatch,
        Invalid,
    }

    public static bool TryParse(string? value, out Duration duration)
        => DurationParseResult.Success == TryParseInternal(value, out duration);

    internal static DurationParseResult TryParseInternal(string? value, out Duration duration)
    {
        duration = default;

        if (string.IsNullOrEmpty(value))
        {
            return DurationParseResult.NoMatch;
        }

        var text = value.AsSpan();
        var pos = 0;
        var sign = 1;

        if (text[pos] is '+' or '-')
        {
            sign = text[pos] == '-' ? -1 : 1;
            pos++;
        }

        if (pos == text.Length || char.ToUpperInvariant(text[pos]) != 'P')
        {
            return DurationParseResult.NoMatch;
        }

        pos++;

        var invalid = false;
        int? days = null;
        int? hours = null;
        int? minutes = null;
        int? seconds = null;

        // Every part is read even after one is invalid. Stopping early would leave
        // pos short of the end, turning an Invalid result (exception) into NoMatch (null).

        // Weeks cannot be combined with other values
        var weeks = ReadPart(text, ref pos, 'W', ref invalid);
        if (weeks is null)
        {
            days = ReadPart(text, ref pos, 'D', ref invalid);

            if (pos < text.Length && char.ToUpperInvariant(text[pos]) == 'T')
            {
                pos++;
                hours = ReadPart(text, ref pos, 'H', ref invalid);
                minutes = ReadPart(text, ref pos, 'M', ref invalid);
                seconds = ReadPart(text, ref pos, 'S', ref invalid);
            }
        }

        if (pos != text.Length)
        {
            // This happens for
            // * EXDATE values, which never have a duration,
            // * RDATE values, where the optional duration is missing
            // * TRIGGER values that are invalid
            return DurationParseResult.NoMatch;
        }

        if (invalid)
        {
            return DurationParseResult.Invalid;
        }

        duration = new Duration(sign * weeks, sign * days, sign * hours, sign * minutes, sign * seconds);
        return DurationParseResult.Success;
    }

    /// <summary>
    /// Reads digits followed by the designator, or returns null without
    /// moving <paramref name="pos"/> if they are not there.
    /// </summary>
    private static int? ReadPart(ReadOnlySpan<char> text, ref int pos, char designator, ref bool invalid)
    {
        var end = pos;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }

        if (end == pos || end == text.Length || char.ToUpperInvariant(text[end]) != designator)
        {
            return null;
        }

        long value = 0;
        for (var i = pos; i < end && !invalid; i++)
        {
            value = value * 10 + (text[i] - '0');
            invalid = value > int.MaxValue;
        }

        pos = end + 1;
        return invalid ? 0 : (int) value;
    }

    internal string ToBasicIso()
    {
        Span<char> result = stackalloc char[MaxBasicIsoLength];
        var written = WriteBasicIso(result);

        return result.Slice(0, written).ToString();
    }

    /// <summary>
    /// The maximum length of the value returned by <see cref="ToBasicIso"/>:
    /// a sign, 'P', 'T', and up to five values of 10 digits
    /// (the length of <see cref="int.MaxValue"/>), each followed by a unit.
    /// </summary>
    internal const int MaxBasicIsoLength = 58;

    /// <summary>
    /// Writes the value returned by <see cref="ToBasicIso"/> to the given span.
    /// </summary>
    /// <returns>The number of characters written.</returns>
    internal int WriteBasicIso(Span<char> result)
    {
        if (IsEmpty)
        {
            "P0D".AsSpan().CopyTo(result);
            return 3;
        }

        var written = 0;

        var sign = Sign;
        if (sign < 0)
            result[written++] = '-';

        result[written++] = 'P';

        if (_weeks != 0)
            written += WriteInt(Math.Abs((long)_weeks), 'W', result.Slice(written));

        if (_days != 0)
            written += WriteInt(Math.Abs((long)_days), 'D', result.Slice(written));

        if (_hours != 0 || _minutes != 0 || _seconds != 0)
        {
            result[written++] = 'T';

            if (_hours != 0)
                written += WriteInt(Math.Abs((long)_hours), 'H', result.Slice(written));

            if (_minutes != 0)
                written += WriteInt(Math.Abs((long)_minutes), 'M', result.Slice(written));

            if (_seconds != 0)
                written += WriteInt(Math.Abs((long)_seconds), 'S', result.Slice(written));
        }

        return written;

        static int WriteInt(long value, char unit, Span<char> buffer)
        {
#if NET
            if (!value.TryFormat(buffer, out var written, null, CultureInfo.InvariantCulture))
            {
                throw new InvalidOperationException("Integer value could not be formatted to string");
            }
#else
            var strValue = value.ToString(CultureInfo.InvariantCulture);
            strValue.AsSpan().CopyTo(buffer);
            var written = strValue.Length;
#endif
            buffer[written++] = unit;
            return written;
        }
    }

}
