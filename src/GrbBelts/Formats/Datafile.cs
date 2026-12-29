using System.Buffers.Binary;
using System.Text;

namespace GrbBelts.Formats;

/// <summary>One datafile record: u32 type, u32 len, u32 nameLen, name, u8 0, body. Bytes = the whole record. Never changed in place: an edit makes a new one.</summary>
public sealed class DatafileRecord
{
    public ulong Id;
    public uint Type;
    public string Name = "";
    public byte[] Bytes = [];
    /// <summary>The byte after the name is not 0 (Animation records have that): its layout is not interpreted, it is carried as it is.</summary>
    public bool Opaque;
}

/// <summary>Datafile reader and writer. The writer keeps what a mod tool left around the blocks.</summary>
public static class DatafileCodec
{
    /// <summary>All blocks decoded, chunk by chunk. Block 1 = the table; its length is returned.</summary>
    public static byte[] Decode(ReadOnlySpan<byte> payload, OodleDecompressor? oodle, out int block1Length, out int trailerOffset)
    {
        var blocks = CompressedFileData.ReadBlocks(payload, out trailerOffset);
        var parts = new List<byte[]>(blocks.Sum(b => b.Chunks.Count));
        long made = 0;
        block1Length = 0;
        for (int k = 0; k < blocks.Count; k++)
        {
            made += CompressedFileData.DecodeChunks(payload, blocks[k], oodle, parts);
            if (k == 0) block1Length = checked((int)made);
        }
        return CompressedFileData.Join(parts, made);
    }

    /// <summary>Strict parse: table u16 count + count x (u64 id, u32 size, u16 0); the records tile the rest exactly, each with its own size and ID right. Block 1
    /// is the table, or the table followed by a mod tool's metadata block (<see cref="ToolBlockLength"/>); any other surplus is refused.</summary>
    public static List<DatafileRecord> Parse(ReadOnlySpan<byte> d, int tableBytes)
    {
        if (d.Length < 2 || tableBytes < 2) throw new InvalidDataException($"{d.Length} bytes with a table of {tableBytes}");
        int n = BinaryPrimitives.ReadUInt16LittleEndian(d);
        if (2 + 14 * n != tableBytes && ToolBlockLength(d, tableBytes) == 0) throw new InvalidDataException($"its table of {n} records does not fit its first block of {tableBytes} bytes");
        var list = new List<DatafileRecord>(n);
        int p = tableBytes;
        for (int i = 0; i < n; i++)
        {
            int t = 2 + 14 * i;
            ulong id = BinaryPrimitives.ReadUInt64LittleEndian(d[t..]);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(d[(t + 8)..]);
            if (BinaryPrimitives.ReadUInt16LittleEndian(d[(t + 12)..]) != 0) throw new InvalidDataException($"record {i}: its table row does not end in 0");
            if (p + 13 > d.Length) throw new InvalidDataException($"record {i} lies beyond the end");
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(d[p..]), len = BinaryPrimitives.ReadUInt32LittleEndian(d[(p + 4)..]), nl = BinaryPrimitives.ReadUInt32LittleEndian(d[(p + 8)..]);
            if (p + (long)size > d.Length || 13L + nl > size) throw new InvalidDataException($"record {i}: size {size} beyond the end or smaller than its header");
            bool opaque = d[p + 12 + (int)nl] != 0;
            if (!opaque && (13L + nl + len != size || len < 12 || BinaryPrimitives.ReadUInt64LittleEndian(d[(p + 13 + (int)nl)..]) != id))
                throw new InvalidDataException($"record {i} (0x{id:X}): its size or its own ID does not match the table");
            list.Add(new DatafileRecord { Id = id, Type = type, Name = Encoding.ASCII.GetString(d.Slice(p + 12, (int)nl)), Bytes = d.Slice(p, (int)size).ToArray(), Opaque = opaque });
            p += (int)size;
        }
        if (p != d.Length) throw new InvalidDataException("its records do not fill it");
        return list;
    }

    /// <summary>The length of a mod tool's metadata block after the table in block 1 (at least 25 bytes, the first 0x5D, the u32 12 bytes before its end its own
    /// length), or 0 when there is none of that form.</summary>
    public static int ToolBlockLength(ReadOnlySpan<byte> d, int tableBytes)
    {
        if (d.Length < 2 || tableBytes > d.Length) return 0;
        int n = tableBytes - (2 + 14 * BinaryPrimitives.ReadUInt16LittleEndian(d));
        if (n < 25) return 0;
        var x = d[(tableBytes - n)..tableBytes];
        return x[0] == 0x5D && BinaryPrimitives.ReadUInt32LittleEndian(x[^12..]) == (uint)n ? n : 0;
    }

    /// <summary>A forge entry's payload: the table (and the tool's metadata block as found) and the records, each a block of stored chunks, then the trailer as
    /// found.</summary>
    public static byte[] Build(IReadOnlyList<DatafileRecord> recs, byte[]? toolBlock = null, byte[]? trailer = null)
    {
        if (recs.Count > 65535) throw new RefusalException("LIMIT", TextTable.StopLimitCount, $"{recs.Count} records in a datafile, and 65535 is the most");
        long total = recs.Sum(r => (long)r.Bytes.Length);
        if (total >= CompressedFileData.MaxDecoded - (1 << 20)) throw new RefusalException("LIMIT", TextTable.StopLimitSize, $"{total} bytes in a datafile, and the most is 1 GB");
        using var tm = new MemoryStream();
        using var t = new BinaryWriter(tm);
        t.Write((ushort)recs.Count);
        foreach (var r in recs) { t.Write(r.Id); t.Write((uint)r.Bytes.Length); t.Write((ushort)0); }
        t.Write(toolBlock ?? []);
        t.Flush();
        var records = new byte[total];
        int o = 0;
        foreach (var r in recs) { r.Bytes.CopyTo(records, o); o += r.Bytes.Length; }
        using var ms = new MemoryStream(records.Length + records.Length / 1024 + (int)tm.Length + 4096);
        CompressedFileData.WriteStoredToc(ms, tm.ToArray());
        CompressedFileData.WriteStoredToc(ms, records);
        ms.Write(trailer ?? []);
        return ms.ToArray();
    }

    public static bool IsPrintableAscii(string s) => s.Length > 0 && s.All(c => c >= 0x20 && c <= 0x7E);
}
