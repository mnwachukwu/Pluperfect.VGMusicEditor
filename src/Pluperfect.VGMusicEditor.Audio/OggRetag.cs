using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>An OGG Vorbis file with its loop tags replaced and its audio pages copied byte for byte.</summary>
public static class OggRetag
{
    private const byte Continued = 0x01, FirstPage = 0x02;
    private static readonly string[] LoopKeys = ["LOOPSTART", "LOOPLENGTH", "LOOPEND"];
    private static readonly uint[] CrcTable = MakeCrcTable();

    private readonly record struct Page(int Offset, int Length, byte Flags, uint Serial, byte[] Lacing, int Body);

    /// <summary>The file with new loop tags, or null when it is not one Vorbis stream whose headers end a page.</summary>
    public static byte[]? Retagged(byte[] file, (long Start, long Length)? loop)
    {
        if (Pages(file) is not { Count: > 0 } pages) return null;
        uint serial = pages[0].Serial;
        if ((pages[0].Flags & FirstPage) == 0 || pages.Skip(1).Any(p => p.Serial != serial || (p.Flags & FirstPage) != 0)) return null;

        if (Headers(file, pages) is not ({ } headers, int headerPages)) return null;
        if (!IsHeader(headers[0], 1) || !IsHeader(headers[1], 3) || !IsHeader(headers[2], 5)) return null;
        if (Comments(headers[1], loop) is not { } comments) return null;

        using var output = new MemoryStream(file.Length + 256);
        uint sequence = 0;
        WritePackets(output, serial, ref sequence, [headers[0]], FirstPage);
        WritePackets(output, serial, ref sequence, [comments, headers[2]], 0);

        foreach (var page in pages.Skip(headerPages))
        {
            var copy = file.AsSpan(page.Offset, page.Length).ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(18), sequence++);
            Seal(copy);
            output.Write(copy);
        }

        return output.ToArray();
    }

    private static List<Page>? Pages(byte[] file)
    {
        var pages = new List<Page>();
        for (int at = 0; at < file.Length;)
        {
            if (at + 27 > file.Length || !file.AsSpan(at, 4).SequenceEqual("OggS"u8) || file[at + 4] != 0) return null;
            int count = file[at + 26];
            if (at + 27 + count > file.Length) return null;

            var lacing = file.AsSpan(at + 27, count).ToArray();
            int length = 27 + count + lacing.Sum(l => (int)l);
            if (at + length > file.Length) return null;

            pages.Add(new Page(at, length, file[at + 5], BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 14)), lacing, at + 27 + count));
            at += length;
        }

        return pages;
    }

    /// <summary>The three header packets, and how many pages they fill; null when audio shares their last page.</summary>
    private static (byte[][], int)? Headers(byte[] file, List<Page> pages)
    {
        var packets = new List<byte[]>();
        var packet = new MemoryStream();

        for (int p = 0; p < pages.Count; p++)
        {
            int at = pages[p].Body;
            foreach (byte length in pages[p].Lacing)
            {
                if (packets.Count == 3) return null;
                packet.Write(file, at, length);
                at += length;
                if (length < 255)
                {
                    packets.Add(packet.ToArray());
                    packet.SetLength(0);
                }
            }

            if (packets.Count == 3) return ([.. packets], p + 1);
        }

        return null;
    }

    private static bool IsHeader(byte[] packet, byte type) =>
        packet.Length > 7 && packet[0] == type && packet.AsSpan(1, 6).SequenceEqual("vorbis"u8);

    /// <summary>The comment header with every loop tag replaced by <paramref name="loop"/>'s, the rest kept in order.</summary>
    private static byte[]? Comments(byte[] header, (long Start, long Length)? loop)
    {
        var reader = new CommentReader(header, 7);
        if (reader.Block() is not { } vendor || reader.Number() is not { } count) return null;

        var kept = new List<byte[]>();
        for (uint i = 0; i < count; i++)
        {
            if (reader.Block() is not { } comment) return null;
            string text = Encoding.UTF8.GetString(comment);
            int equals = text.IndexOf('=', StringComparison.Ordinal);
            string key = equals < 0 ? text : text[..equals];
            if (!LoopKeys.Contains(key, StringComparer.OrdinalIgnoreCase)) kept.Add(comment);
        }

        if (loop is { } tags)
        {
            kept.Add(Encoding.UTF8.GetBytes("LOOPSTART=" + tags.Start.ToString(CultureInfo.InvariantCulture)));
            kept.Add(Encoding.UTF8.GetBytes("LOOPLENGTH=" + tags.Length.ToString(CultureInfo.InvariantCulture)));
        }

        using var output = new MemoryStream();
        output.Write(header, 0, 7);
        WriteBlock(output, vendor);
        WriteNumber(output, (uint)kept.Count);
        foreach (var comment in kept) WriteBlock(output, comment);
        output.WriteByte(1);
        return output.ToArray();
    }

    /// <summary>Pages <paramref name="packets"/> so the last one ends its page, as Vorbis needs before the audio.</summary>
    private static void WritePackets(Stream output, uint serial, ref uint sequence, byte[][] packets, byte flags)
    {
        var segments = new List<(byte[] Packet, int Offset, int Length)>();
        foreach (var packet in packets)
        {
            for (int offset = 0; ; offset += 255)
            {
                int length = Math.Min(255, packet.Length - offset);
                segments.Add((packet, offset, length));
                if (length < 255) break;
            }
        }

        for (int first = 0; first < segments.Count; first += 255)
        {
            var page = segments.Skip(first).Take(255).ToList();
            int body = page.Sum(s => s.Length);
            var bytes = new byte[27 + page.Count + body];

            "OggS"u8.CopyTo(bytes);
            bytes[5] = (byte)(flags | (page[0].Offset > 0 ? Continued : 0));
            // A page that ends no packet has no granule position.
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(6), page.Any(s => s.Length < 255) ? 0 : -1);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(14), serial);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(18), sequence++);
            bytes[26] = (byte)page.Count;

            int at = 27 + page.Count;
            for (int i = 0; i < page.Count; i++)
            {
                bytes[27 + i] = (byte)page[i].Length;
                page[i].Packet.AsSpan(page[i].Offset, page[i].Length).CopyTo(bytes.AsSpan(at));
                at += page[i].Length;
            }

            Seal(bytes);
            output.Write(bytes);
            flags = 0;
        }
    }

    private static void WriteBlock(Stream output, byte[] block)
    {
        WriteNumber(output, (uint)block.Length);
        output.Write(block);
    }

    private static void WriteNumber(Stream output, uint number)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, number);
        output.Write(bytes);
    }

    /// <summary>Sets the page's checksum: Ogg's CRC-32, polynomial 0x04C11DB7, taken with the field zeroed.</summary>
    private static void Seal(byte[] page)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(22), 0);
        uint crc = 0;
        foreach (byte b in page) crc = (crc << 8) ^ CrcTable[(crc >> 24) ^ b];
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(22), crc);
    }

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint r = i << 24;
            for (int k = 0; k < 8; k++) r = (r & 0x80000000) != 0 ? (r << 1) ^ 0x04C11DB7 : r << 1;
            table[i] = r;
        }

        return table;
    }

    /// <summary>Reads the comment header's little-endian lengths and the blocks they measure.</summary>
    private sealed class CommentReader(byte[] bytes, int at)
    {
        public uint? Number()
        {
            if (at + 4 > bytes.Length) return null;
            uint number = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));
            at += 4;
            return number;
        }

        public byte[]? Block()
        {
            if (Number() is not { } length || length > bytes.Length - at) return null;
            var block = bytes.AsSpan(at, (int)length).ToArray();
            at += (int)length;
            return block;
        }
    }
}
