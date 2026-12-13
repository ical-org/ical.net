//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Ical.Net.Serialization.DataTypes;
using Ical.Net.Utility;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Text;

namespace Ical.Net.DataTypes;

/// <summary>
/// Represents a DATE, DATE-TIME, or DATE-TIME with a time zone.
/// <para/>
/// <see cref="Time"/> values are rounded to the nearest second.
/// Time zone offset is <i>not</i> stored.
/// <para/>
/// See RFC 5545, Section 3.3.4 and 3.3.5.
/// </summary>
public sealed class CalDateTime : IFormattable, IEquatable<CalDateTime>
{
    private readonly LocalDate _localDate;
    private readonly LocalTime? _localTime;
    private readonly string? _tzId;


    /// <summary>
    /// The time zone ID for Coordinated Universal Time (UTC).
    /// </summary>
    public const string UtcTzId = "UTC";

    /// <summary>
    /// Creates a <see cref="CalDateTime"/>
    /// with the current local date/time and no time zone.
    /// </summary>
    public static CalDateTime Now => FromDateTime(DateTime.Now);

    /// <summary>
    /// Creates a <see cref="CalDateTime"/>
    /// with the current local date and no time or time zone.
    /// </summary>
    public static CalDateTime Today => FromDateTimeDate(DateTime.Now);

    /// <summary>
    /// Creates a <see cref="CalDateTime"/>
    /// with the current date/time in the UTC time zone.
    /// </summary>
    public static CalDateTime UtcNow => FromDateTime(DateTime.UtcNow);

    /// <summary>
    /// This constructor is required for the SerializerFactory to work.
    /// </summary>
    [ExcludeFromCodeCoverage]
    private CalDateTime()
    {
        // required for the SerializerFactory to work
    }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> representing a DATE-TIME value
    /// with an optional time zone.
    /// </summary>
    /// <param name="year"></param>
    /// <param name="month"></param>
    /// <param name="day"></param>
    /// <param name="hour"></param>
    /// <param name="minute"></param>
    /// <param name="second"></param>
    /// <param name="tzId">The time zone ID.</param>
    public CalDateTime(int year, int month, int day, int hour, int minute, int second, string? tzId = null)
        : this(new LocalDate(year, month, day), new LocalTime(hour, minute, second), tzId)
    { }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> representing a DATE value.
    /// </summary>
    /// <param name="year"></param>
    /// <param name="month"></param>
    /// <param name="day"></param>
    public CalDateTime(int year, int month, int day)
        : this(new LocalDate(year, month, day))
    { }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> representing a DATE-TIME value
    /// with an optional time zone.
    /// </summary>
    /// <param name="value">The local date and time.</param>
    /// <param name="tzId">The time zone ID.</param>
    public CalDateTime(LocalDateTime value, string? tzId = null)
        : this(value.Date, value.TimeOfDay, tzId)
    { }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> representing a DATE value.
    /// </summary>
    /// <param name="date">The local date.</param>
    /// <exception cref="ArgumentOutOfRangeException">Year must be a positive number.</exception>
    public CalDateTime(LocalDate date)
    {
        // NodaTime supports year values <1 (BCE). Make sure these
        // years are considered invalid.
        if (date.Year < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(date), "Year must be a positive value");
        }

        _localDate = date;
    }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> representing a DATE-TIME value
    /// with an optional time zone.
    /// </summary>
    /// <param name="date">The local date.</param>
    /// <param name="time">The local time.</param>
    /// <param name="tzId">The time zone ID.</param>
    private CalDateTime(LocalDate date, LocalTime time, string? tzId = null)
        : this(date)
    {
        // RFC 5545, Section 3.3.5 does not allow for fractional seconds.
        _localTime = TimeAdjusters.TruncateToSecond(time);

        _tzId = tzId;
    }

    /// <summary>
    /// Creates a <see cref="CalDateTime"/> by parsing <paramref name="value"/>
    /// using the <see cref="DateTimeSerializer"/>.
    /// </summary>
    /// <param name="value">An iCalendar-compatible date or date-time string.
    /// <para/>
    /// If the parsed string represents an RFC 5545, Section 3.3.4, DATE value,
    /// it cannot have a time zone, and the <paramref name="tzId"/> will be ignored.
    /// <para/>
    /// If the parsed string represents an RFC 5545, DATE-TIME value, the <paramref name="tzId"/> will be used.
    /// </param>
    /// <param name="tzId">The time zone ID.</param>
    ///
    [Obsolete("Use CalDateTime.TryParse instead.")]
    public CalDateTime(string value, string? tzId = null)
    {
        if (!TryParse(value, tzId, out var dt))
        {
            // The new Parse method throws FormatException.
            // Keep exception the same as before.
            throw new InvalidOperationException($"Failure when deserializing value '{value}'");
        }

        _localDate = dt._localDate;
        _localTime = dt._localTime;
        _tzId = dt._tzId;

        // The new TryParse method ignores this check.
        if (dt.IsUtc && tzId != null && !string.Equals(tzId, UtcTzId, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"The value '{value}' represents UTC date/time, but the specified time zone '{tzId}' is not '{UtcTzId}'.",
                nameof(tzId));
        }
    }

    public bool Equals(CalDateTime? other) => this == other;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => obj is CalDateTime other && this == other;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(
        _localDate,
        _localTime,
        _tzId == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(_tzId));

    public static bool operator ==(CalDateTime? left, CalDateTime? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return left._localDate == right._localDate
            && left._localTime == right._localTime
            && string.Equals(left.TzId, right.TzId, StringComparison.OrdinalIgnoreCase);
    }

    public static bool operator !=(CalDateTime? left, CalDateTime? right)
    {
        return !(left == right);
    }

    /// <summary>
    /// Returns <see langword="true"/> if the date/time value is floating.
    /// <para/>
    /// A floating date/time value does not include a time zone ID or UTC offset,
    /// so it is interpreted as local time in the context where it is used.
    /// <para/>
    /// A floating date/time value is useful when the exact time zone is not
    /// known or when the event should be interpreted in the local time zone of
    /// the user or system processing the calendar data.
    /// </summary>
    public bool IsFloating => _tzId is null;

    /// <summary>
    /// Returns <see langword="true"/> if the time zone is UTC.
    /// </summary>
    public bool IsUtc => string.Equals(_tzId, UtcTzId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns <see langword="true"/> if <see cref="Time"/> is not null.
    /// </summary>
    public bool HasTime => _localTime.HasValue;

    /// <summary>
    /// Gets the time zone ID.
    /// A <see langword="null"/> value indicates a floating date/time.
    /// </summary>
    public string? TzId => _tzId;

    /// <summary>
    /// Gets the time zone ID.
    /// A <see langword="null"/> value indicates a floating date/time.
    /// </summary>
    /// <remarks>This is an alias for <see cref="TzId"/></remarks>
    public string? TimeZoneName => TzId;

    /// <summary>
    /// Gets the year.
    /// </summary>
    public int Year => _localDate.Year;

    /// <summary>
    /// Gets the month.
    /// </summary>
    public int Month => _localDate.Month;

    /// <summary>
    /// Gets the day.
    /// </summary>
    public int Day => _localDate.Day;

    /// <summary>
    /// Gets the DayOfWeek.
    /// </summary>
    public DayOfWeek DayOfWeek => _localDate.DayOfWeek.ToDayOfWeek();

    /// <summary>
    /// Gets the DayOfYear.
    /// </summary>
    public int DayOfYear => _localDate.DayOfYear;

    /// <summary>
    /// Gets the date.
    /// </summary>
    public LocalDate Date => _localDate;

    /// <summary>
    /// Gets the time, or <see langword="null"/> if there is no time.
    /// </summary>
    public LocalTime? Time => _localTime;

#if NET6_0_OR_GREATER

    /// <summary>
    /// Converts a <see cref="DateOnly"/> to a <see cref="CalDateTime"/> representing a DATE value.
    /// </summary>
    /// <param name="date">The local date.</param>
    public static CalDateTime FromDateOnly(DateOnly date) => new(date.ToLocalDate());

    /// <summary>
    /// Gets the date.
    /// </summary>
    public DateOnly ToDateOnly() => _localDate.ToDateOnly();

    /// <summary>
    /// Gets the time, or <see langword="null"/> if there is no time.
    /// </summary>
    public TimeOnly? ToTimeOnly() => _localTime?.ToTimeOnly();
#endif

    /// <summary>
    /// Converts a <see cref="DateTime"/> of any kind to a <see cref="CalDateTime"/>
    /// representing a DATE-TIME value with an optional time zone.
    /// <para/>
    /// Time zone will be UTC if <paramref name="tzId"/> is <see langword="null"/> and
    /// <paramref name="value"/> kind is <see cref="DateTimeKind.Utc"/>.
    /// </summary>
    /// <param name="value">The value to copy the local date and time from.</param>
    /// <param name="tzId">The time zone ID.</param>
    public static CalDateTime FromDateTime(DateTime value, string? tzId = null)
    {
        tzId ??= value.Kind switch
        {
            DateTimeKind.Utc => UtcTzId,
            _ => null
        };

        return new CalDateTime(LocalDateTime.FromDateTime(value), tzId);
    }

    /// <summary>
    /// Converts a <see cref="DateTime"/> of any kind to a <see cref="CalDateTime"/> representing a DATE value.
    /// </summary>
    /// <param name="value">The value to copy the local date from.</param>
    /// <returns>A new <see cref="CalDateTime"/> with the same date as the specified <see cref="DateTime"/>.</returns>
    public static CalDateTime FromDateTimeDate(DateTime value) => new(LocalDate.FromDateTime(value));

    /// <summary>
    /// Returns the local date and time as a <see cref="DateTime"/> with <see cref="DateTimeKind.Unspecified"/>.
    /// <para/>
    /// DATE values will default to <see cref="LocalTime.Midnight"/>.
    /// </summary>
    /// <returns>A <see cref="DateTime"/> value with the same date and time (or midnight) as this value.</returns>
    public DateTime ToDateTimeUnspecified() => ToLocalDateTime().ToDateTimeUnspecified();

    /// <summary>
    /// Constructs a <see cref="LocalDateTime"/> from this value's date and time.
    /// <para/>
    /// DATE values will default to <see cref="LocalTime.Midnight"/>.
    /// </summary>
    /// <returns>A local date and time with the same date and time (or midnight) as this value.</returns>
    public LocalDateTime ToLocalDateTime()
        => _localDate.At(_localTime ?? LocalTime.Midnight);

    /// <summary>
    /// Converts a <see cref="ZonedDateTime"/> to a <see cref="CalDateTime"/> representing a DATE-TIME value
    /// with a time zone.
    /// <para/>
    /// The time zone offset from the <see cref="ZonedDateTime"/> is ignored,
    /// so converting back to <see cref="ZonedDateTime"/> may produce a
    /// different value.
    /// </summary>
    /// <param name="value">The value to copy the date, time, and time zone ID from.</param>
    public static CalDateTime FromZonedDateTime(ZonedDateTime value) => new(value.LocalDateTime, value.Zone.Id);

    /// <summary>
    /// Converts this value to <see cref="ZonedDateTime"/>.
    /// <para/>
    /// Values without a time zone will throw an <see cref="InvalidOperationException"/>.
    /// Use <see cref="ToZonedOrDefault(DateTimeZone)"/> to handle floating values.
    /// <para/>
    /// Ambiguous local time will return the earlier time and skipped local time will be shifted forward.
    /// </summary>
    /// <returns>A zoned date time representing this value as close as possible.</returns>
    /// <exception cref="InvalidOperationException">Time zone is null</exception>
    public ZonedDateTime ToZonedDateTime(IDateTimeZoneProvider dateTimeZoneProvider)
    {
        if (_tzId is null)
        {
            throw new InvalidOperationException("CalDateTime must have a time zone to convert to ZonedDateTime");
        }

        return dateTimeZoneProvider[_tzId].AtLeniently(ToLocalDateTime());
    }

    /// <summary>
    /// Converts this value to <see cref="ZonedDateTime"/>.
    /// <para/>
    /// DATE values will default to <see cref="LocalTime.Midnight"/>.
    /// <para/>
    /// Values without a time zone will be treated as being in the specified time zone.
    /// Ambiguous local time will return the earlier time and skipped local time will be shifted forward.
    /// </summary>
    /// <param name="defaultZone">The time zone to use if this value has no time zone.</param>
    /// <returns>A zoned date time representing this value in its own time zone or the specified time zone.</returns>
    public ZonedDateTime ToZonedOrDefault(DateTimeZone defaultZone, IDateTimeZoneProvider dateTimeZoneProvider)
    {
        if (_tzId is null)
        {
            return ToLocalDateTime().InZoneLeniently(defaultZone);
        }

        return dateTimeZoneProvider[_tzId].AtLeniently(ToLocalDateTime());
    }

    /// <inheritdoc />
    public override string ToString() => ToString(null, null);

    /// <inheritdoc cref="ToString()"/>
    public string ToString(string? format) => ToString(format, null);

    /// <inheritdoc cref="ToString()"/>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        // Use the .NET format options to format
        formatProvider ??= CultureInfo.InvariantCulture;

        // Print only the time zone ID, not the time zone offset.
        // The spec does not allow including a time zone offset to
        // specify a DATE-TIME value, so this should not include it.
        var tzIdString = _tzId is not null ? $" {_tzId}" : string.Empty;

        if (HasTime)
        {
            return ToLocalDateTime().ToString(format, formatProvider) + tzIdString;
        }

        // Handle special case for "O" format that NodaTime.LocalDate
        // does not support. This is the ISO 8601 date format, so it
        // always uses the invariant culture.
        if (format == "O")
        {
            return LocalDatePattern.Iso.Format(_localDate) + tzIdString;
        }

        return _localDate.ToString(format ?? "d", formatProvider) + tzIdString;
    }

    #region Parsing

    private static readonly InstantPattern instantPattern = InstantPattern.CreateWithInvariantCulture("uuuuMMddTHHmmss'Z'");
    private static readonly LocalDateTimePattern localDateTimePattern = LocalDateTimePattern.CreateWithInvariantCulture("uuuuMMddTHHmmss");
    private static readonly LocalDatePattern localDatePattern = LocalDatePattern.CreateWithInvariantCulture("uuuuMMdd");

    /// <summary>
    /// Converts the text value to a <see cref="CalDateTime"/> if possible.
    /// The text should be in the basic ISO 8601 format.
    /// </summary>
    /// <param name="basicIsoString">Text to parse in basic ISO 8601 format.</param>
    /// <param name="result">A <see cref="CalDateTime"/> representing the text value.</param>
    /// <returns>True if conversion succeeded.</returns>
    public static bool TryParse(
#if NET
        [NotNullWhen(true)]
#endif
        string? basicIsoString,
#if NET
        [NotNullWhen(true)]
#endif
        out CalDateTime? result) => TryParse(basicIsoString, null, out result);

    /// <summary>
    /// Converts the text value to a <see cref="CalDateTime"/> if possible.
    /// The text should be in the basic ISO 8601 format.
    /// </summary>
    /// <param name="basicIsoString">Text to parse in basic ISO 8601 format.</param>
    /// <param name="tzId">Time zone ID. This value is ignored for DATE and UTC DATE-TIME values.</param>
    /// <param name="result">A <see cref="CalDateTime"/> representing the text value.</param>
    /// <returns>True if conversion succeeded.</returns>
    public static bool TryParse(
#if NET
        [NotNullWhen(true)]
#endif
        string? basicIsoString,
        string? tzId,
#if NET
        [NotNullWhen(true)]
#endif
        out CalDateTime? result)
    {
        result = null;

        // Each pattern only matches one length
        switch (basicIsoString?.Length)
        {
            case 16:
                var instantResult = instantPattern.Parse(basicIsoString);
                if (!instantResult.Success)
                {
                    return false;
                }

                var utcValue = instantResult.Value.InUtc();
                if (utcValue.Year < 1)
                {
                    return false;
                }

                result = FromZonedDateTime(utcValue);
                return true;

            case 15:
                var localDateTimeResult = localDateTimePattern.Parse(basicIsoString);
                if (!localDateTimeResult.Success || localDateTimeResult.Value.Year < 1)
                {
                    return false;
                }

                result = new CalDateTime(localDateTimeResult.Value, tzId);
                return true;

            case 8:
                var localDateResult = localDatePattern.Parse(basicIsoString);
                if (!localDateResult.Success || localDateResult.Value.Year < 1)
                {
                    return false;
                }

                result = new CalDateTime(localDateResult.Value);
                return true;

            default:
                return false;
        }
    }

    public static CalDateTime Parse(string? basicIsoString, string? tzId)
    {
        if (TryParse(basicIsoString, tzId, out var result))
        {
            return result;
        }

        throw new FormatException("String value is not in the ISO 8601 basic format for DATE or DATE-TIME");
    }

    /// <summary>
    /// Converts the date and time (if any) to the ISO 8601 basic format
    /// used in the iCal data format.
    /// <para/>
    /// If <see cref="TzId"/> is UTC, this will return a UTC time with
    /// a Z suffix. Otherwise, a local date and time will be returned,
    /// dropping the <see cref="TzId"/> value.
    /// </summary>
    /// <returns>A string representing the date and time (if any) of this value.</returns>
    public string ToBasicIso()
    {
        Span<char> text = stackalloc char[MaxBasicIsoLength];
        var length = WriteBasicIso(text);

        return text.Slice(0, length).ToString();
    }

    /// <summary>
    /// The maximum length of the value returned by <see cref="ToBasicIso"/>:
    /// yyyyMMdd, then THHmmss, then Z for UTC.
    /// </summary>
    internal const int MaxBasicIsoLength = 16;

    /// <summary>
    /// Writes the value returned by <see cref="ToBasicIso"/> to the given span.
    /// </summary>
    /// <returns>The number of characters written.</returns>
    internal int WriteBasicIso(Span<char> text)
    {
        var length = 0;

        TextUtil.AppendDigits(text, ref length, Year, 4);
        TextUtil.AppendDigits(text, ref length, Month, 2);
        TextUtil.AppendDigits(text, ref length, Day, 2);

        if (_localTime is { } time)
        {
            text[length++] = 'T';
            TextUtil.AppendDigits(text, ref length, time.Hour, 2);
            TextUtil.AppendDigits(text, ref length, time.Minute, 2);
            TextUtil.AppendDigits(text, ref length, time.Second, 2);

            // RFC 5545 3.3.5: UTC time is identified by a Z suffix
            if (IsUtc)
            {
                text[length++] = 'Z';
            }
        }

        return length;
    }

    #endregion
}
