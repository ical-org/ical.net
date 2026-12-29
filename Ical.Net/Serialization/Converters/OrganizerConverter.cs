//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Runtime.Serialization;
using Ical.Net.DataTypes;

namespace Ical.Net.Serialization.Converters;

internal class OrganizerConverter : CalendarPropertyConverter<Organizer>
{
    public override Organizer? Read(CalendarReader reader, IParameterCollection parameters)
    {
        if (!reader.TryGetCalAddress(out var uri))
        {
            throw new SerializationException($"Invalid ORGANIZER value at line {reader.LineNumber}");
        }

        return new Organizer
        {
            Value = uri
        };
    }

    public override void Write(CalendarWriter writer, Organizer value, IParameterCollection parameters)
    {
        if (value.Value is Uri uri)
        {
            writer.WriteValue(uri);
        }
        else
        {
            writer.WriteValue(string.Empty);
        }
    }
}
