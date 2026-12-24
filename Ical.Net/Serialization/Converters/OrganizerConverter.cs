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
        var value = reader.GetRawStringValue();

        try
        {
            return new Organizer
            {
                Value = CalAddress.ToUri(value)
            };
        }
        catch (UriFormatException ex)
        {
            throw new SerializationException("ORGANIZER value is invalid", ex);
        }
    }

    public override void Write(CalendarWriter writer, Organizer value)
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
