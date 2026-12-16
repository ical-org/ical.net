//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using NUnit.Framework;

namespace Ical.Net.Tests;

internal class SerializeAsyncTests
{
    [Test]
    public async Task SerializeRoundTrip_Stream()
    {
        var ics = IcsFiles.Event4;

        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(ics));

        var options = new CalendarSerializerOptions
        {
            OrderComponentProperties = false
        };

        var cal = await CalendarSerializer.DeserializeAsync<Calendar>(icsStream, options);

        using var outputStream = new MemoryStream();

        await CalendarSerializer.SerializeAsync(outputStream, cal, options);
        outputStream.Position = 0;

        using var reader = new StreamReader(outputStream);
        var output = await reader.ReadToEndAsync();

        Assert.That(output, Is.EqualTo(ics));
    }

    [Test]
    public async Task SerializeAsync_SmallCalendarFlushesAtCompletion()
    {
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(IcsFiles.Event4));
        var cal = await CalendarSerializer.DeserializeAsync<Calendar>(icsStream);
        using var outputStream = new TrackingMemoryStream();

        await CalendarSerializer.SerializeAsync(outputStream, cal);

        Assert.That(outputStream.FlushCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SerializeAsync_LargeCalendarMatchesSerialize()
    {
        var cal = CreateLargeCalendar();
        using var outputStream = new TrackingMemoryStream();

        await CalendarSerializer.SerializeAsync(outputStream, cal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Encoding.UTF8.GetString(outputStream.ToArray()), Is.EqualTo(CalendarSerializer.Serialize(cal)));
            Assert.That(outputStream.FlushCount, Is.GreaterThan(1));
        }
    }

    [Test]
    public void SerializeAsync_CanceledTokenThrows()
    {
        using var outputStream = new MemoryStream();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(async () => await CalendarSerializer.SerializeAsync(outputStream, CreateLargeCalendar(), cancellationToken: cts.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task DeserializeAsync_PartialReadsMatchDeserialize()
    {
        var ics = CalendarSerializer.Serialize(CreateLargeCalendar());
        using var icsStream = new PartialReadStream(Encoding.UTF8.GetBytes(ics));

        var cal = await CalendarSerializer.DeserializeAsync<Calendar>(icsStream);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cal.Events, Has.Count.EqualTo(500));
            Assert.That(CalendarSerializer.Serialize(cal), Is.EqualTo(ics));
        }
    }

    [Test]
    public void DeserializeAsync_EmptyStreamThrows()
    {
        using var icsStream = new MemoryStream();

        Assert.That(async () => await CalendarSerializer.DeserializeAsync<Calendar>(icsStream),
            Throws.InstanceOf<SerializationException>().With.Message.EqualTo("Unable to deserialize component"));
    }

    [Test]
    public void DeserializeAsync_UnclosedComponentThrows()
    {
        const string ics = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:Test
            BEGIN:VEVENT
            UID:test@example.com
            """;
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(ics));

        Assert.That(async () => await CalendarSerializer.DeserializeAsync<Calendar>(icsStream),
            Throws.InstanceOf<SerializationException>().With.Message.StartsWith("Missing end of component"));
    }

    [Test]
    public void DeserializeAsync_CanceledTokenThrows()
    {
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(IcsFiles.Event4));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(async () => await CalendarSerializer.DeserializeAsync<Calendar>(icsStream, cancellationToken: cts.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task DeserializeCollectionAsync_ReadsAllCalendars()
    {
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(IcsFiles.EmptyLines2));

        var calendars = await CalendarSerializer.DeserializeCollectionAsync<Calendar>(icsStream);

        Assert.That(calendars, Has.Count.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(calendars[0].Events, Has.Count.EqualTo(2));
            Assert.That(calendars[1].Events, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public async Task DeserializeCollectionAsync_EmptyStreamReturnsEmptyList()
    {
        using var icsStream = new MemoryStream();

        var calendars = await CalendarSerializer.DeserializeCollectionAsync<Calendar>(icsStream);

        Assert.That(calendars, Is.Empty);
    }

#if NET10_0_OR_GREATER
    [Test]
    public async Task DeserializeAsyncEnumerable_ReadsAllCalendars()
    {
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(IcsFiles.EmptyLines2));
        var calendars = new List<Calendar>();

        await foreach (var cal in CalendarSerializer.DeserializeAsyncEnumerable(icsStream))
        {
            calendars.Add(cal);
        }

        Assert.That(calendars, Has.Count.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(calendars[0].Events, Has.Count.EqualTo(2));
            Assert.That(calendars[1].Events, Has.Count.EqualTo(2));
        }
    }
#endif

    private static Calendar CreateLargeCalendar()
    {
        var cal = new Calendar();
        for (var i = 0; i < 500; i++)
        {
            cal.Events.Add(new CalendarEvent
            {
                Uid = $"event-{i}@example.com",
                DtStamp = new CalDateTime(2025, 1, 1, 0, 0, 0, CalDateTime.UtcTzId),
                Start = new CalDateTime(2025, 1 + i % 12, 1 + i % 28),
                Summary = $"Event {i}",
                Description = $"A description long enough to be folded across more than one line, for event number {i}."
            });
        }

        return cal;
    }

#if NET10_0_OR_GREATER
    [Test]
    public async Task DeserializeAsyncEnumerable_CancelBetweenCalendarsThrows()
    {
        using var icsStream = new MemoryStream(Encoding.UTF8.GetBytes(IcsFiles.EmptyLines2));
        using var cts = new CancellationTokenSource();
        await using var calendars = CalendarSerializer.DeserializeAsyncEnumerable(icsStream, cancellationToken: cts.Token)
            .GetAsyncEnumerator();

        Assert.That(await calendars.MoveNextAsync(), Is.True);
        cts.Cancel();

        Assert.That(async () => await calendars.MoveNextAsync(), Throws.InstanceOf<System.OperationCanceledException>());
    }
#endif

    private sealed class TrackingMemoryStream : MemoryStream
    {
        public int FlushCount { get; private set; }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            FlushCount++;
            return base.FlushAsync(cancellationToken);
        }
    }

    // Returns at most a few bytes per read so content lines span several reads.
    private sealed class PartialReadStream(byte[] buffer) : MemoryStream(buffer)
    {
        private const int MaxRead = 7;

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => base.ReadAsync(buffer, offset, Math.Min(count, MaxRead), cancellationToken);

#if NET8_0_OR_GREATER
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(buffer.Length, MaxRead)], cancellationToken);
#endif
    }
}
