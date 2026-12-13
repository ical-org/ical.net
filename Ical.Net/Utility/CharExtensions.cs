//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

#if !NET
namespace Ical.Net.Utility;

internal static class CharExtensions
{
    extension(char)
    {
        public static bool IsBetween(char c, char minInclusive, char maxInclusive)
            => (uint) (c - minInclusive) <= (uint) (maxInclusive - minInclusive);

        public static bool IsAsciiDigit(char c) => char.IsBetween(c, '0', '9');
    }
}
#endif
