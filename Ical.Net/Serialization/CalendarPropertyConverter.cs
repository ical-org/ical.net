//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Linq;
using System.Collections;
using System.Runtime.Serialization;
using Ical.Net.DataTypes;

namespace Ical.Net.Serialization;

public abstract class CalendarPropertyConverter
{
    public abstract Type Type { get; }

    public abstract bool IsListValue { get; }

    public abstract bool CanConvert(Type typeToConvert);

    public abstract bool IsValueBase64(ICalendarParameterCollectionContainer container);

    internal abstract object? ReadObject(CalendarReader reader, IParameterCollection parameters);

    internal abstract void WriteObject(CalendarWriter writer, object value);

    internal abstract void WriteObjectParameters(CalendarWriter writer, ICalendarParameterCollectionContainer container);

    /// <returns>
    /// The property, or <see langword="null"/> when its value cannot be read and
    /// <see cref="CalendarSerializerOptions.StrictParsing"/> is off.
    /// </returns>
    internal CalendarProperty? ReadProperty(
        CalendarReader reader,
        string name,
        CalendarSerializerOptions options)
    {
        var property = new CalendarProperty(name);

        ReadParameters(reader, property, options);

        if (IsValueBase64(property))
        {
            reader.ReadNextValueAsBase64();
        }
        else if (string.Equals(property.Parameters.Get("ENCODING"), "QUOTED-PRINTABLE", StringComparison.OrdinalIgnoreCase))
        {
            // Not an RFC 5545 encoding, but vCalendar 1.0 style producers still send it.
            // The value is decoded here and written back unencoded, so the parameter no longer applies.
            reader.DecodeQuotedPrintableValue();
            property.Parameters.Remove("ENCODING");
        }

        object? propertyValue;

        try
        {
            propertyValue = ReadObject(reader, property.Parameters);
        }
        catch (Exception) when (!options.StrictParsing)
        {
            // One unreadable value, such as a malformed date or an organizer that is not a URI,
            // drops that property rather than the whole calendar.
            return null;
        }
        catch (Exception ex) when (ex is not SerializationException)
        {
            throw new SerializationException(
                $"Failed to read value for {name} at line no. {reader.LineNumber}", ex);
        }

        if (propertyValue is ICalendarDataType calendarDataType)
        {
            calendarDataType.AssociatedObject = property;
        }

        // Set the property value. Since all calendar properties store
        // the value within a list, there needs to be special handling
        // for list values. A value can also implement IEnumerable
        // without being a "list value", so the converter needs to
        // define if a property is a list value or not.
        if (IsListValue && propertyValue is IEnumerable valueList)
        {
            foreach (var s in valueList)
            {
                property.AddValue(s);
            }
        }
        else
        {
            property.AddValue(propertyValue);
        }

        return property;
    }

    private static void ReadParameters(
        CalendarReader reader,
        CalendarProperty property,
        CalendarSerializerOptions options)
    {
        while (reader.TryReadParameterName(out var parameterName))
        {
            var parameter = new CalendarParameter(parameterName);

            // Read parameter values
            while (reader.TryReadParameterValue(out var parameterValue))
            {
                parameter.AddValue(parameterValue);
            }

            if (parameter.ValueCount == 0)
            {
                if (options.StrictParsing)
                {
                    throw new SerializationException($"Property parameter is missing a value at line {reader.LineNumber}");
                }

                // Ignore empty parameter
                continue;
            }

            property.AddParameter(parameter);
        }
    }


    internal void WriteProperty(CalendarWriter writer, ICalendarProperty property)
    {
        // A property whose values are all missing or empty lists has no content line: "NAME" alone cannot be read back.
        if (property.Values.All(static value => value is null || (value is not string && value is System.Collections.IEnumerable items && !items.Cast<object>().Any())))
        {
            return;
        }

        if (IsListValue)
        {
            // Write comma-separated list of values
            WritePropertyLine(writer, property, property.Values);
        }
        else if (property.ValueCount > 1)
        {
            // Write multiple values as separate properties
            foreach (var singleValue in property.Values)
            {
                if (singleValue is not null)
                {
                    WritePropertyLine(writer, property, singleValue);
                }
            }
        }
        else if (property.Value is { } propertyValue)
        {
            // Write a single value property
            WritePropertyLine(writer, property, propertyValue);
        }
    }

    private void WritePropertyLine(
        CalendarWriter writer,
        ICalendarProperty property,
        object propertyValue)
    {
        writer.WriteName(property.Name);

        try
        {
            // The parameter proxy system has issues. If the value is a proxy,
            // use the proxy as the parameters instead of the actual property
            // paramters.
            ICalendarParameterCollectionContainer parameterContainer = propertyValue is CalendarDataType calDataValue
                ? calDataValue : property;

            WriteObjectParameters(writer, parameterContainer);
        }
        catch (Exception ex) when (ex is not SerializationException)
        {
            throw new SerializationException(
                $"Failed to write property parameters for \"{property.Name}\"", ex);
        }

        if (IsValueBase64(property))
        {
            writer.WriteNextValueAsBase64();
        }

        try
        {
            WriteObject(writer, propertyValue);
        }
        catch (InvalidCastException)
        {
            throw new SerializationException($"Value type of property \"{property.Name}\""
                + $" does not match converter type");
        }
        catch (Exception ex) when (ex is not SerializationException)
        {
            throw new SerializationException(
                $"Failed to write value for property \"{property.Name}\". See inner exception.", ex);
        }

        writer.EndLine();
    }
}
