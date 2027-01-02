//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using Ical.Net.DataTypes;

namespace Ical.Net.Serialization.Converters;

internal class TriggerConverter : CalendarPropertyConverter<Trigger>
{
    public override Trigger? Read(CalendarReader reader, IParameterCollection parameters)
    {
        var valueStr = reader.GetTextValue();

        var t = new Trigger();

        if (parameters.Get("VALUE") is { } valueType && valueType is "DATE-TIME" or "DATE")
        {
            t.DateTime = CalDateTime.Parse(valueStr, tzId: null);
        }
        else
        {
            t.Duration = Duration.Parse(valueStr);
        }

        if (parameters.Get("RELATED") is { } p && p == TriggerRelation.End)
        {
            t.Related = TriggerRelation.End;
        }

        return t;
    }

    public override void Write(CalendarWriter writer, Trigger value)
    {
        if (value.DateTime is { } dt)
        {
            writer.WriteParameter("VALUE", dt.HasTime ? "DATE-TIME" : "DATE");
            writer.WriteValue(dt);
        }
        else if (value.Duration is { } duration)
        {
            // DURATION is the default VALUE type
            writer.WriteValue(duration);
        }
        else
        {
            writer.WriteValue(string.Empty);
        }
    }

    public override void WriteParameters(CalendarWriter writer, IEnumerable<CalendarParameter> parameters, ICalendarParameterCollectionContainer container)
    {
        // VALUE=DATE-TIME and VALUE=DATE are written based on the property value.
        // An explicit VALUE=DURATION is preserved, unless a date-time is written.
        var isDateTime = container is Trigger { DateTime: not null };
        parameters = parameters
            .Where(x => !x.Name.Equals("VALUE", StringComparison.OrdinalIgnoreCase)
                || (!isDateTime && string.Equals(x.Value, "DURATION", StringComparison.OrdinalIgnoreCase)));

        base.WriteParameters(writer, parameters, container);
    }
}
