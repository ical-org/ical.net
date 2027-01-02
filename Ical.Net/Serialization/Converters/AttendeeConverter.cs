//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Runtime.Serialization;
using Ical.Net.DataTypes;

namespace Ical.Net.Serialization.Converters;

// T is object instead of Attendee because there is a test
// using a string value.
internal class AttendeeConverter : CalendarPropertyConverter<object>
{
    public override object? Read(CalendarReader reader, IParameterCollection parameters)
    {
        if (!reader.TryGetCalAddress(out var uri))
        {
            throw new SerializationException($"Invalid ATTENDEE value at line {reader.LineNumber}");
        }

        return new Attendee(uri);
    }

    public override void Write(CalendarWriter writer, object value, IParameterCollection parameters)
    {
        if (value is Attendee attendee)
        {
            if (attendee.Value == null)
            {
                writer.WriteValue(string.Empty);
                return;
            }

            writer.WriteValue(attendee.Value);
        }
        else if (value is string valueString)
        {
            // Value should not be escaped
            writer.WriteValueRaw(valueString);
        }
    }
}
