//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Ical.Net.DataTypes;

namespace Ical.Net.Serialization.Converters;

internal class FreeBusyConverter : CalendarPropertyConverter<FreeBusyEntry>
{
    private const string Fbtype = "FBTYPE";

    public override FreeBusyEntry? Read(CalendarReader reader, IParameterCollection parameters)
    {
        // Date values should always be in UTC
        if (reader.TryGetPeriod(null, out var period))
        {
            return new FreeBusyEntry(period, ParseFreeBusyStatus(parameters));
        }

        throw new SerializationException($"Failed to parse FREEBUSY value at line {reader.LineNumber}");
    }

    internal override void ReadValues(CalendarReader reader, CalendarProperty property)
    {
        var fbType = ParseFreeBusyStatus(property.Parameters);
        var count = 0;

        // Date values should always be in UTC
        while (reader.TryGetPeriod(null, out var period))
        {
            var entry = new FreeBusyEntry(period, fbType)
            {
                AssociatedObject = property
            };
            property.AddValue(entry);
            count++;
        }

        if (count == 0 || reader.HasRemainingValue)
        {
            throw new SerializationException($"Failed to parse FREEBUSY value at line {reader.LineNumber}");
        }
    }

    private static FreeBusyStatus ParseFreeBusyStatus(IParameterCollection parameters)
        => parameters.Get(Fbtype) switch
        {
            "FREE" => FreeBusyStatus.Free,
            "BUSY-UNAVAILABLE" => FreeBusyStatus.BusyUnavailable,
            "BUSY-TENTATIVE" => FreeBusyStatus.BusyTentative,
            _ => FreeBusyStatus.Busy
        };

    public override void Write(CalendarWriter writer, FreeBusyEntry value)
    {
        switch (value.Status)
        {
            case FreeBusyStatus.BusyTentative:
                writer.WriteParameter(Fbtype, "BUSY-TENTATIVE");
                break;
            case FreeBusyStatus.BusyUnavailable:
                writer.WriteParameter(Fbtype, "BUSY-UNAVAILABLE");
                break;
            case FreeBusyStatus.Free:
                writer.WriteParameter(Fbtype, "FREE");
                break;
        }

        writer.WriteValue(value);
    }

    public override void WriteParameters(
        CalendarWriter writer,
        IEnumerable<CalendarParameter> parameters,
        ICalendarParameterCollectionContainer container)
    {
        // Exclude FBTYPE parameter because it is written
        // based on the property value.
        var parametersExceptValue = parameters
            .Where(x => !x.Name.Equals(Fbtype, StringComparison.OrdinalIgnoreCase));

        base.WriteParameters(writer, parametersExceptValue, container);
    }
}
