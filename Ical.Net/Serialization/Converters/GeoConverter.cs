//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using Ical.Net.DataTypes;

namespace Ical.Net.Serialization.Converters;

internal class GeoConverter : CalendarPropertyConverter<GeographicLocation>
{
    public override GeographicLocation? Read(CalendarReader reader, IParameterCollection parameters)
    {
        var strValue = reader.GetRawStringValue();

        if (GeographicLocation.TryParse(strValue, out var geo))
        {
            return geo;
        }

        return null;
    }

    public override void Write(CalendarWriter writer, GeographicLocation value)
    {
        // GEO is two floats separated by ";" (RFC 5545 3.8.1.6), not TEXT, so the separator must not be escaped.
        writer.WriteValueRaw(value.ToString());
    }
}
