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
    private const string ValueParameter = "VALUE";

    public override Trigger? Read(CalendarReader reader, IParameterCollection parameters)
    {
        var valueStr = reader.GetTextValue();

        var t = new Trigger();

        if (parameters.Get(ValueParameter) is { } valueType && valueType is "DATE-TIME" or "DATE")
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
            writer.WriteParameter(ValueParameter, dt.HasTime ? "DATE-TIME" : "DATE");
            writer.WriteValue(dt);
        }
        else if (value.Duration is { } duration)
        {
            // DURATION is the default VALUE type, so it is only written if given explicitly
            if (string.Equals(value.Parameters.Get(ValueParameter), "DURATION", StringComparison.OrdinalIgnoreCase))
            {
                writer.WriteParameter(ValueParameter, "DURATION");
            }

            writer.WriteValue(duration);
        }
        else
        {
            writer.WriteValue(string.Empty);
        }
    }

    public override void WriteParameters(CalendarWriter writer, IEnumerable<CalendarParameter> parameters, ICalendarParameterCollectionContainer container)
    {
        // Exclude VALUE parameter because it is
        // written based on the property value.
        parameters = parameters
            .Where(x => !x.Name.Equals(ValueParameter, StringComparison.OrdinalIgnoreCase));

        base.WriteParameters(writer, parameters, container);
    }
}
