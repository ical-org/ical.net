//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using Ical.Net.Serialization;
using Ical.Net.Utility;
using NUnit.Framework;

namespace Ical.Net.Tests;

internal class CalendarReaderTests
{
    private class OneByteStream(byte[] buffer) : MemoryStream(buffer)
    {
        public override int Read(byte[] buffer, int offset, int count)
            => base.Read(buffer, offset, 1);
    }

    [Test]
    public void ReadsUntilEntireContentLineIsBuffered()
    {
        var data = """
            DESCRIPTION:This line is folded
              and ends here

            """u8;

        // Stream reads one byte at a time. This is to verify
        // that the reader will read from the stream repeatedly
        // until an entire content line is found.
        var stream = new OneByteStream(data.ToArray());
        var reader = new CalendarReader(stream);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reader.ReadContentLine(), Is.True);
            Assert.That(reader.ReadName(), Is.EqualTo("DESCRIPTION"));
            Assert.That(reader.GetTextValue(), Is.EqualTo("This line is folded and ends here"));
        }
    }

    private class ChunkedStream(byte[] buffer, int chunkSize) : MemoryStream(buffer)
    {
        public override int Read(byte[] buffer, int offset, int count)
            => base.Read(buffer, offset, Math.Min(count, chunkSize));
    }

    [Test]
    public void ReadsContentLinesSpanningBufferRefills()
    {
        var values = Enumerable.Range(0, 200)
            .Select(i => new string((char) ('a' + i % 26), i * 37 % 1000))
            .Append(new string('z', 40000))
            .Append("end")
            .ToList();

        var data = new StringBuilder();
        for (var i = 0; i < values.Count; i++)
        {
            data.FoldLines($"X-N{i}:{values[i]}");
        }

        var stream = new ChunkedStream(Encoding.UTF8.GetBytes(data.ToString()), 1013);
        var reader = new CalendarReader(stream);

        for (var i = 0; i < values.Count; i++)
        {
            Assert.That(reader.ReadContentLine(), Is.True);
            Assert.That(reader.ReadName(), Is.EqualTo($"X-N{i}"));
            Assert.That(reader.GetTextValue(), Is.EqualTo(values[i]));
        }

        Assert.That(reader.ReadContentLine(), Is.False);
    }

    private static CalendarReader ReadLine(string line)
    {
        var reader = new CalendarReader(new MemoryStream(Encoding.UTF8.GetBytes(line + "\r\n")));
        reader.ReadContentLine();
        reader.ReadName();
        return reader;
    }

    [Test]
    public async Task EmptyStreamHasNoContentLine()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(new CalendarReader(new MemoryStream()).ReadContentLine(), Is.False);
            Assert.That(await new CalendarReader(new MemoryStream()).ReadContentLineAsync(), Is.False);
        }
    }

    [Test]
    public void ReadsLinesLongerThanTheBuffer()
    {
        var value = new string('a', 40000);
        var reader = ReadLine("DESCRIPTION:" + value);

        Assert.That(reader.GetTextValue(), Is.EqualTo(value));
    }

    [Test]
    public void TypedValuesReturnFalseForInvalidData()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReadLine("X:FALSE").TryGetBoolean(out var boolean) && !boolean, Is.True);
            Assert.That(ReadLine("X:maybe").TryGetBoolean(out _), Is.False);
            Assert.That(ReadLine("X:abc").TryGetInteger(out _), Is.False);
            Assert.That(ReadLine("X:abc").TryGetUtcOffset(out _), Is.False);
            Assert.That(ReadLine("X:abc").TryGetDuration(out _), Is.False);
            Assert.That(ReadLine("X;A=1").TryGetDuration(out _), Is.False);
            Assert.That(ReadLine("X:http://[").TryGetUri(out _), Is.False);
            Assert.That(ReadLine("X:http://[").TryGetCalAddress(out _), Is.False);
            Assert.That(ReadLine("X;A=1").GetTextValue(), Is.Empty);
        }
    }

    [Test]
    public void UnterminatedParameterValueIsNotRead()
    {
        var reader = ReadLine("X;A=1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reader.TryReadParameterName(out var name), Is.True);
            Assert.That(name, Is.EqualTo("A"));
            Assert.That(reader.TryReadParameterValue(out _), Is.False);
        }
    }

    [Test]
    public void ReadsBase64Values()
    {
        var empty = ReadLine("X:");
        empty.ReadNextValueAsBase64();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(empty.ReadBinaryValue(), Is.Empty);
            Assert.That(() => ReadLine("X:!!!").ReadNextValueAsBase64(), Throws.TypeOf<SerializationException>());
        }
    }
}
