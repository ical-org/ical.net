//
// Copyright ical.net project maintainers and contributors.
// Licensed under the MIT license.
//

using System;
using System.IO;
using System.Linq;
using System.Text;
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
}
