using System.Buffers.Binary;
using System.IO.Compression;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>
/// Reads the heart rate out of a workout's original file. Garmin's all-day heart rate has a reading every two minutes; the
/// FIT file the watch recorded has one every second or so. Only what's needed of the format: the "record" messages
/// (number 20) and their timestamp (field 253) and heart rate (field 3). Pure, unit-tested.
/// </summary>
internal static class FitHeartRate
{
    private const int MaxFitBytes = 60 * 1024 * 1024;
    private const int RecordMessage = 20;

    /// <summary>FIT counts seconds from 31 December 1989.</summary>
    private static readonly DateTime Epoch = new(1989, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Reads a download: a zip with a .fit inside, or the .fit itself.</summary>
    /// <param name="file">The bytes.</param>
    /// <returns>The readings (UTC), in file order; empty when there's nothing to read.</returns>
    public static List<(DateTime At, int Bpm)> Read(byte[] file)
    {
        try
        {
            if (file.Length > 4 && file[0] == 'P' && file[1] == 'K')
            {
                using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
                var entry = zip.Entries.FirstOrDefault(static item => item.Name.EndsWith(".fit", StringComparison.OrdinalIgnoreCase));
                if (entry is null || entry.Length > MaxFitBytes)
                {
                    return [];
                }

                using var stream = entry.Open();
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                file = copy.ToArray();
            }

            return Parse(file);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or IndexOutOfRangeException or IOException)
        {
            return [];
        }
    }

    private static List<(DateTime At, int Bpm)> Parse(byte[] file)
    {
        var readings = new List<(DateTime At, int Bpm)>();
        if (file.Length < 14 || file[8] != '.' || file[9] != 'F' || file[10] != 'I' || file[11] != 'T')
        {
            return readings;
        }

        int at = file[0];
        var end = (int)Math.Min(file.Length, at + (long)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)));
        var shapes = new Shape?[16];
        uint last = 0;
        while (at < end)
        {
            var header = file[at++];
            var compressed = (header & 0x80) != 0;
            var local = compressed ? (header >> 5) & 0x03 : header & 0x0F;
            if (!compressed && (header & 0x40) != 0)
            {
                shapes[local] = Shape.Read(file, ref at, (header & 0x20) != 0);
                continue;
            }

            if (shapes[local] is not { } shape || at + shape.Size > end)
            {
                break;   // a damaged file: keep what was read
            }

            if (shape.TimeAt >= 0)
            {
                var span = file.AsSpan(at + shape.TimeAt);
                last = shape.BigEndian ? BinaryPrimitives.ReadUInt32BigEndian(span) : BinaryPrimitives.ReadUInt32LittleEndian(span);
            }
            else if (compressed)
            {
                // Five bits of the time: they roll over every 32 seconds.
                var offset = (uint)(header & 0x1F);
                last = (last & ~0x1Fu) + offset + (offset < (last & 0x1F) ? 32u : 0u);
            }

            if (shape.Global == RecordMessage && shape.BpmAt >= 0 && last > 0 && file[at + shape.BpmAt] is >= 25 and <= 250 and var bpm)
            {
                readings.Add((Epoch.AddSeconds(last), bpm));
            }

            at += shape.Size;
        }

        return readings;
    }

    /// <summary>What the messages of one local type look like.</summary>
    private sealed record Shape(int Global, bool BigEndian, int Size, int TimeAt, int BpmAt)
    {
        public static Shape Read(byte[] file, ref int at, bool developer)
        {
            var big = file[at + 1] == 1;
            var global = big ? BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 2)) : BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at + 2));
            int fields = file[at + 4], size = 0, time = -1, bpm = -1;
            at += 5;
            for (var i = 0; i < fields; i++, at += 3)
            {
                if (file[at] == 253 && file[at + 1] == 4)
                {
                    time = size;
                }
                else if (file[at] == 3 && file[at + 1] == 1)
                {
                    bpm = size;
                }

                size += file[at + 1];
            }

            if (developer)
            {
                int extra = file[at++];
                for (var i = 0; i < extra; i++, at += 3)
                {
                    size += file[at + 1];
                }
            }

            return new Shape(global, big, size, time, bpm);
        }
    }
}
