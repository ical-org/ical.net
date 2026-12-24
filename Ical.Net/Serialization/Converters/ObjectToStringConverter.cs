//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;

namespace Ical.Net.Serialization.Converters;

/// <summary>
/// Same as <see cref="StringConverter"/> but allows any type when
/// writing and uses <see cref="object.ToString"/> to write values.
/// </summary>
internal class ObjectToStringConverter : CalendarPropertyConverter<object>
{
    public override object? Read(CalendarReader reader, IParameterCollection parameters)
    {
        var valueType = parameters.Get("VALUE");
        if (IsText(valueType))
        {
            return reader.GetTextValue();
        }

        var value = reader.GetRawStringValue();

        // A backslash is never valid in a URI, but older versions
        // of this library escaped URI values like TEXT.
        return string.Equals(valueType, "URI", StringComparison.OrdinalIgnoreCase)
            ? value.Replace("\\,", ",").Replace("\\;", ";")
            : value;
    }

    public override void Write(CalendarWriter writer, object value)
        => writer.WriteValue(value?.ToString() ?? string.Empty);

    internal override void WriteObject(CalendarWriter writer, object value, IParameterCollection parameters)
    {
        // A line break must be escaped or encoded to stay on the content line
        if (IsText(parameters.Get("VALUE"))
            || value.ToString() is not { } rawValue
            || (rawValue.IndexOfAny(_lineBreaks) != -1 && parameters.Get("ENCODING") != "BASE64"))
        {
            Write(writer, value);
            return;
        }

        writer.WriteValueRaw(rawValue);
    }

    private static readonly char[] _lineBreaks = ['\r', '\n'];

    /// <summary>
    /// Backslash escaping and splitting by comma are only defined
    /// for TEXT, which is the default type of unknown properties.
    /// </summary>
    private static bool IsText(string? valueType)
        => valueType is null || valueType.Equals("TEXT", StringComparison.OrdinalIgnoreCase);
}
