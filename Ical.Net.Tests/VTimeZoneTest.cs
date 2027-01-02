//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using NodaTime;
using NodaTime.TimeZones;
using NUnit.Framework;

namespace Ical.Net.Tests;

[TestFixture(SerializerVersion.Current)]
[TestFixture(SerializerVersion.Obsolete)]
public class VTimeZoneTest(SerializerVersion serializerVersion)
{
    private readonly SerializerSwitch _serializerSwitch = new(serializerVersion);


    [Test, Category("VTimeZone")]
    public void CustomIdShouldNotThrow()
    {
        Assert.DoesNotThrow(() => new VTimeZone("shouldFail"));
    }

    [Test, Category("VTimeZone")]
    public void InvalidTzIdFromDateTimeZoneShouldThrow()
    {
        Assert.Throws<DateTimeZoneNotFoundException>(() => CreateTestCalendar("shouldFail"));
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaPhoenixShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Phoenix");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Phoenix"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("DTSTART:19670430T020000"), "Daylight savings for Phoenix was not serialized properly.");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaPhoenixShouldSerializeProperly2()
    {
        var iCal = CreateTestCalendar("America/Phoenix", DateTime.Now, false);
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Phoenix"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Not.Contain("BEGIN:DAYLIGHT"), "Daylight savings should not exist for Phoenix.");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneUsMountainStandardTimeShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("US Mountain Standard Time");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:US Mountain Standard Time"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"));
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"));
            Assert.That(serialized, Does.Contain("X-LIC-LOCATION"), "X-LIC-LOCATION was not serialized");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZonePacificKiritimatiShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("Pacific/Kiritimati");
        Assert.DoesNotThrow(() => _serializerSwitch.Serialize(iCal));
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneCentralAmericaStandardTimeShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("Central America Standard Time");
        var serialized = _serializerSwitch.Serialize(iCal);

        Assert.That(serialized, Does.Contain("TZID:Central America Standard Time"), "Time zone not found in serialization");
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneEasternStandardTimeShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("Eastern Standard Time");
        var serialized = _serializerSwitch.Serialize(iCal);

        Assert.That(serialized, Does.Contain("TZID:Eastern Standard Time"), "Time zone not found in serialization");
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneEuropeMoscowShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("Europe/Moscow");
        // Unwrap the lines to make it easier to search for specific values
        var serialized = _serializerSwitch.Serialize(iCal).Replace("\r\n ", string.Empty);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:Europe/Moscow"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:MSD"), "MSD was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:MSK"), "MSK info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:MSD"), "MSD was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:MST"), "MST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:MMT"), "MMT was not serialized");
            Assert.That(serialized, Does.Contain("TZOFFSETFROM:+023017"), "TZOFFSETFROM:+023017 was not serialized");
            Assert.That(serialized, Does.Contain("TZOFFSETTO:+023017"), "TZOFFSETTO:+023017 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19180916T010000"), "DTSTART:19180916T010000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19171228T000000"), "DTSTART:19171228T000000 was not serialized");
            // RDATE may contain multiple dates, separated by a comma
            Assert.That(Regex.IsMatch(serialized, $@"RDATE:.*\b19991031T030000\b", RegexOptions.Compiled, RegexDefaults.Timeout), Is.True, "RDATE:19731028T020000 was not serialized");
        }
    }

    [TestCase("Australia/Sydney", "+1000", "+1100", "T020000")]
    [TestCase("Australia/Lord_Howe", "+1030", "+1100", "T020000")]
    [TestCase("Australia/Adelaide", "+0930", "+1030", "T020000")]
    [TestCase("Australia/Broken_Hill", "+0930", "+1030", "T020000")]
    [TestCase("Pacific/Auckland", "+1200", "+1300", "T020000")]
    [TestCase("Pacific/Easter", "-0600", "-0500", "T220000")]
    [TestCase("Pacific/Chatham", "+1245", "+1345", "T024500")]
    [TestCase("America/Santiago", "-0400", "-0300", "T000000")]
    [TestCase("Antarctica/Macquarie", "+1000", "+1100", "T020000")]
    [Category("VTimeZone")]
    public void VTimeZoneSouthernHemisphereDetermineDaylight(string tzId, string expectedOffsetFrom,
        string expectedOffsetTo, string expectedDtStartTime)
    {
        TimeZoneInfo tzInfo;
        try
        {
            tzInfo = TimeZoneInfo.FindSystemTimeZoneById(tzId);
        }
        catch (TimeZoneNotFoundException)
        {
            Assert.Ignore($"Time zone '{tzId}' was not found on the local machine.");
            return;
        }

        var tz = VTimeZone.FromSystemTimeZone(tzInfo, new DateTime(2024, 1, 1), false);
        var daylight = tz.TimeZoneInfos.FirstOrDefault(x => x.Name == "DAYLIGHT")!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(daylight, Is.Not.Null);
            Assert.That(daylight.OffsetFrom?.ToString(), Is.EqualTo(expectedOffsetFrom));
            Assert.That(daylight.OffsetTo?.ToString(), Is.EqualTo(expectedOffsetTo));
            Assert.That(daylight.DtStart!.ToBasicIso(), Does.EndWith(expectedDtStartTime));
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaChicagoShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Chicago");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Chicago"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:CDT"), "CDT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:CST"), "CST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:EST"), "EST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:CWT"), "CWT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:CPT"), "CPT was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19181027T020000"), "DTSTART:19181027T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19450814T180000"), "DTSTART:19450814T180000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19420209T020000"), "DTSTART:19420209T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19360301T020000"), "DTSTART:19360301T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20070311T020000"), "DTSTART:20070311T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20071104T020000"), "DTSTART:20071104T020000 was not serialized");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaLosAngelesShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Los_Angeles");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Los_Angeles"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BYDAY=2SU"), "BYDAY=2SU was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:PDT"), "PDT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:PST"), "PST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:PPT"), "PPT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:PWT"), "PWT was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19180331T020000"), "DTSTART:19180331T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20071104T020000"), "DTSTART:20071104T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20070311T020000"), "DTSTART:20070311T020000 was not serialized");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneEuropeOsloShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("Europe/Oslo");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:Europe/Oslo"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BYDAY=-1SU;BYMONTH=3"), "BYDAY=-1SU;BYMONTH=3 was not serialized");
            Assert.That(serialized, Does.Contain("BYDAY=-1SU;BYMONTH=10"), "BYDAY=-1SU;BYMONTH=10 was not serialized");
        }

    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaAnchorageShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Anchorage");
        // Unwrap the lines to make it easier to search for specific values
        var serialized = _serializerSwitch.Serialize(iCal).Replace("\r\n ", string.Empty);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Anchorage"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:AHST"), "AHST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:AHDT"), "AHDT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:AKST"), "AKST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:YST"), "YST was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:AHDT"), "AHDT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:LMT"), "LMT was not serialized");
            // RDATE may contain multiple dates, separated by a comma
            Assert.That(Regex.IsMatch(serialized, $@"RDATE:.*\b19731028T020000\b", RegexOptions.Compiled, RegexDefaults.Timeout), Is.True, "RDATE:19731028T020000 was not serialized");
            Assert.That(Regex.IsMatch(serialized, $@"RDATE:.*\b19801026T020000\b", RegexOptions.Compiled, RegexDefaults.Timeout), Is.True, "RDATE:19731028T020000 was not serialized");
            Assert.That(serialized, Does.Not.Contain("RDATE:19670401/P1D"), "RDate was not properly serialized for vtimezone, should be RDATE:19670401T000000");
            Assert.That(serialized, Does.Contain("DTSTART:19420209T020000"), "DTSTART:19420209T020000 was not serialized");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaEirunepeShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Eirunepe");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Eirunepe"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:-04"), "-04 was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:-05"), "-05 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19311003T110000"), "DTSTART:19311003T110000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19320401T000000"), "DTSTART:19320401T000000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20080624T000000"), "DTSTART:20080624T000000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:19501201T000000"), "DTSTART:19501201T000000 was not serialized");
            // Should not contain the following
            Assert.That(serialized, Does.Not.Contain("RDATE:19501201T000000/P1D"), "The RDATE was not serialized correctly, should be RDATE:19501201T000000");
        }
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneAmericaDetroitShouldSerializeProperly()
    {
        var iCal = CreateTestCalendar("America/Detroit");
        var serialized = _serializerSwitch.Serialize(iCal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(serialized, Does.Contain("TZID:America/Detroit"), "Time zone not found in serialization");
            Assert.That(serialized, Does.Contain("BEGIN:STANDARD"), "The standard timezone info was not serialized");
            Assert.That(serialized, Does.Contain("BEGIN:DAYLIGHT"), "The daylight timezone info was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:EDT"), "EDT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:EPT"), "EPT was not serialized");
            Assert.That(serialized, Does.Contain("TZNAME:EST"), "EST was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20070311T020000"), "DTSTART:20070311T020000 was not serialized");
            Assert.That(serialized, Does.Contain("DTSTART:20071104T020000"), "DTSTART:20071104T020000 was not serialized");
        }
    }

    [Test]
    public void CalendarWithCustomTimeZonesLoads()
    {
        var data = """
            BEGIN:VCALENDAR
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:Custom Time Zone
            BEGIN:STANDARD
            DTSTART:16010101T030000
            TZOFFSETFROM:+0200
            TZOFFSETTO:+0100
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=4SU;BYMONTH=10
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:16010101T020000
            TZOFFSETFROM:+0100
            TZOFFSETTO:+0200
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=-1SU;BYMONTH=3
            END:DAYLIGHT
            END:VTIMEZONE
            BEGIN:VEVENT
            UID:446677788899995465
            SUMMARY:My Event
            DTSTART;TZID=Custom Time Zone:20240423T114500
            DTEND;TZID=Custom Time Zone:20240423T120000
            DTSTAMP:20250306T143151Z
            END:VEVENT
            END:VCALENDAR
            """;

        var cal = _serializerSwitch.Deserialize<Calendar>(data)!;

        Assert.That(cal.TimeZones, Is.Not.Empty);

        var customTimeZone = cal.TimeZoneProvider["Custom Time Zone"];
        var start = Instant.FromUtc(2024, 1, 1, 0, 0).InZone(customTimeZone);
        var results = cal.GetOccurrences(start).ToList();

        Assert.That(results, Has.Count.EqualTo(1));

        Assert.That(results[0].Start, Is.EqualTo(new LocalDateTime(2024, 4, 23, 11, 45).InZoneStrictly(customTimeZone)));
    }

    [Test]
    public void CalendarWithCustomTimeZonesFailsWithTzdbOnlyProvider()
    {
        var data = """
            BEGIN:VCALENDAR
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:Custom Time Zone
            BEGIN:STANDARD
            DTSTART:16010101T030000
            TZOFFSETFROM:+0200
            TZOFFSETTO:+0100
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=4SU;BYMONTH=10
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:16010101T020000
            TZOFFSETFROM:+0100
            TZOFFSETTO:+0200
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=-1SU;BYMONTH=3
            END:DAYLIGHT
            END:VTIMEZONE
            BEGIN:VEVENT
            UID:446677788899995465
            SUMMARY:My Event
            DTSTART;TZID=Custom Time Zone:20240423T114500
            DTEND;TZID=Custom Time Zone:20240423T120000
            DTSTAMP:20250306T143151Z
            END:VEVENT
            END:VCALENDAR
            """;

        var cal = _serializerSwitch.Deserialize<Calendar>(data)!;

        // Only allow strict Tzdb with no extra aliases
        cal.TimeZoneProvider = DateTimeZoneProviders.Tzdb;

        Assert.That(cal.TimeZones, Is.Not.Empty);

        Assert.Throws<DateTimeZoneNotFoundException>(() =>
        {
            // Time zone does not exist in Tzdb
            var customTimeZone = cal.TimeZoneProvider["Custom Time Zone"];
        });

        Assert.Throws<DateTimeZoneNotFoundException>(() =>
        {
            // Time zone does not exist in Tzdb
            var customTimeZone = cal.TimeZoneProvider["Eastern Standard Time"];
        });

        var tz = cal.TimeZoneProvider["America/New_York"];
        var start = Instant.FromUtc(2024, 1, 1, 0, 0).InZone(tz);

        Assert.Throws<DateTimeZoneNotFoundException>(() =>
        {
            // Should attempt to evaluate event time zone using Tzdb and fail
            var _ = cal.GetOccurrences(start).ToList();
        });
    }

    [Test]
    public void CalendarWithVTimeZoneOnlyFailsToEvaluateUnknownEventTimeZone()
    {
        var data = """
            BEGIN:VCALENDAR
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:Custom Time Zone
            BEGIN:STANDARD
            DTSTART:16010101T030000
            TZOFFSETFROM:+0200
            TZOFFSETTO:+0100
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=4SU;BYMONTH=10
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:16010101T020000
            TZOFFSETFROM:+0100
            TZOFFSETTO:+0200
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=-1SU;BYMONTH=3
            END:DAYLIGHT
            END:VTIMEZONE
            BEGIN:VEVENT
            UID:446677788899995465
            SUMMARY:My Event
            DTSTART;TZID=America/New_York:20240423T114500
            DTEND;TZID=America/New_York:20240423T120000
            DTSTAMP:20250306T143151Z
            END:VEVENT
            END:VCALENDAR
            """;

        var cal = _serializerSwitch.Deserialize<Calendar>(data)!;

        // Only allow VTIMEZONE events
        cal.TimeZoneProvider = cal.CreateTimeZoneProvider();

        var tz = cal.TimeZoneProvider["Custom Time Zone"];
        var start = Instant.FromUtc(2024, 1, 1, 0, 0).InZone(tz);

        Assert.Throws<DateTimeZoneNotFoundException>(() =>
        {
            // Fails to evaluate because America/New_York is not defined
            var _ = cal.GetOccurrences(start).ToList();
        });
    }


    [Test]
    public void CalendarWithVTimeZoneOnlyCanEvaluateUsingUnknownTimeZone()
    {
        var data = """
            BEGIN:VCALENDAR
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:Custom Time Zone
            BEGIN:STANDARD
            DTSTART:16010101T030000
            TZOFFSETFROM:+0200
            TZOFFSETTO:+0100
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=4SU;BYMONTH=10
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:16010101T020000
            TZOFFSETFROM:+0100
            TZOFFSETTO:+0200
            RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=-1SU;BYMONTH=3
            END:DAYLIGHT
            END:VTIMEZONE
            BEGIN:VEVENT
            UID:446677788899995465
            SUMMARY:My Event
            DTSTART;TZID=Custom Time Zone:20240423T114500
            DTEND;TZID=Custom Time Zone:20240423T120000
            DTSTAMP:20250306T143151Z
            END:VEVENT
            END:VCALENDAR
            """;

        var cal = _serializerSwitch.Deserialize<Calendar>(data)!;

        // Only allow VTIMEZONE events
        cal.TimeZoneProvider = cal.CreateTimeZoneProvider();

        var tz = DateTimeZoneProviders.Tzdb["America/New_York"];
        var start = Instant.FromUtc(2024, 1, 1, 0, 0).InZone(tz);

        List<Occurrence> results = null!;

        Assert.DoesNotThrow(() =>
        {
            // America/New_York is not defined in the calendar, but it
            // should still be able to evaluate.
            results = cal.GetOccurrences(start).ToList();
        });

        Assert.That(results, Has.Count.EqualTo(1));
    }

    private static Calendar CreateTestCalendar(string tzId, DateTime? earliestTime = null, bool includeHistoricalData = true)
    {
        var iCal = new Calendar();

        if (earliestTime == null)
        {
            earliestTime = new DateTime(1900, 1, 1);
        }
        iCal.AddTimeZone(tzId, earliestTime.Value, includeHistoricalData);

        var calEvent = new CalendarEvent
        {
            Description = "Test Recurring Event",
            Start = CalDateTime.FromDateTime(DateTime.Now, tzId),
            End = CalDateTime.FromDateTime(DateTime.Now.AddHours(1), tzId),
            RecurrenceRule = new(FrequencyType.Daily)
        };
        iCal.Events.Add(calEvent);

        var calEvent2 = new CalendarEvent
        {
            Description = "Test Recurring Event 2",
            Start = CalDateTime.FromDateTime(DateTime.Now.AddHours(2), tzId),
            End = CalDateTime.FromDateTime(DateTime.Now.AddHours(3), tzId),
            RecurrenceRule = new(FrequencyType.Daily)
        };
        iCal.Events.Add(calEvent2);
        return iCal;
    }

    [Test]
    public void VTimeZone_ConvertsToAndFromDateTimeZone()
    {
        var calendar = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Google1)!;

        // Only use calendar time zones
        calendar.TimeZoneProvider = calendar.CreateTimeZoneProvider();
        var vtz = calendar.TimeZoneProvider["Europe/Berlin"];

        var converted = VTimeZone.FromDateTimeZone(vtz, new DateTime(2025, 1, 1), includeHistoricalData: false).ToDateTimeZone();

        var start = Instant.FromUtc(2025, 1, 1, 0, 0);
        var end = Instant.FromUtc(2026, 1, 1, 0, 0);

        var convertedIntervals = converted.GetZoneIntervals(start, end);
        var originalIntervals = vtz.GetZoneIntervals(start, end);

        Assert.That(convertedIntervals, Is.EqualTo(originalIntervals));
    }

    [Test]
    public void VTimeZone_CalendarDateTimeZone_ZoneIntervalMatchesNodaTime()
    {
        var calendar = _serializerSwitch.Deserialize<Calendar>(IcsFiles.Google1)!;

        // Only use calendar time zones
        calendar.TimeZoneProvider = calendar.CreateTimeZoneProvider();

        var start = Instant.FromUtc(2025, 1, 1, 0, 0);
        var end = Instant.FromUtc(2026, 1, 1, 0, 0);

        var vtz = calendar.TimeZoneProvider["Europe/Berlin"];
        var calIntervals = vtz.GetZoneIntervals(start, end);

        var tz = DateTimeZoneProviders.Tzdb["Europe/Berlin"];
        var expectedIntervals = tz.GetZoneIntervals(start, end);

        Assert.That(calIntervals, Is.EqualTo(expectedIntervals));
    }

    [Test, Category("VTimeZone")]
    public void VTimeZone_CalendarDateTimeZone_GetZoneInterval_Should_Calculate_Savings_Correctly()
    {
        // Arrange: Create a calendar with a custom VTIMEZONE that has daylight saving time
        var icalString = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:Test/DST
            BEGIN:STANDARD
            DTSTART:19701101T020000
            RRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=1SU
            TZOFFSETFROM:-0400
            TZOFFSETTO:-0500
            TZNAME:EST
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:19700308T020000
            RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=2SU
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            END:VTIMEZONE
            BEGIN:VEVENT
            DTSTART;TZID=Test/DST:20250615T120000
            DTEND;TZID=Test/DST:20250615T130000
            SUMMARY:Test Event
            UID:test@example.com
            END:VEVENT
            END:VCALENDAR
            """;

        var calendar = _serializerSwitch.Deserialize<Calendar>(icalString)!;
        var vtz = calendar.TimeZones.First();

        // Act: Get the DateTimeZone from the VTIMEZONE
        var dateTimeZone = vtz.ToDateTimeZone();

        // Get a zone interval during daylight saving time (June 2025)
        var instantInDst = Instant.FromUtc(2025, 6, 15, 16, 0); // 12:00 EDT = 16:00 UTC
        var dstInterval = dateTimeZone.GetZoneInterval(instantInDst);

        // Get a zone interval during standard time (December 2025)
        var instantInStd = Instant.FromUtc(2025, 12, 15, 17, 0); // 12:00 EST = 17:00 UTC
        var stdInterval = dateTimeZone.GetZoneInterval(instantInStd);

        // Assert: Daylight saving time should have non-zero savings
        using (Assert.EnterMultipleScope())
        {
            // During daylight time (EDT), wall offset is -04:00
            Assert.That(dstInterval.WallOffset.ToTimeSpan(), Is.EqualTo(TimeSpan.FromHours(-4)),
                "Wall offset during DST should be -04:00");

            // Savings should be +01:00 (the difference from standard time)
            Assert.That(dstInterval.Savings.ToTimeSpan(), Is.EqualTo(TimeSpan.FromHours(1)),
                "Savings during DST should be +01:00");

            // Standard offset should be -05:00 (wall offset - savings)
            Assert.That(dstInterval.StandardOffset.ToTimeSpan(), Is.EqualTo(TimeSpan.FromHours(-5)),
                "Standard offset during DST should be -05:00");

            // During standard time (EST), wall offset is -05:00
            Assert.That(stdInterval.WallOffset.ToTimeSpan(), Is.EqualTo(TimeSpan.FromHours(-5)),
                "Wall offset during standard time should be -05:00");

            // Savings should be zero during standard time
            Assert.That(stdInterval.Savings.ToTimeSpan(), Is.EqualTo(TimeSpan.Zero),
                "Savings during standard time should be zero");

            // Standard offset equals wall offset during standard time
            Assert.That(stdInterval.StandardOffset.ToTimeSpan(), Is.EqualTo(TimeSpan.FromHours(-5)),
                "Standard offset during standard time should be -05:00");
        }
    }

    [TestCase("America/Caracas")]
    [TestCase("America/New_York")]
    //[TestCase("America/Nuuk")]
    [TestCase("Asia/Anadyr")]
    [TestCase("Australia/Eucla")]
    //[TestCase("Australia/Lord_Howe")]
    //[TestCase("UTC")]
    public void VTimeZone_MatchesNodaTimeZoneIntervals(string timeZone)
    {
        var start = Instant.FromUtc(2025, 1, 1, 0, 0);
        var end = Instant.FromUtc(2026, 1, 1, 0, 0);

        var tz = DateTimeZoneProviders.Tzdb[timeZone];
        var vtz = VTimeZone.FromDateTimeZone(tz, start.ToDateTimeUtc(), false).ToDateTimeZone();

        var calIntervals = vtz.GetZoneIntervals(start, end);
        var expectedIntervals = tz.GetZoneIntervals(start, end);

        Assert.That(calIntervals, Is.EqualTo(expectedIntervals));
    }

    [Test]
    public void VTimeZone_MatchesTimeZoneInterval_AtIntervalStart()
    {
        var start = Instant.FromUtc(2025, 1, 1, 0, 0);

        var tz = DateTimeZoneProviders.Tzdb["America/New_York"];
        var vtz = VTimeZone.FromDateTimeZone(tz, start.ToDateTimeUtc(), false).ToDateTimeZone();

        var expectedInterval = tz.GetZoneInterval(start);

        var calInterval = vtz.GetZoneInterval(expectedInterval.Start);

        Assert.That(calInterval, Is.EqualTo(expectedInterval));
    }

    [Test]
    public void VTimeZone_WithRDate()
    {
        // VTIMEZONE of America/New_York from RFC 5545
        var icalString = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:ical.net
            BEGIN:VTIMEZONE
            TZID:America/New_York
            LAST-MODIFIED:20050809T050000Z
            BEGIN:DAYLIGHT
            DTSTART:19670430T020000
            RRULE:FREQ=YEARLY;BYMONTH=4;BYDAY=-1SU;UNTIL=19730429T070000Z
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            BEGIN:STANDARD
            DTSTART:19671029T020000
            RRULE:FREQ=YEARLY;BYMONTH=10;BYDAY=-1SU;UNTIL=20061029T060000Z
            TZOFFSETFROM:-0400
            TZOFFSETTO:-0500
            TZNAME:EST
            END:STANDARD
            BEGIN:DAYLIGHT
            DTSTART:19740106T020000
            RDATE:19750223T020000
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            BEGIN:DAYLIGHT
            DTSTART:19760425T020000
            RRULE:FREQ=YEARLY;BYMONTH=4;BYDAY=-1SU;UNTIL=19860427T070000Z
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            BEGIN:DAYLIGHT
            DTSTART:19870405T020000
            RRULE:FREQ=YEARLY;BYMONTH=4;BYDAY=1SU;UNTIL=20060402T070000Z
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            BEGIN:DAYLIGHT
            DTSTART:20070311T020000
            RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=2SU
            TZOFFSETFROM:-0500
            TZOFFSETTO:-0400
            TZNAME:EDT
            END:DAYLIGHT
            BEGIN:STANDARD
            DTSTART:20071104T020000
            RRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=1SU
            TZOFFSETFROM:-0400
            TZOFFSETTO:-0500
            TZNAME:EST
            END:STANDARD
            END:VTIMEZONE
            BEGIN:VEVENT
            DTSTART;TZID=America/New_York:19740223T010000
            DTEND;TZID=America/New_York:19740223T040000
            SUMMARY:Test Event
            RRULE:FREQ=YEARLY
            UID:test@example.com
            END:VEVENT
            BEGIN:VEVENT
            DTSTART;TZID=America/New_York:19740223T020000
            DTEND;TZID=America/New_York:19740223T040000
            SUMMARY:Test Event2
            RRULE:FREQ=YEARLY
            UID:test2@example.com
            END:VEVENT
            END:VCALENDAR
            """;

        var calendar = _serializerSwitch.Deserialize<Calendar>(icalString)!;

        var tz = calendar.TimeZoneProvider["America/New_York"];
        var occurrencesWithNodaTimeZone = calendar.GetOccurrences(tz)
            .Take(6)
            // Convert to OffsetDateTime to compare with different DateTimeZone
            .Select(x => (x.Start.ToOffsetDateTime(), x.End.ToOffsetDateTime()))
            .ToList();

        // Only use calendar time zones
        calendar.TimeZoneProvider = calendar.CreateTimeZoneProvider();

        var vtz = calendar.TimeZoneProvider["America/New_York"];
        var occurrencesWithVTimeZone = calendar.GetOccurrences(vtz)
            .Take(6)
            // Convert to OffsetDateTime to compare with different DateTimeZone
            .Select(x => (x.Start.ToOffsetDateTime(), x.End.ToOffsetDateTime()))
            .ToList();

        Assert.That(occurrencesWithVTimeZone, Is.EqualTo(occurrencesWithNodaTimeZone));
    }

    [Test, Category("VTimeZone")]
    public void VTimeZoneProperties()
    {
        var tz = new VTimeZone("Europe/Berlin")
        {
            Url = new Uri("http://example.com/tz")
        };
        tz.TzId = "europe/berlin";

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tz.TzId, Is.EqualTo("Europe/Berlin"));
            Assert.That(tz.Url, Is.EqualTo(new Uri("http://example.com/tz")));
            Assert.That(tz.Location, Is.EqualTo("Europe/Berlin"));
            Assert.That(new VTimeZone(" ").TzId, Is.Null);
        }

        tz.TzId = "";
        Assert.That(tz.Properties.Get<string>("TZID"), Is.Null);
    }

    [TestCase(2024)]
    [TestCase(1896)]
    [Category("VTimeZone")]
    public void FromDateTimeZoneSupportsLeapDay(int year)
    {
        var tz = VTimeZone.FromDateTimeZone("Europe/Berlin", new DateTime(year, 2, 29), true);

        Assert.That(tz.TimeZoneInfos, Is.Not.Empty);
    }

    [Test, Category("VTimeZone")]
    public void FromLocalTimeZoneUsesSystemDefault()
        => Assert.That(VTimeZone.FromLocalTimeZone().TzId, Is.EqualTo(DateTimeZoneProviders.Tzdb.GetSystemDefault().Id));

    [Test, Category("VTimeZone")]
    public void InvalidVTimeZoneCannotBeConverted()
    {
        var start = new CalDateTime(2000, 1, 1, 0, 0, 0);
        VTimeZoneInfo Info(UtcOffset? from, UtcOffset? to, CalDateTime? dtStart)
            => new("STANDARD") { OffsetFrom = from, OffsetTo = to, DtStart = dtStart };
        VTimeZone Zone(VTimeZoneInfo info)
        {
            var tz = new VTimeZone("Custom");
            tz.AddChild(info);
            return tz;
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => new VTimeZone().ToDateTimeZone(), Throws.InvalidOperationException);
            Assert.That(() => Zone(Info(null, new UtcOffset(TimeSpan.Zero), start)).ToDateTimeZone(), Throws.InvalidOperationException);
            Assert.That(() => Zone(Info(new UtcOffset(TimeSpan.Zero), null, start)).ToDateTimeZone(), Throws.InvalidOperationException);
            Assert.That(() => Zone(Info(new UtcOffset(TimeSpan.Zero), new UtcOffset(TimeSpan.Zero), null)).ToDateTimeZone(), Throws.InvalidOperationException);
        }
    }

    [Test, Category("VTimeZone")]
    public void TimeZoneProvidersResolveIdsAndDefaults()
    {
        var systemDefault = DateTimeZoneProviders.Tzdb.GetSystemDefault();
        var combined = CalendarTimeZoneProviders.Combine(new Calendar().CreateTimeZoneProvider(), CalendarTimeZoneProviders.TzdbWithAliases);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliases["/Europe/Berlin"].Id, Is.EqualTo("Europe/Berlin"));
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliasesIgnoreCase["/europe/berlin"].Id, Is.EqualTo("Europe/Berlin"));
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliases.GetSystemDefault(), Is.EqualTo(systemDefault));
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliasesIgnoreCase.GetSystemDefault(), Is.EqualTo(systemDefault));
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliasesIgnoreCase.VersionId, Is.EqualTo(DateTimeZoneProviders.Tzdb.VersionId));
            Assert.That(CalendarTimeZoneProviders.TzdbWithAliasesIgnoreCase.Ids, Is.EqualTo(DateTimeZoneProviders.Tzdb.Ids));
            Assert.That(combined.GetSystemDefault(), Is.EqualTo(systemDefault));
            Assert.That(() => CalendarTimeZoneProviders.Combine(new Calendar().CreateTimeZoneProvider()).GetSystemDefault(), Throws.TypeOf<DateTimeZoneNotFoundException>());
        }
    }

    [Test, Category("VTimeZone")]
    public void EventBeforeFirstOnsetUsesEarliestOffsetFrom()
    {
        var cal = CreateCalendarWithCustomEvent(new CalDateTime(1990, 6, 1, 10, 0, 0, "Custom"));
        cal.Events[0]!.RecurrenceRule = new RecurrenceRule(FrequencyType.Yearly);
        // The block with the earliest onset is not listed first
        cal.AddTimeZone(CreateCustomTimeZone(
            ("STANDARD", new CalDateTime(2007, 11, 4, 2, 0, 0), -4, -5, "FREQ=YEARLY;BYDAY=1SU;BYMONTH=11"),
            ("DAYLIGHT", new CalDateTime(2007, 3, 11, 2, 0, 0), -5, -4, "FREQ=YEARLY;BYDAY=2SU;BYMONTH=3")));

        var starts = cal.GetOccurrences(DateTimeZone.Utc).Take(19).Select(x => x.Start.ToInstant()).ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(starts[0], Is.EqualTo(Instant.FromUtc(1990, 6, 1, 15, 0)));
            Assert.That(starts[16], Is.EqualTo(Instant.FromUtc(2006, 6, 1, 15, 0)));
            Assert.That(starts[17], Is.EqualTo(Instant.FromUtc(2007, 6, 1, 14, 0)));
            Assert.That(starts[18], Is.EqualTo(Instant.FromUtc(2008, 6, 1, 14, 0)));
        }
    }

    [Test, Category("VTimeZone")]
    public void IntervalBeforeFirstOnsetEndsAtFirstOnset()
    {
        var tz = CreateCustomTimeZone(
            ("DAYLIGHT", new CalDateTime(2007, 3, 11, 2, 0, 0), -5, -4, "FREQ=YEARLY;BYDAY=2SU;BYMONTH=3"),
            ("STANDARD", new CalDateTime(2007, 11, 4, 2, 0, 0), -4, -5, "FREQ=YEARLY;BYDAY=1SU;BYMONTH=11"))
            .ToDateTimeZone();
        var firstOnset = Instant.FromUtc(2007, 3, 11, 7, 0);

        var longBefore = tz.GetZoneInterval(Instant.FromUtc(1601, 1, 1, 0, 0));
        var before = tz.GetZoneInterval(firstOnset - NodaTime.Duration.Epsilon);
        var after = tz.GetZoneInterval(firstOnset);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(longBefore, Is.EqualTo(before));
            Assert.That(before.HasStart, Is.False);
            Assert.That(before.End, Is.EqualTo(firstOnset));
            Assert.That(before.WallOffset, Is.EqualTo(Offset.FromHours(-5)));
            Assert.That(after.Start, Is.EqualTo(firstOnset));
            Assert.That(after.WallOffset, Is.EqualTo(Offset.FromHours(-4)));
        }
    }

    [Test, Category("VTimeZone")]
    public void SingleObservanceUsesOffsetFromBeforeOnset()
    {
        var tz = CreateCustomTimeZone(("STANDARD", new CalDateTime(2007, 3, 11, 2, 0, 0), -5, -4, null))
            .ToDateTimeZone();
        var onset = Instant.FromUtc(2007, 3, 11, 7, 0);

        var before = tz.GetZoneInterval(Instant.FromUtc(1990, 1, 1, 0, 0));
        var after = tz.GetZoneInterval(onset);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(before.HasStart, Is.False);
            Assert.That(before.End, Is.EqualTo(onset));
            Assert.That(before.WallOffset, Is.EqualTo(Offset.FromHours(-5)));
            Assert.That(after.Start, Is.EqualTo(onset));
            Assert.That(after.HasEnd, Is.False);
            Assert.That(after.WallOffset, Is.EqualTo(Offset.FromHours(-4)));
        }
    }

    [Test, Category("VTimeZone")]
    public void OneTimeChangesOnlyUseOffsetFromBeforeFirstOnset()
    {
        var tz = CreateCustomTimeZone(
            ("STANDARD", new CalDateTime(2000, 1, 1, 0, 0, 0), 1, 2, null),
            ("STANDARD", new CalDateTime(2010, 1, 1, 0, 0, 0), 2, 3, null))
            .ToDateTimeZone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tz.GetUtcOffset(Instant.FromUtc(1990, 1, 1, 0, 0)), Is.EqualTo(Offset.FromHours(1)));
            // Changes more than a year in the past are not found. That must not
            // be mistaken for a date before the first onset.
            Assert.That(() => tz.GetUtcOffset(Instant.FromUtc(2009, 6, 1, 0, 0)), Throws.InvalidOperationException);
            Assert.That(() => tz.GetUtcOffset(Instant.FromUtc(2020, 1, 1, 0, 0)), Throws.InvalidOperationException);
        }
    }

    [TestCase("AddTimeZone")]
    [TestCase("TimeZones")]
    [TestCase("AddChild")]
    [Category("VTimeZone")]
    public void TimeZoneAddedAfterEvaluationIsFound(string method)
    {
        var cal = new Calendar();
        cal.Events.Add(new CalendarEvent { Start = new CalDateTime(2024, 1, 1, 10, 0, 0, "Europe/Berlin") });
        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Count(), Is.EqualTo(1));

        var tz = CreateFixedTimeZone(3);
        switch (method)
        {
            case "AddTimeZone": cal.AddTimeZone(tz); break;
            case "TimeZones": cal.TimeZones.Add(tz); break;
            case "AddChild": cal.AddChild(tz); break;
        }
        cal.Events.Add(new CalendarEvent { Start = new CalDateTime(2024, 1, 2, 10, 0, 0, "Custom") });

        var starts = cal.GetOccurrences(DateTimeZone.Utc).Select(x => x.Start.ToInstant());

        Assert.That(starts, Is.EqualTo(new[] { Instant.FromUtc(2024, 1, 1, 9, 0), Instant.FromUtc(2024, 1, 2, 7, 0) }));
    }

    [TestCase("TimeZones.Remove")]
    [TestCase("TimeZones.Clear")]
    [TestCase("RemoveChild")]
    [TestCase("Children.Clear")]
    [Category("VTimeZone")]
    public void TimeZoneRemovedAfterEvaluationIsNotFound(string method)
    {
        var cal = CreateCalendarWithCustomEvent(new CalDateTime(2024, 1, 1, 10, 0, 0, "Custom"));
        var tz = cal.AddTimeZone(CreateFixedTimeZone(3));
        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Count(), Is.EqualTo(1));

        switch (method)
        {
            case "TimeZones.Remove": cal.TimeZones.Remove(tz); break;
            case "TimeZones.Clear": cal.TimeZones.Clear(); break;
            case "RemoveChild": cal.RemoveChild(tz); break;
            case "Children.Clear": cal.Children.Clear(); break;
        }

        Assert.That(cal.TimeZoneProvider.GetZoneOrNull("Custom"), Is.Null);
    }

    [Test, Category("VTimeZone")]
    public void TimeZoneReplacedAfterEvaluationUsesNewOffset()
    {
        var cal = CreateCalendarWithCustomEvent(new CalDateTime(2024, 1, 1, 10, 0, 0, "Custom"));
        var tz = cal.AddTimeZone(CreateFixedTimeZone(3));
        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Single().Start.ToInstant(), Is.EqualTo(Instant.FromUtc(2024, 1, 1, 7, 0)));

        cal.TimeZones.Remove(tz);
        cal.TimeZones.Add(CreateFixedTimeZone(5));

        Assert.That(cal.GetOccurrences(DateTimeZone.Utc).Single().Start.ToInstant(), Is.EqualTo(Instant.FromUtc(2024, 1, 1, 5, 0)));
    }

    [Test, Category("VTimeZone")]
    public void DefaultTimeZoneProviderIsKeptWhenOtherComponentsChange()
    {
        var cal = new Calendar();
        cal.AddTimeZone(CreateFixedTimeZone(3));
        var provider = cal.TimeZoneProvider;

        cal.Events.Add(new CalendarEvent());

        Assert.That(cal.TimeZoneProvider, Is.SameAs(provider));
    }

    [Test, Category("VTimeZone")]
    public void CallerSetTimeZoneProviderIsKeptWhenTimeZonesChange()
    {
        var cal = new Calendar();
        // Replace a default provider that has already been created
        Assert.That(cal.TimeZoneProvider.GetZoneOrNull("Custom"), Is.Null);
        cal.TimeZoneProvider = DateTimeZoneProviders.Tzdb;

        var tz = cal.AddTimeZone(CreateFixedTimeZone(3));
        Assert.That(cal.TimeZoneProvider, Is.SameAs(DateTimeZoneProviders.Tzdb));

        cal.TimeZones.Remove(tz);
        Assert.That(cal.TimeZoneProvider, Is.SameAs(DateTimeZoneProviders.Tzdb));
    }

    private static Calendar CreateCalendarWithCustomEvent(CalDateTime start)
    {
        var cal = new Calendar();
        cal.Events.Add(new CalendarEvent { Start = start });
        return cal;
    }

    private static VTimeZone CreateFixedTimeZone(int offset)
        => CreateCustomTimeZone(("STANDARD", new CalDateTime(1970, 1, 1, 0, 0, 0), offset, offset, null));

    private static VTimeZone CreateCustomTimeZone(params (string Name, CalDateTime Start, int From, int To, string? Rule)[] infos)
    {
        var tz = new VTimeZone("Custom");
        foreach (var info in infos)
        {
            tz.AddChild(new VTimeZoneInfo(info.Name)
            {
                Start = info.Start,
                OffsetFrom = new UtcOffset(TimeSpan.FromHours(info.From)),
                OffsetTo = new UtcOffset(TimeSpan.FromHours(info.To)),
                RecurrenceRule = info.Rule == null ? null : new RecurrenceRule(info.Rule)
            });
        }
        return tz;
    }
}
