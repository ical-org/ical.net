//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Runtime.Serialization;

namespace Ical.Net.Serialization.Converters;

/// <summary>
/// Same as <see cref="StringConverter"/> but allows any type when
/// writing and uses <see cref="object.ToString"/> to write values.
/// </summary>
internal class ObjectToStringConverter : CalendarPropertyConverter<object>
{
    public override object? Read(CalendarReader reader, IParameterCollection parameters)
        => IsText(parameters.Get("VALUE"))
            ? reader.GetTextValue()
            : reader.GetRawStringValue();

    public override void Write(CalendarWriter writer, object value)
        => writer.WriteValue(value?.ToString() ?? string.Empty);

    internal override void WriteObject(CalendarWriter writer, object value, IParameterCollection parameters)
    {
        if (IsText(parameters.Get("VALUE")))
        {
            Write(writer, value);
            return;
        }

        var rawValue = value.ToString() ?? string.Empty;

        // Only TEXT can escape a line break, and BASE64 encodes it
        if (rawValue.IndexOfAny(_lineBreaks) != -1 && parameters.Get("ENCODING") != "BASE64")
        {
            throw new SerializationException("Property value contains a line break, which is only allowed for TEXT values");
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
