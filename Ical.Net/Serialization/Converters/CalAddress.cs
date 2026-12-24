//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;

namespace Ical.Net.Serialization.Converters;

/// <summary>
/// Reads CAL-ADDRESS values (RFC 5545, section 3.3.3).
/// </summary>
internal static class CalAddress
{
    /// <summary>
    /// Creates a URI from a CAL-ADDRESS value. "mailto:" is only
    /// prepended if the value has no scheme, e.g. a bare email address.
    /// </summary>
    /// <exception cref="UriFormatException">The value is not a valid URI.</exception>
    public static Uri ToUri(string value)
    {
        // Uri.TryCreate can't tell if there is a scheme, because
        // it accepts "/path" as an absolute URI on Unix.
        var schemeLength = value.IndexOf(':');
        var hasScheme = schemeLength > 0 && Uri.CheckSchemeName(value.Substring(0, schemeLength));

        return new Uri(hasScheme ? value : "mailto:" + value);
    }
}
