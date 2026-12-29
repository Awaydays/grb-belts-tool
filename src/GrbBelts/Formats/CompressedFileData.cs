using System.Buffers.Binary;

namespace GrbBelts.Formats;

public readonly record struct CfdChunk(uint Uncompressed, uint Stored, int DataOffset, bool Compressed);

/// <summary>One CompressedFileData block.</summary>
public sealed class CfdBlock
{
    public int Offset;
    public List<CfdChunk> Chunks = [];
    public int End;
    public long UncompressedLength => Chunks.Sum(c => (long)c.Uncompressed);
}

/// <summary>The game's chunked containers: a datafile's blocks (TOC mode) and the manifests' wrapper (default mode, LZO1X). A chunk's
/// 4-byte prefix is not checked, as the game doesn't check it (mods' files carry other values).</summary>
public static class CompressedFileData
{
    public const ulong Magic = 0x1004FA9957FBAA33UL;
    public const int ChunkSize = 0x8000;
    /// <summary>What one datafile may decode to.</summary>
    public const long MaxDecoded = 1L << 30;
    /// <summary>The most a compressed chunk may claim per byte it stores (the highest in the game's forges is 5,461.33).</summary>
    const int MaxChunkRatio = 16384;

    static bool StartsBlock(ReadOnlySpan<byte> p, int at) => at + 8 <= p.Length && BinaryPrimitives.ReadUInt64LittleEndian(p[at..]) == Magic;

    static CfdBlock ReadBlock(ReadOnlySpan<byte> p, int at)
    {
        int end = p.Length;
        if (at + 19 > end) throw new InvalidDataException("block header truncated");
        byte algorithm = p[at + 10];
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(p[(at + 11)..]);
        if (size >> 31 != 1 || (size & 0x7FFFFFFF) == 0) throw new InvalidDataException($"the block at +{at} has the size field 0x{size:X8}");
        if (algorithm != 3) throw new InvalidDataException($"the block at +{at} has the algorithm byte {algorithm} (only 3 = Oodle is known)");
        var b = new CfdBlock { Offset = at };
        int q = at + 15;
        int n = BinaryPrimitives.ReadInt32LittleEndian(p[q..]); q += 4;
        if (n <= 0 || n > 1_000_000 || q + 8L * n > end) throw new InvalidDataException($"implausible chunk count {n}");
        int toc = q; q += 8 * n;
        long total = 0;
        for (int i = 0; i < n; i++)
        {
            uint u = BinaryPrimitives.ReadUInt32LittleEndian(p[(toc + 8 * i)..]), c = BinaryPrimitives.ReadUInt32LittleEndian(p[(toc + 8 * i + 4)..]);
            if (u == 0 || u > ChunkSize) throw new InvalidDataException($"chunk {i} claims {u} uncompressed bytes (allowed 1..{ChunkSize})");
            if (c == 0 || u != c && u > (ulong)MaxChunkRatio * c) throw new InvalidDataException($"chunk {i} claims {u} uncompressed bytes for {c} stored");
            if ((total += u) >= MaxDecoded) throw new InvalidDataException("the block claims 1 GiB or more");
            if (q + 4L + c > end) throw new InvalidDataException($"chunk {i} overruns the payload");
            b.Chunks.Add(new CfdChunk(u, c, q + 4, u != c));
            q += 4 + (int)c;
        }
        b.End = q;
        return b;
    }

    /// <summary>Consecutive TOC blocks from offset 0; what follows the last one is a trailer (<paramref name="trailerOffset"/> = the length if none).</summary>
    public static List<CfdBlock> ReadBlocks(ReadOnlySpan<byte> payload, out int trailerOffset)
    {
        var list = new List<CfdBlock>();
        int at = 0;
        long claim = 0;
        while (at < payload.Length && StartsBlock(payload, at))
        {
            var b = ReadBlock(payload, at);
            list.Add(b);
            at = b.End;
            if ((claim += b.UncompressedLength) >= MaxDecoded) throw new InvalidDataException("its blocks claim 1 GiB or more");
        }
        if (list.Count == 0) throw new InvalidDataException("it does not start with a compressed-data block");
        trailerOffset = at;
        return list;
    }

    /// <summary>A block's chunks, each decoded into its own array when it is reached, so what a block claims costs no memory by itself.</summary>
    internal static long DecodeChunks(ReadOnlySpan<byte> payload, CfdBlock b, OodleDecompressor? oodle, List<byte[]> into)
    {
        long made = 0;
        for (int i = 0; i < b.Chunks.Count; i++)
        {
            var c = b.Chunks[i];
            var src = payload.Slice(c.DataOffset, (int)c.Stored);
            if (!c.Compressed) into.Add(src.ToArray());
            else
            {
                if (oodle is null) throw new InvalidDataException("a compressed chunk, and no Oodle library loaded");
                var dst = new byte[c.Uncompressed];
                try { oodle.Decompress(src, dst); }
                catch (InvalidDataException ex) { throw new InvalidDataException($"chunk {i} of the block at +{b.Offset} does not decode to the {c.Uncompressed} bytes it claims ({ex.Message})"); }
                into.Add(dst);
            }
            made += c.Uncompressed;
        }
        return made;
    }

    internal static byte[] Join(List<byte[]> parts, long total)
    {
        var all = new byte[total];
        long o = 0;
        foreach (var p in parts) { p.CopyTo(all, o); o += p.Length; }
        return all;
    }

    /// <summary>Writes one TOC block with STORED chunks of 0x8000: header, count, table, prefixed chunks.</summary>
    public static void WriteStoredToc(Stream s, ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) throw new ArgumentException("empty block");
        int n = (data.Length + ChunkSize - 1) / ChunkSize;
        var head = new byte[19 + 8 * n];
        BinaryPrimitives.WriteUInt64LittleEndian(head, Magic);
        BinaryPrimitives.WriteInt16LittleEndian(head.AsSpan(8), 3);
        head[10] = 3;
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(11), 0x80008000u);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(15), n);
        for (int i = 0; i < n; i++)
        {
            uint len = (uint)Math.Min(ChunkSize, data.Length - i * ChunkSize);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(19 + 8 * i), len);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(23 + 8 * i), len);
        }
        s.Write(head);
        Span<byte> pre = stackalloc byte[4];
        for (int i = 0; i < n; i++)
        {
            var chunk = data.Slice(i * ChunkSize, Math.Min(ChunkSize, data.Length - i * ChunkSize));
            BinaryPrimitives.WriteUInt32LittleEndian(pre, LzoAdler32.Compute(chunk));
            s.Write(pre);
            s.Write(chunk);
        }
    }

    // ---- the manifests' chunked wrapper ("default mode"); the streams inside it: Lzo1x

    const int WrapHeader = 15;

    static InvalidDataException Wrap(string what) => new("chunked wrapper: " + what);

    /// <summary>The decoded table. A stored chunk may stand anywhere: mod tools write whole tables so.</summary>
    public static byte[] DecompressDefault(ReadOnlySpan<byte> p)
    {
        if (p.Length <= WrapHeader) throw Wrap($"{p.Length} bytes");
        if (BinaryPrimitives.ReadUInt64LittleEndian(p) != Magic || BinaryPrimitives.ReadInt16LittleEndian(p[8..]) != 3 || p[10] != 0 || BinaryPrimitives.ReadUInt32LittleEndian(p[11..]) != ChunkSize)
            throw Wrap("its header is not the known one");
        var parts = new List<byte[]>();
        long made = 0;
        for (int at = WrapHeader, i = 0; at < p.Length; i++)
        {
            byte flag = p[at];
            if (flag > 1) throw Wrap($"chunk {i}: flag {flag}");
            bool lzo = flag == 1;
            int head = lzo ? 13 : 5;
            if (at + head > p.Length) throw Wrap($"chunk {i}: its header runs past the end");
            int c = BinaryPrimitives.ReadInt32LittleEndian(p[(at + 1)..]), u = lzo ? BinaryPrimitives.ReadInt32LittleEndian(p[(at + 5)..]) : c, data = at + head;
            if (c <= 0 || u <= 0 || u > ChunkSize || (long)data + c > p.Length || lzo && c >= u || data + c < p.Length && u < ChunkSize) throw Wrap($"chunk {i}: stored {c}, decoded {u}");
            var src = p.Slice(data, c);
            if (lzo && LzoAdler32.Compute(src) != BinaryPrimitives.ReadUInt32LittleEndian(p[(at + 9)..])) throw Wrap($"chunk {i}: its check value is wrong");
            parts.Add(lzo ? Lzo1x.Decompress(src, u) : src.ToArray());
            made += u;
            at = data + c;
        }
        return Join(parts, made);
    }

    /// <summary>The wrapper in a form the game reads: every 0x8000 slice one compressed chunk that decodes back to it, its check value the
    /// Adler-32 of the stream; the last slice stored when compression doesn't shorten it. Any other slice that doesn't get shorter refuses the write.</summary>
    public static byte[] WriteDefaultLzo(byte[] src)
    {
        int n = (src.Length + ChunkSize - 1) / ChunkSize;
        var streams = new byte[n][];
        Parallel.For(0, n, i => streams[i] = Lzo1x.Compress(src.AsSpan(i * ChunkSize, Math.Min(ChunkSize, src.Length - i * ChunkSize))));
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Magic); w.Write((short)3); w.Write((byte)0); w.Write(ChunkSize);
        for (int i = 0; i < n; i++)
        {
            var slice = src.AsSpan(i * ChunkSize, Math.Min(ChunkSize, src.Length - i * ChunkSize));
            var s = streams[i];
            if (s.Length >= slice.Length)
            {
                if (i != n - 1) throw new RefusalException("PF", TextTable.StopPreload, "a part of the preload table that isn't the last doesn't get smaller");
                w.Write((byte)0); w.Write(slice.Length); w.Write(slice);
                break;
            }
            if (!Lzo1x.Decompress(s, slice.Length).AsSpan().SequenceEqual(slice)) throw new InvalidDataException($"slice {i} of {n}: its LZO1X stream does not decode back");
            w.Write((byte)1); w.Write(s.Length); w.Write(slice.Length); w.Write(LzoAdler32.Compute(s)); w.Write(s);
        }
        w.Flush();
        return ms.ToArray();
    }
}
